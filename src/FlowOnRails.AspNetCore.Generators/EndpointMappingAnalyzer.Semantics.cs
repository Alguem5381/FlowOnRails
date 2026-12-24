using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace FlowOnRails.AspNetCore.Generators;

public sealed partial class EndpointMappingAnalyzer
{
    // Normalize semantic call roles here so configuration and coverage readers
    // do not depend on positional syntax or extension-call spelling.
    private sealed partial class Inspection
    {
        private IMethodSymbol? GetInvokedMethod(InvocationExpressionSyntax call, SemanticModel model) =>
            model.GetSymbolInfo(call, _cancellation).Symbol as IMethodSymbol;

        private IMethodSymbol? HandlerMethod(ExpressionSyntax handler, SemanticModel model)
        {
            if (model.GetSymbolInfo(handler, _cancellation).Symbol is IMethodSymbol method)
                return method;

            var operation = model.GetOperation(handler, _cancellation);
            if (operation is IDelegateCreationOperation creation)
                operation = creation.Target;
            if (operation is IMethodReferenceOperation reference)
                return reference.Method;

            var candidates = model.GetSymbolInfo(handler, _cancellation).CandidateSymbols.OfType<IMethodSymbol>().ToArray();
            return candidates.Length == 1 ? candidates[0] : null;
        }

        private ISymbol? GetReferencedSymbol(ExpressionSyntax? expression, SemanticModel model) =>
            expression is null ? null : model.GetSymbolInfo(expression, _cancellation).Symbol;

        private ExpressionSyntax? InvocationReceiver(InvocationExpressionSyntax call, SemanticModel model)
        {
            if (model.GetOperation(call, _cancellation) is not IInvocationOperation operation)
                return null;

            // Static extension calls bind the receiver as the first parameter.
            var receiver = operation.Instance
                ?? operation.Arguments.FirstOrDefault(argument => argument.Parameter?.Ordinal == 0)?.Value;
            return receiver?.Syntax as ExpressionSyntax;
        }

        private static ExpressionSyntax? Receiver(InvocationExpressionSyntax call) =>
            call.Expression is MemberAccessExpressionSyntax member ? member.Expression : null;

        private ExpressionSyntax? ArgumentForParameter(
            InvocationExpressionSyntax call, SemanticModel model, string parameterName) =>
            (model.GetOperation(call, _cancellation) as IInvocationOperation)?.Arguments
                .FirstOrDefault(argument => argument.Parameter?.Name == parameterName)?.Value.Syntax as ExpressionSyntax;

        private static ExpressionSyntax? Unwrap(ExpressionSyntax? expression)
        {
            while (expression is ParenthesizedExpressionSyntax parentheses)
                expression = parentheses.Expression;

            return expression;
        }

        private ISymbol? LambdaParameter(LambdaExpressionSyntax? lambda, SemanticModel model) => lambda switch
        {
            SimpleLambdaExpressionSyntax simple => model.GetDeclaredSymbol(simple.Parameter, _cancellation),
            ParenthesizedLambdaExpressionSyntax { ParameterList.Parameters.Count: 1 } parenthesized =>
                model.GetDeclaredSymbol(parenthesized.ParameterList.Parameters[0], _cancellation),
            _ => null
        };

        private static IEnumerable<SyntaxNode> Statements(LambdaExpressionSyntax lambda)
        {
            if (lambda.Body is not BlockSyntax block)
            {
                yield return lambda.Body;
                yield break;
            }

            foreach (var statement in block.Statements)
                yield return statement is ExpressionStatementSyntax expression
                    ? expression.Expression
                    : statement;
        }

    }
}
