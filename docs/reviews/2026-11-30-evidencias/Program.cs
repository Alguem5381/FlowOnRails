// Reproduções da revisão de 2026-11-30. Os resultados impressos não são testes de aprovação.
using System.Reflection;

using FlowOnRails;
using FlowOnRails.Analysis;
using FlowOnRails.AspNetCore.Generators;
using FlowOnRails.AspNetCore.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

var assemblyPaths = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
    .Split(Path.PathSeparator)
    .Concat([typeof(Error).Assembly.Location, typeof(ProblemBuilder<>).Assembly.Location])
    .Distinct();
var references = assemblyPaths.Select(path => MetadataReference.CreateFromFile(path)).ToArray();

await ProbeForeignHandler();
await ProbeNamedArguments();
ProbeMetadataOutputs();
ProbeNestedSwitch();
ProbeNullableMatch();

CSharpCompilation Compile(string name, string source, params MetadataReference[] extraReferences) =>
    CSharpCompilation.Create(name,
        [CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.CSharp14), name + ".cs")],
        references.Concat(extraReferences),
        new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary,
            nullableContextOptions: NullableContextOptions.Enable));

static void RequireCompilable(Compilation compilation)
{
    var errors = compilation.GetDiagnostics()
        .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ToArray();

    if (errors.Length != 0)
        throw new InvalidOperationException(string.Join(Environment.NewLine, errors.Select(error => error.ToString())));
}

static async Task InspectHttp(string label, CSharpCompilation compilation)
{
    compilation = compilation.WithOptions(compilation.Options.WithOutputKind(OutputKind.ConsoleApplication));
    RequireCompilable(compilation);
    Console.WriteLine(label);

    var diagnostics = await compilation.WithAnalyzers([new EndpointMappingAnalyzer()]).GetAnalyzerDiagnosticsAsync();

    foreach (var diagnostic in diagnostics)
        Console.WriteLine(diagnostic);
}

async Task ProbeForeignHandler()
{
    var producer = Compile("Producer", """
        using FlowOnRails;
        using FlowOnRails.AspNetCore.Translation;
        using Microsoft.AspNetCore.Http;
        public static class Handler
        {
            public static IResult Read() => Rail.Ok().ToHttpResult(() => Results.Ok());
        }
        """);
    RequireCompilable(producer);

    var consumer = Compile("Consumer", """
        using Microsoft.AspNetCore.Builder;
        public static class Entry
        {
            public static void Main()
            {
                var builder = WebApplication.CreateBuilder();
                var app = builder.Build();
                app.MapGet("/", Handler.Read);
            }
        }
        """, producer.ToMetadataReference());

    await InspectHttp("B01 Foreign CompilationReference handler", consumer);
}

async Task ProbeNamedArguments()
{
    foreach (var namedArguments in new[] { false, true })
    {
        var registration = namedArguments
            ? "app.MapGet(handler: () => Rail.Fail(new E()).ToHttpResult(() => Results.Ok()), pattern: \"/\");"
            : "app.MapGet(\"/\", () => Rail.Fail(new E()).ToHttpResult(() => Results.Ok()));";
        var compilation = Compile("Named" + namedArguments, $$"""
            using FlowOnRails;
            using FlowOnRails.AspNetCore.Translation;
            using FlowOnRails.AspNetCore.Visibility;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Http;
            using Microsoft.Extensions.DependencyInjection;
            public sealed record E : Error;
            public static class Entry
            {
                public static void Main()
                {
                    var builder = WebApplication.CreateBuilder();
                    builder.Services.AddFlowOnRailsVisibility(p => p.Global.For<E>().TranslateEachType());
                    builder.Services.AddFlowOnRailsTranslation(p => {});
                    var app = builder.Build();
                    {{registration}}
                }
            }
            """);

        await InspectHttp("B03 Named arguments=" + namedArguments, compilation);
    }
}

void ProbeMetadataOutputs()
{
    Console.WriteLine("B02 Codec uneven output arrays");
    var payload = CreateInconsistentPayload();
    const string declaration = "public static class Api { public static FlowOnRails.Rail Read(bool b) => FlowOnRails.Rail.Ok(); }";
    var provisional = Compile("Meta", declaration);
    var method = provisional.GetTypeByMetadataName("Api")!.GetMembers("Read").OfType<IMethodSymbol>().Single();
    var methodId = DocumentationCommentId.CreateDeclarationId(method);
    var producer = Compile("Meta", $$"""
        [assembly: FlowOnRails.FlowAnalysisSummaryAttribute(3, "{{methodId}}", "{{payload}}")]
        {{declaration}}
        """);
    RequireCompilable(producer);

    using var assembly = new MemoryStream();
    var emitted = producer.Emit(assembly);

    if (!emitted.Success)
        throw new InvalidOperationException(string.Join(Environment.NewLine, emitted.Diagnostics));

    var consumer = Compile("MetaConsumer", "class C {}", MetadataReference.CreateFromImage(assembly.ToArray()));
    var referencedMethod = consumer.GetTypeByMetadataName("Api")!.GetMembers("Read").OfType<IMethodSymbol>().Single();

    try
    {
        var summary = new ErrorFlowAnalysis(consumer).AnalyzeMethod(referencedMethod);
        Console.WriteLine(string.Join(",", summary.LimitationDetails.Select(limitation => limitation.Code)));
    }
    catch (IndexOutOfRangeException exception)
    {
        // Capture only the defect under investigation so the remaining probes can run.
        Console.WriteLine(exception);
    }
}

static string CreateInconsistentPayload()
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    const byte railKind = 3;
    const byte booleanKind = 4;

    WriteSummary(1);
    writer.Write(2); // Two overlapping variants for an unknown Boolean input.
    WriteValue(booleanKind);
    WriteSummary(1);
    WriteValue(booleanKind);
    WriteSummary(0); // Individually accepted, but incompatible with the preceding output array.
    writer.Flush();

    return Convert.ToBase64String(stream.ToArray());

    void WriteValue(byte kind)
    {
        writer.Write(kind);
        writer.Write(true); // MaySucceed.
        writer.Write(false); // MayBeInvalid.
        writer.Write(false); // MayBeNull.
        writer.Write(-1); // Unknown Boolean.
        writer.Write(-1); // No parameter dependency.
        writer.Write((byte)0); // Identity projection.
        writer.Write(0); // No error cases.
    }

    void WriteSummary(int outputCount)
    {
        WriteValue(railKind);
        writer.Write(false); // No unresolved conditions.
        writer.Write(0); // No limitations.
        writer.Write(outputCount);

        for (var index = 0; index < outputCount; index++)
            WriteValue(booleanKind);
    }
}

void ProbeNestedSwitch()
{
    Console.WriteLine("B04 Switch observation nested bodies");
    // This is a white-box probe of the query used by FORFLOW003, not a supported consumer API.
    var queryType = typeof(ErrorFlowAnalysis).Assembly.GetType("FlowOnRails.Analysis.Internal.ErrorSwitchAnalysis")!;
    var query = queryType.GetMethod("MissingTypes", BindingFlags.NonPublic | BindingFlags.Static)!;
    const string switchBody = "Error error = new E(); return error switch { _ => 0 };";

    foreach (var nested in new[] { false, true })
    {
        var methodBody = nested ? "int Inner() { " + switchBody + " } return 0;" : switchBody;
        var compilation = Compile("Switch" + nested, $$"""
            using FlowOnRails;
            public sealed record E : Error;
            public class C { public int Outer() { {{methodBody}} } }
            """);
        RequireCompilable(compilation);
        var tree = compilation.SyntaxTrees.Single();
        var switchExpression = tree.GetRoot().DescendantNodes().OfType<SwitchExpressionSyntax>().Single();
        var missing = (ITypeSymbol[])query.Invoke(null,
            [switchExpression, compilation.GetSemanticModel(tree), CancellationToken.None, null])!;

        Console.WriteLine("Nested=" + nested + " missing=" + string.Join(",", missing.Select(type => type.Name)));
    }
}

void ProbeNullableMatch()
{
    Console.WriteLine("A01 Match nullable signature");
    var compilation = Compile("MatchNullable", """
        #nullable enable
        using FlowOnRails;
        public class C
        {
            public string? Untyped() => Rail.Ok().Match<string?>(() => null, _ => null);
            public string? Typed() => Rail.Ok(1).Match<string?>(_ => null, _ => null);
        }
        """);
    RequireCompilable(compilation);

    foreach (var diagnostic in compilation.GetDiagnostics().Where(item => item.Severity >= DiagnosticSeverity.Warning))
        Console.WriteLine(diagnostic);
}
