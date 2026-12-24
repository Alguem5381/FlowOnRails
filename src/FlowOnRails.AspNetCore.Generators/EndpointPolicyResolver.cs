using System.Collections.Immutable;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;

namespace FlowOnRails.AspNetCore.Generators;

internal enum SelectionRange { Exact, Descendants, Tree }
internal enum VisibilityBehavior { Generic, EachType, NearestAncestor }
internal sealed record Selection(ITypeSymbol Root, SelectionRange Range);
internal sealed record Rule(Selection Selection, VisibilityBehavior Behavior);
internal sealed record EndpointPolicy(ImmutableArray<ImmutableArray<Rule>> Scopes);
internal sealed record EndpointExposure(VisibilityBehavior Behavior, ImmutableArray<ITypeSymbol> Candidates);

// Configuration readers normalize scope order before resolution. This phase has
// no syntax traversal, mutations, flow queries or diagnostic side effects.
internal sealed class EndpointPolicyResolver(Compilation compilation)
{
    internal EndpointExposure Resolve(ITypeSymbol error, EndpointPolicy policy, CancellationToken cancellationToken)
    {
        var selected = FindRule(error, policy, cancellationToken);
        var behavior = selected?.Behavior ?? VisibilityBehavior.Generic;

        if (behavior == VisibilityBehavior.Generic)
            return new(behavior, []);
        if (behavior == VisibilityBehavior.EachType)
            return new(behavior, [error]);

        var candidates = ImmutableArray.CreateBuilder<ITypeSymbol>();

        for (var ancestor = (error as INamedTypeSymbol)?.BaseType; ancestor is not null; ancestor = ancestor.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var rule = FindRule(ancestor, policy, cancellationToken);

            if (rule?.Behavior == VisibilityBehavior.Generic)
                break;
            if (Includes(selected!.Selection, ancestor))
                continue;
            if (rule?.Behavior == VisibilityBehavior.EachType)
                candidates.Add(ancestor);
        }

        return new(behavior, candidates.ToImmutable());
    }

    private Rule? FindRule(ITypeSymbol error, EndpointPolicy policy, CancellationToken cancellationToken)
    {
        foreach (var scope in policy.Scopes)
            for (var ancestor = error as INamedTypeSymbol; ancestor is not null; ancestor = ancestor.BaseType)
            {
                cancellationToken.ThrowIfCancellationRequested();
                Rule? family = null;

                foreach (var rule in scope)
                {
                    if (!SameType(rule.Selection.Root, ancestor) || !Includes(rule.Selection, error))
                        continue;

                    // Exact/descendants rules precede tree rules. This ordering
                    // is a semantic rule, independent of the enum's numeric values.
                    if (rule.Selection.Range != SelectionRange.Tree)
                        return rule;

                    family = rule;
                }

                if (family is not null)
                    return family;
            }

        return null;
    }

    internal bool Includes(Selection selection, ITypeSymbol type)
    {
        if (SameType(selection.Root, type))
            return selection.Range != SelectionRange.Descendants;
        if (selection.Range == SelectionRange.Exact)
            return false;

        for (var parent = (type as INamedTypeSymbol)?.BaseType; parent is not null; parent = parent.BaseType)
            if (SameType(parent, selection.Root))
                return true;

        return false;
    }

    private bool SameType(ITypeSymbol first, ITypeSymbol second) =>
        compilation.ClassifyCommonConversion(first, second).IsIdentity;
}
