using FlowOnRails.Analysis;
using FlowOnRails.AspNetCore.Translation;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FlowOnRails.AspNetCore.Generators.Tests;

public class PublicApiBaselineTests
{
    private static readonly SymbolDisplayFormat Format = new(
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters
            | SymbolDisplayGenericsOptions.IncludeTypeConstraints | SymbolDisplayGenericsOptions.IncludeVariance,
        memberOptions: SymbolDisplayMemberOptions.IncludeAccessibility | SymbolDisplayMemberOptions.IncludeModifiers
            | SymbolDisplayMemberOptions.IncludeContainingType | SymbolDisplayMemberOptions.IncludeType
            | SymbolDisplayMemberOptions.IncludeParameters | SymbolDisplayMemberOptions.IncludeConstantValue,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        extensionMethodStyle: SymbolDisplayExtensionMethodStyle.StaticMethod,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType | SymbolDisplayParameterOptions.IncludeName
            | SymbolDisplayParameterOptions.IncludeDefaultValue | SymbolDisplayParameterOptions.IncludeParamsRefOut
            | SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.ShowReadWriteDescriptor,
        kindOptions: SymbolDisplayKindOptions.IncludeTypeKeyword,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.UseSpecialTypes
            | SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers
            | SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    [Theory]
    [InlineData("FlowOnRails")]
    [InlineData("FlowOnRails.Analysis")]
    [InlineData("FlowOnRails.AspNetCore")]
    public void PublicSurface_MatchesTheReviewedBaseline(string name)
    {
        var assemblies = new[] { typeof(Rail).Assembly, typeof(ErrorFlowAnalysis).Assembly, typeof(ProblemTranslator).Assembly };
        var references = AppDomain.CurrentDomain.GetAssemblies().Concat(assemblies)
            .Where(assembly => !assembly.IsDynamic && !string.IsNullOrEmpty(assembly.Location))
            .Select(assembly => assembly.Location).Distinct(StringComparer.Ordinal)
            .Select(path => MetadataReference.CreateFromFile(path)).ToArray();
        var compilation = CSharpCompilation.Create("ApiBaseline", references: references);
        var target = references.Single(reference => Path.GetFileNameWithoutExtension(reference.FilePath) == name);
        var symbol = (IAssemblySymbol)compilation.GetAssemblyOrModuleSymbol(target)!;
        var lines = new List<string>();
        CollectNamespace(symbol.GlobalNamespace, lines);
        var actual = string.Join('\n', lines.Order(StringComparer.Ordinal)) + "\n";

        // This file is diagnostic output only. Baselines are reviewed source files;
        // test execution never rewrites them to approve an API change automatically.
        var actualPath = Path.Combine(AppContext.BaseDirectory, name + ".PublicAPI.actual.txt");
        File.WriteAllText(actualPath, actual);
        var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name + ".PublicAPI.txt"))
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        Assert.True(expected == actual, $"Public API changed for {name}. Compare the baseline with {actualPath}.");
    }

    [Theory]
    [InlineData("TaskExtensions")]
    [InlineData("TaskOfTExtensions")]
    [InlineData("ValueTaskExtensions")]
    [InlineData("ValueTaskOfTExtensions")]
    public void AsyncPayloadParameters_RetainTheirNotNullConstraintInMetadata(string className)
    {
        var references = new[] { MetadataReference.CreateFromFile(typeof(Rail).Assembly.Location) };
        var compilation = CSharpCompilation.Create("PayloadConstraints", references: references);
        var type = compilation.GetTypeByMetadataName("FlowOnRails.Extensions.Tasks." + className)!;
        var methods = type.GetMembers().OfType<IMethodSymbol>()
            .Where(method => method.IsStatic && method.Name != "MatchAsync" && method.IsGenericMethod).ToArray();
        Assert.NotEmpty(methods);

        foreach (var method in methods)
            foreach (var parameter in method.TypeParameters)
                Assert.True(parameter.HasNotNullConstraint,
                    $"{method.Name} must preserve the notnull constraint of {parameter.Name} for static and extension callers.");
    }

    private static void CollectNamespace(INamespaceSymbol space, List<string> lines)
    {
        foreach (var child in space.GetNamespaceMembers())
            CollectNamespace(child, lines);

        foreach (var type in space.GetTypeMembers())
            CollectType(type, lines);
    }

    private static void CollectType(INamedTypeSymbol type, List<string> lines)
    {
        if (!Visible(type))
            return;

        var bases = type.Interfaces.Select(contract => contract.ToDisplayString(Format)).ToList();

        if (type.BaseType is { SpecialType: not (SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum) } parent)
            bases.Insert(0, parent.ToDisplayString(Format));

        var modifiers = type.DeclaredAccessibility switch
        {
            Accessibility.Public => "public ",
            Accessibility.Protected => "protected ",
            _ => "protected internal "
        };
        if (type.IsStatic)
            modifiers += "static ";
        else if (type.TypeKind == TypeKind.Class)
            modifiers += type.IsAbstract ? "abstract " : type.IsSealed ? "sealed " : "";
        if (type.IsReadOnly)
            modifiers += "readonly ";
        if (type.IsRefLikeType)
            modifiers += "ref ";

        lines.Add(modifiers + type.ToDisplayString(Format) + (bases.Count == 0 ? "" : " : " + string.Join(", ", bases)));

        foreach (var member in type.GetMembers())
        {
            if (member is INamedTypeSymbol nested)
            {
                CollectType(nested, lines);
                continue;
            }

            if (!Visible(member) || member is IMethodSymbol { AssociatedSymbol: not null })
                continue;

            lines.Add(member.ToDisplayString(Format));

            // Conditional postconditions affect nullable callers even when a
            // signature's types and generic constraints have not changed.
            foreach (var attribute in member.GetAttributes().Where(attribute =>
                attribute.AttributeClass?.ContainingNamespace.ToDisplayString() == "System.Diagnostics.CodeAnalysis"))
                lines.Add(member.ToDisplayString(Format) + " [" + attribute + "]");

            if (member is IMethodSymbol method)
            {
                foreach (var attribute in method.GetReturnTypeAttributes().Where(attribute =>
                    attribute.AttributeClass?.ContainingNamespace.ToDisplayString() == "System.Diagnostics.CodeAnalysis"))
                    lines.Add(member.ToDisplayString(Format) + " return [" + attribute + "]");

                foreach (var parameter in method.Parameters)
                    foreach (var attribute in parameter.GetAttributes().Where(attribute =>
                        attribute.AttributeClass?.ContainingNamespace.ToDisplayString() == "System.Diagnostics.CodeAnalysis"))
                        lines.Add(member.ToDisplayString(Format) + " parameter " + parameter.Name + " [" + attribute + "]");
            }
        }
    }

    private static bool Visible(ISymbol symbol) => symbol.DeclaredAccessibility is
        Accessibility.Public or Accessibility.Protected or Accessibility.ProtectedOrInternal;
}
