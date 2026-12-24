namespace FlowOnRails.AspNetCore.Generators.Tests;

public class EndpointRecognitionTests
{
    [Theory]
    [InlineData("app.MapGet(handler: () => Handlers.Read().ToHttpResult(() => Results.Ok()), pattern: \"/\");")]
    [InlineData("EndpointRouteBuilderExtensions.MapGet(handler: () => Handlers.Read().ToHttpResult(() => Results.Ok()), pattern: \"/\", endpoints: app);")]
    [InlineData("app.MapMethods(handler: () => Handlers.Read().ToHttpResult(() => Results.Ok()), httpMethods: new[] { \"GET\" }, pattern: \"/\");")]
    public async Task ReorderedEndpointArguments_PreserveMissingMappingChecks(string registration)
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddFlowOnRailsVisibility(p => p.Global.For<Child>().TranslateEachType());
            var app = builder.Build();
            {{registration}}
            """);

        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    [Theory]
    [InlineData("builder.Services.AddFlowOnRailsTranslation(c => c.Add<Child>(configure: p => p.Title(\"Child\"), status: 422));")]
    [InlineData("TranslationServiceExtensions.AddFlowOnRailsTranslation(configure: c => c.Add<Child>(configure: p => p.Title(\"Child\"), status: 422), services: builder.Services);")]
    public async Task ReorderedTranslationArguments_PreserveExactMappings(string configuration)
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            ErrorPolicyServiceExtensions.AddFlowOnRailsVisibility(
                configure: p => p.Global.For<Child>().TranslateEachType(), services: builder.Services);
            {{configuration}}
            var app = builder.Build();
            app.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()));
            """);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public async Task ReorderedVisibilityArguments_PreserveEndpointOverride()
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze("""
            var builder = WebApplication.CreateBuilder();
            var app = builder.Build();
            var route = app.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()));
            ErrorPolicyEndpointExtensions.WithErrorVisibility(
                configure: s => s.For<Child>().TranslateEachType(), endpoints: route);
            """);

        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    [Theory]
    [InlineData("flag switch { true => Handlers.Read().ToHttpResult(() => Results.Ok()), _ => Results.Ok() }")]
    [InlineData("flag ? (flag switch { true => Handlers.Read().ToHttpResult(() => Results.Ok()), _ => Results.Ok() }) : Results.Ok()")]
    public async Task SwitchReturnArms_KeepMissingMappingChecks(string expression)
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddFlowOnRailsVisibility(p => p.Global.For<Child>().TranslateEachType());
            var app = builder.Build();
            app.MapGet("/", (bool flag) => {{expression}});
            """);

        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
    }

    [Theory]
    [InlineData("Handlers.Read().ToHttpResult(() => Results.Ok()) switch { _ => Results.Ok() }")]
    [InlineData("(Handlers.Read().ToHttpResult(() => Results.Ok()) is IResult) ? Results.Ok() : Results.NotFound()")]
    [InlineData("1 switch { _ when Handlers.Read().ToHttpResult(() => Results.Ok()) is IResult => Results.Ok(), _ => Results.NotFound() }")]
    public async Task ConversionUsedAsInputOrGuard_IsNotAnEndpointReturn(string expression)
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddFlowOnRailsVisibility(p => p.Global.For<Child>().TranslateEachType());
            var app = builder.Build();
            app.MapGet("/", () => {{expression}});
            """);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    [Theory]
    [InlineData("RequireCors(\"policy\")", false)]
    [InlineData("RequireRateLimiting(\"policy\")", false)]
    [InlineData("RequireCors(\"policy\")", true)]
    [InlineData("RequireRateLimiting(\"policy\")", true)]
    public async Task NativeDeclarativeConventions_PreserveEndpointAndGroupScopes(string convention, bool group)
    {
        var registration = group
            ? $$"""
                var routes = app.MapGroup("/group").{{convention}}
                    .WithErrorVisibility(s => s.For<Child>().TranslateEachType());
                routes.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()));
                """
            : $$"""
                app.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()))
                    .{{convention}}.WithErrorVisibility(s => s.For<Child>().TranslateEachType());
                """;
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze($$"""
            var builder = WebApplication.CreateBuilder();
            var app = builder.Build();
            {{registration}}
            """);

        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    [Fact]
    public async Task EndpointFilters_DoNotBecomeTransparentConventions()
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze("""
            var builder = WebApplication.CreateBuilder();
            var app = builder.Build();
            app.MapGet("/", () => Handlers.Read().ToHttpResult(() => Results.Ok()))
                .AddEndpointFilter(async (context, next) => await next(context))
                .WithErrorVisibility(s => s.For<Child>().TranslateEachType());
            """);

        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.Contains(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }

    [Fact]
    public async Task QuerySyntaxInEndpoint_PreservesItsKnownError()
    {
        var diagnostics = await EndpointMappingAnalyzerTests.Analyze("""
            var builder = WebApplication.CreateBuilder();
            builder.Services.AddFlowOnRailsVisibility(p => p.Global.For<Child>().TranslateEachType());
            var app = builder.Build();
            app.MapGet("/", () => {
                var query = from value in Rail.Fail<int>(new Child()) select value + 1;
                return query.ToHttpResult(value => Results.Ok(value));
            });
            """);

        Assert.Single(diagnostics, diagnostic => diagnostic.Id == "FORHTTP009");
        Assert.DoesNotContain(diagnostics, diagnostic => diagnostic.Id == "FORHTTP010");
    }
}
