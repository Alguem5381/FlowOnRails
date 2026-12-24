using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FlowOnRails.AspNetCore.Generators;

// Store source coordinates and values, not a Diagnostic retaining an older
// SyntaxTree. Bind the coordinates to the current compilation only at output.
internal sealed class GenerationDiagnostic : IEquatable<GenerationDiagnostic>
{
    private readonly DiagnosticDescriptor _descriptor;
    private readonly int _treeIndex;
    private readonly TextSpan _span;
    private readonly ImmutableArray<string?> _arguments;

    internal DiagnosticSeverity Severity => _descriptor.DefaultSeverity;

    private GenerationDiagnostic(
        DiagnosticDescriptor descriptor, int treeIndex, TextSpan span, ImmutableArray<string?> arguments) =>
        (_descriptor, _treeIndex, _span, _arguments) = (descriptor, treeIndex, span, arguments);

    internal static GenerationDiagnostic Create(
        Compilation compilation, DiagnosticDescriptor descriptor, Location location, params object[] arguments) =>
        new(descriptor, Array.IndexOf(compilation.SyntaxTrees.ToArray(), location.SourceTree), location.SourceSpan,
            [.. arguments.Select(argument => Convert.ToString(argument, CultureInfo.InvariantCulture))]);

    internal Diagnostic ToDiagnostic(Compilation compilation)
    {
        var tree = _treeIndex >= 0 ? compilation.SyntaxTrees.ElementAt(_treeIndex) : null;
        var location = tree is null ? Location.None : Location.Create(tree, _span);

        return Diagnostic.Create(_descriptor, location, _arguments.Cast<object>().ToArray());
    }

    public bool Equals(GenerationDiagnostic? other) =>
        other is not null && _descriptor.Equals(other._descriptor)
        && _treeIndex == other._treeIndex && _span == other._span
        && _arguments.SequenceEqual(other._arguments);

    public override bool Equals(object? obj) => obj is GenerationDiagnostic other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = (_descriptor.GetHashCode() * 397 ^ _treeIndex) * 397 ^ _span.GetHashCode();

            foreach (var argument in _arguments)
                hash = hash * 397 ^ (argument?.GetHashCode() ?? 0);

            return hash;
        }
    }
}

internal sealed class GenerationDiagnostics(ImmutableArray<GenerationDiagnostic> items) : IEquatable<GenerationDiagnostics>
{
    internal ImmutableArray<GenerationDiagnostic> Items { get; } = items;

    public bool Equals(GenerationDiagnostics? other) => other is not null && Items.SequenceEqual(other.Items);

    public override bool Equals(object? obj) => obj is GenerationDiagnostics other && Equals(other);

    public override int GetHashCode()
    {
        unchecked
        {
            var hash = 0;

            foreach (var item in Items)
                hash = hash * 397 ^ item.GetHashCode();

            return hash;
        }
    }
}
