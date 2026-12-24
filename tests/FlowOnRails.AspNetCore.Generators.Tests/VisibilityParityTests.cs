using FlowOnRails.AspNetCore.Translation;
using FlowOnRails.AspNetCore.Visibility;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace FlowOnRails.AspNetCore.Generators.Tests;

public class VisibilityParityTests
{
    private record Parent : Error;
    private sealed record Child : Parent;

    public static IEnumerable<object[]> Scenarios() =>
        from scenario in Enumerable.Range(0, 9)
        from childMap in new[] { false, true }
        from parentMap in new[] { false, true }
        select new object[] { scenario, childMap, parentMap };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public async Task AnalyzerCoverage_AgreesWithRuntimeVisibilityAndTranslation(
        int scenario, bool childMap, bool parentMap)
    {
        var builder = new PolicyBuilder();
        var endpoint = new Conventions();
        var (global, groupRule, endpointRule) = Configure(scenario, builder, endpoint);
        var policy = builder.Build();
        var translations = new TranslationBuilder();
        translations.Generic(500, problem => problem.Title("generic"));
        if (childMap)
            translations.Add<Child>(422, problem => problem.Title("child"));
        if (parentMap)
            translations.Add<Parent>(422, problem => problem.Title("parent"));
        var context = new DefaultHttpContext();
        context.SetEndpoint(endpoint.Build());
        var error = new Child();
        var decision = policy.ResolveForRequest(error, context);
        var response = translations.Build().Translate(error, context, policy);
        var missing = decision.Behavior != RuleBehavior.GenericProblem && response.Title == "generic";

        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddFlowOnRailsVisibility(p => { {{global}} });
            builder.Services.AddFlowOnRailsTranslation(c => {
                {{(childMap ? "c.Add<Child>(422, p => p.Title(\"child\"));" : "")}}
                {{(parentMap ? "c.Add<Parent>(422, p => p.Title(\"parent\"));" : "")}}
            });
            var app = builder.Build();
            var group = app.MapGroup("/group");
            {{(groupRule is null ? "" : $"group.WithErrorVisibility(s => {{ {groupRule} }});")}}
            var route = group.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()));
            {{(endpointRule is null ? "" : $"route.WithErrorVisibility(s => {{ {endpointRule} }});")}}
            """);

        Assert.Equal(missing, diagnostics.Any(diagnostic => diagnostic.Id == "FORHTTP009"));
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    private static (string Global, string? Group, string? Endpoint) Configure(
        int scenario, PolicyBuilder builder, Conventions endpoint)
    {
        switch (scenario)
        {
            case 0:
                builder.Global.For<Child>().TranslateEachType();
                return ("p.Global.For<Child>().TranslateEachType();", null, null);
            case 1:
                builder.Global.For<Child>().UseGenericProblem();
                return ("p.Global.For<Child>().UseGenericProblem();", null, null);
            case 2:
                builder.Global.For<Parent>().TranslateEachType();
                builder.Global.For<Child>().UseNearestAncestorMapping();
                return ("p.Global.For<Parent>().TranslateEachType(); p.Global.For<Child>().UseNearestAncestorMapping();", null, null);
            case 3:
                builder.Global.ForTree<Parent>().TranslateEachType();
                builder.Global.ForDescendantsOf<Parent>().UseNearestAncestorMapping();
                return ("p.Global.ForTree<Parent>().TranslateEachType(); p.Global.ForDescendantsOf<Parent>().UseNearestAncestorMapping();", null, null);
            case 4:
                builder.Global.ForDescendantsOf<Parent>().TranslateEachType();
                builder.Global.For<Child>().UseNearestAncestorMapping();
                return ("p.Global.ForDescendantsOf<Parent>().TranslateEachType(); p.Global.For<Child>().UseNearestAncestorMapping();", null, null);
            case 5:
                builder.Global.For<Parent>().UseGenericProblem();
                endpoint.WithErrorVisibility(s => s.For<Child>().UseNearestAncestorMapping());
                return ("p.Global.For<Parent>().UseGenericProblem();", null, "s.For<Child>().UseNearestAncestorMapping();");
            case 6:
                builder.Global.ForTree<Parent>().TranslateEachType();
                endpoint.WithErrorVisibility(s => s.For<Child>().UseGenericProblem());
                return ("p.Global.ForTree<Parent>().TranslateEachType();", null, "s.For<Child>().UseGenericProblem();");
            case 7:
                builder.Global.For<Child>().UseGenericProblem();
                endpoint.WithErrorVisibility(s => s.For<Child>().TranslateEachType());
                return ("p.Global.For<Child>().UseGenericProblem();", "s.For<Child>().TranslateEachType();", null);
            default:
                builder.Global.For<Child>().TranslateEachType();
                endpoint.GroupScope().WithErrorVisibility(s => s.For<Child>().UseGenericProblem());
                endpoint.WithErrorVisibility(s => s.For<Child>().TranslateEachType());
                return ("p.Global.For<Child>().TranslateEachType();", "s.For<Child>().UseGenericProblem();", "s.For<Child>().TranslateEachType();");
        }
    }

    private sealed class Conventions : IEndpointConventionBuilder
    {
        private readonly RouteEndpointBuilder _endpoint;
        internal Conventions() : this(new(_ => Task.CompletedTask, RoutePatternFactory.Parse("/"), 0)) { }
        private Conventions(RouteEndpointBuilder endpoint) => _endpoint = endpoint;
        internal Conventions GroupScope() => new(_endpoint);
        public void Add(Action<EndpointBuilder> convention) => convention(_endpoint);
        internal Endpoint Build() => _endpoint.Build();
    }
}
