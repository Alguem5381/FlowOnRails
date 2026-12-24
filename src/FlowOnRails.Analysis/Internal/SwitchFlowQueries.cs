using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace FlowOnRails.Analysis.Internal;

// One compilation owns this cache. All switch inputs in one lexical body share
// an interpretation; nested functions have independent entries and input states.
internal sealed class SwitchFlowQueries(LibrarySymbols symbols, MethodBodyResolver bodies)
{
    private readonly ConcurrentDictionary<IMethodSymbol, Lazy<ImmutableDictionary<TextSpan, ErrorSet>>> _results =
        new(SymbolEqualityComparer.Default);

    internal ErrorSet? ErrorsAt(SemanticModel model, ExpressionSyntax expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (model.GetEnclosingSymbol(expression.SpanStart, cancellationToken) is not IMethodSymbol method)
            return null;

        var pending = _results.GetOrAdd(method, owner => new(() => AnalyzeBody(model, owner, cancellationToken)));

        try
        {
            return pending.Value.TryGetValue(expression.Span, out var errors) ? errors : null;
        }
        catch (OperationCanceledException)
        {
            _results.TryRemove(method, out _);
            throw;
        }
    }

    private ImmutableDictionary<TextSpan, ErrorSet> AnalyzeBody(
        SemanticModel model, IMethodSymbol method, CancellationToken cancellationToken)
    {
        var graph = bodies.GetGraph(method, cancellationToken);
        if (graph is null)
            return ImmutableDictionary<TextSpan, ErrorSet>.Empty;

        var observations = new List<ExpressionObservation>();
        var collector = new FlowExpressionObservations(new TypeSubstitution(model.Compilation, method));

        foreach (var node in graph.OriginalOperation.Syntax.DescendantNodesAndSelf())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var expression = node switch
            {
                SwitchStatementSyntax statement => statement.Expression,
                SwitchExpressionSyntax selection => selection.GoverningExpression,
                _ => null
            };
            if (expression is null || !SymbolEqualityComparer.Default.Equals(
                    model.GetEnclosingSymbol(expression.SpanStart, cancellationToken), method))
                continue;

            var type = model.GetTypeInfo(expression, cancellationToken).Type;
            if (!symbols.IsError(type))
                continue;

            var observation = new ExpressionObservation(expression, model.GetOperation(expression, cancellationToken), type);
            observations.Add(observation);
            collector.Add(observation);
        }

        if (observations.Count == 0)
            return ImmutableDictionary<TextSpan, ErrorSet>.Empty;

        MethodFlowAnalysis.Analyze(symbols, bodies, graph, method, cancellationToken, expressionObservations: collector);

        return observations.Where(observation => !observation.Value.IsBottom)
            .ToImmutableDictionary(observation => observation.Expression.Span, observation => observation.Value.Errors);
    }
}
