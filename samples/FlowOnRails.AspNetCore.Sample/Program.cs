using FlowOnRails;
using FlowOnRails.AspNetCore.Sample;
using FlowOnRails.AspNetCore.Translation;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers().AddXmlSerializerFormatters();

builder.Services.AddProblemDetails();

builder.Services.AddSingleton<UserService>();

builder.Services.AddFlowOnRailsVisibility(policy =>
{
    policy.Global.ForTree<SampleError>().TranslateEachType();

    policy.ForController<UsersController>(scope =>
    {
        scope.ForDescendantsOf<SampleError>()
            .UseGenericProblem();

        scope.ForTree<MyError>().TranslateEachType();

        scope.ForTree<SampleError>().UseNearestAncestorMapping();
    });
});

builder.Services.AddApiProblems();

var app = builder.Build();

app.MapControllers();

app.MapGet("/minimal/users/{id:int}",
    (int id, UserService service) => service.Find(id).ToHttpResult(Results.Ok)
);

app.MapGet("/minimal/hidden/{id:int}",
        (int id, UserService service) => service.Find(id).ToHttpResult(Results.Ok)
    )
    .WithErrorVisibility(scope =>
        scope.ForTree<SampleError>().UseGenericProblem()
    );

app.MapGet(
    "/minimal/empty",
    () => Rail.Ok().ToHttpResult(Results.NoContent)
);

app.Run();

public record MyError : Error;
