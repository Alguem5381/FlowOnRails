using System.Collections.Immutable;
using System.Reflection;
using FlowOnRails.Analysis.Internal;
using Microsoft.CodeAnalysis;

namespace FlowOnRails.Analyzers.Tests;

public partial class ErrorFlowAnalyzerTests
{
    [Fact]
    public void MetadataRead_CancellationDuringIndexingPropagatesAndRetryReadsCompleteIndex()
    {
        var reference = EmitProducer("""
            using FlowOnRails;
            public sealed record FirstFailure : Error;
            public sealed record LastFailure : Error;
            public static class Api
            {
                public static Rail First() => new FirstFailure();
                public static Rail Last() => new LastFailure();
            }
            """, true, out _);
        var compilation = ApiCompilation("class Consumer { }", reference);
        var method = ApiMethod(compilation, "Api", "Last");
        var symbols = LibrarySymbols.Create(compilation)!;
        var metadata = new MetadataSummaries(symbols);
        var attributes = method.ContainingAssembly.GetAttributes();
        using var cancellation = new CancellationTokenSource();
        var reads = 0;
        IAssemblySymbol? assembly = null;
        assembly = ForwardingSymbol<IAssemblySymbol>.Create(method.ContainingAssembly, (member, arguments) =>
        {
            if (member.Name == nameof(object.Equals) && ReferenceEquals(arguments?[0], assembly))
                return (true, true);
            if (member.Name != nameof(ISymbol.GetAttributes))
                return (false, null);

            reads++;

            // Cancel while visiting the last attribute, after previous entries
            // have already been collected into the unpublished index builder.
            return (true, reads == 1
                ? attributes.SetItem(attributes.Length - 1,
                    new CancelingAttribute(attributes[^1], cancellation))
                : attributes);
        });
        var referencedMethod = ForwardingSymbol<IMethodSymbol>.Create(method, (member, _) =>
            member.Name == "get_ContainingAssembly" ? (true, assembly) : (false, null));

        var exception = Assert.Throws<OperationCanceledException>(() =>
            metadata.Read(referencedMethod, [], out _, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.Equal(1, reads);
        var result = metadata.Read(referencedMethod, [], out var limitation);

        Assert.NotNull(result);
        Assert.Null(limitation);
        Assert.Equal(2, reads);
        Assert.Equal("LastFailure", Assert.Single(result.ReturnValue.Errors.Cases).Type.Name);
        Assert.NotNull(metadata.Read(referencedMethod, [], out _));
        Assert.Equal(2, reads);
    }

    [Fact]
    public void MetadataRead_CancellationDuringDecodePropagatesAndRetrySucceeds()
    {
        var reference = EmitProducer("""
            using FlowOnRails;
            public sealed record Failure : Error;
            public static class Api
            {
                public static Rail Choose(bool flag) => flag ? new Failure() : Rail.Ok();
            }
            """, true, out _);
        var compilation = ApiCompilation("class Consumer { }", reference);
        var method = ApiMethod(compilation, "Api", "Choose");
        var symbols = LibrarySymbols.Create(compilation)!;
        var metadata = new MetadataSummaries(symbols);
        using var cancellation = new CancellationTokenSource();
        var parameterReads = 0;
        var referencedMethod = ForwardingSymbol<IMethodSymbol>.Create(method, (member, _) =>
        {
            if (member.Name == "get_Parameters" && ++parameterReads == 2)
                cancellation.Cancel();

            return (false, null);
        });

        var exception = Assert.Throws<OperationCanceledException>(() =>
            metadata.Read(referencedMethod, [FlowValue.Bool(null)], out _, cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        var result = metadata.Read(referencedMethod, [FlowValue.Bool(null)], out var limitation);

        Assert.NotNull(result);
        Assert.Null(limitation);
        Assert.True(result.ReturnValue.MaySucceed);
        Assert.Equal("Failure", Assert.Single(result.ReturnValue.Errors.Cases).Type.Name);
    }

    [Fact]
    public void SummaryTypeRead_CancellationDuringRecursiveReadPropagates()
    {
        var compilation = ApiCompilation("public static class Api { public static FlowOnRails.Rail Read() => default; }");
        var method = ApiMethod(compilation, "Api", "Read");
        using var payload = new MemoryStream();
        using (var writer = new BinaryWriter(payload, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write((byte)4); // Array followed by its rank and encoded element type.
            writer.Write(1);
            writer.Write((byte)1);
            writer.Write((int)SpecialType.System_Int32);
        }

        using var cancellation = new CancellationTokenSource();
        using var stream = new CancelingReadStream(payload.ToArray(), cancellation);
        using var reader = new BinaryReader(stream);
        var exception = Assert.Throws<OperationCanceledException>(() =>
            SummaryTypeCodec.Read(reader, compilation, method, cancellationToken: cancellation.Token));

        Assert.Equal(cancellation.Token, exception.CancellationToken);
        Assert.InRange(stream.Position, 1, payload.Length - 1);
        using var retryStream = new MemoryStream(payload.ToArray());
        using var retryReader = new BinaryReader(retryStream);
        var decoded = Assert.IsAssignableFrom<IArrayTypeSymbol>(SummaryTypeCodec.Read(retryReader, compilation, method));

        Assert.Equal(SpecialType.System_Int32, decoded.ElementType.SpecialType);
    }

    public class ForwardingSymbol<T> : DispatchProxy where T : class
    {
        private T _symbol = null!;
        private Func<MethodInfo, object?[]?, (bool Handled, object? Value)> _intercept = null!;

        internal static T Create(T symbol, Func<MethodInfo, object?[]?, (bool Handled, object? Value)> intercept)
        {
            var proxy = Create<T, ForwardingSymbol<T>>();
            var forwarding = (ForwardingSymbol<T>)(object)proxy;
            forwarding._symbol = symbol;
            forwarding._intercept = intercept;

            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            var intercepted = _intercept(targetMethod!, args);

            return intercepted.Handled ? intercepted.Value : targetMethod!.Invoke(_symbol, args);
        }
    }

    private sealed class CancelingAttribute(AttributeData attribute, CancellationTokenSource cancellation) : AttributeData
    {
        protected override INamedTypeSymbol? CommonAttributeClass
        {
            get
            {
                cancellation.Cancel();

                return attribute.AttributeClass;
            }
        }

        protected override IMethodSymbol? CommonAttributeConstructor => attribute.AttributeConstructor;
        protected override SyntaxReference? CommonApplicationSyntaxReference => attribute.ApplicationSyntaxReference;
        protected override ImmutableArray<TypedConstant> CommonConstructorArguments => attribute.ConstructorArguments;
        protected override ImmutableArray<KeyValuePair<string, TypedConstant>> CommonNamedArguments => attribute.NamedArguments;
    }

    private sealed class CancelingReadStream(byte[] buffer, CancellationTokenSource cancellation) : MemoryStream(buffer)
    {
        public override int ReadByte()
        {
            var value = base.ReadByte();
            cancellation.Cancel();

            return value;
        }
    }
}
