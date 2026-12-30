using EventFlow.Api;
using EventFlow.Api.Security;
using EventFlow.Application;
using EventFlow.Infrastructure;
using Microsoft.AspNetCore.Authentication;

var operatorCommand = OperatorCommands.IsCommand(args.FirstOrDefault());
var builder = WebApplication.CreateBuilder(operatorCommand ? [] : args);
builder.Services.AddOpenApi(ApiOpenApi.Configure);
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks().AddCheck<PostgresReadinessCheck>(
    "postgres", timeout: TimeSpan.FromSeconds(3));
builder.Services.AddApplication();
builder.Services.AddInfrastructure(provider =>
    provider.GetRequiredService<IConfiguration>().GetConnectionString("EventFlow")
    ?? throw new InvalidOperationException("Set ConnectionStrings__EventFlow to connect to PostgreSQL."));
builder.Services.AddSingleton<PublisherKeys>();
builder.Services.AddAuthentication(PublisherAuthentication.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, PublisherAuthentication>(
        PublisherAuthentication.SchemeName, _ => { });
var authorization = builder.Services.AddAuthorizationBuilder();
string[] scopes =
[
    PublisherAuthentication.PublishScope, PublisherAuthentication.ReadEventsScope,
    PublisherAuthentication.ManageEndpointsScope, PublisherAuthentication.ReadDeliveriesScope,
    PublisherAuthentication.ReplayDeliveriesScope
];
foreach (var scope in scopes)
{
    authorization.AddPolicy(scope, policy => policy
        .RequireAuthenticatedUser()
        .RequireClaim(PublisherAuthentication.ScopeClaim, scope));
}

await using var app = builder.Build();
if (operatorCommand)
    return await OperatorCommands.RunAsync(app.Services, args);

// Validate the configured key metadata before accepting requests.
_ = app.Services.GetRequiredService<PublisherKeys>();
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
    SuppressDiagnosticsCallback = context => context.Exception is BadHttpRequestException
});
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapPost("/api/v1/events", PublishEventEndpoint.HandleAsync)
    .RequireAuthorization(PublisherAuthentication.PublishScope);
app.MapDeliveryReads();
app.MapTenantResources();
app.MapPost("/api/v1/deliveries/{id:guid}/retry", DeliveryReplayEndpoint.HandleAsync)
    .RequireAuthorization(PublisherAuthentication.ReplayDeliveriesScope);

var summaries = new[]
{
    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
};

app.MapGet("/weatherforecast", () =>
{
    var forecast = Enumerable.Range(1, 5).Select(index =>
        new WeatherForecast
        (
            DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            Random.Shared.Next(-20, 55),
            summaries[Random.Shared.Next(summaries.Length)]
        ))
        .ToArray();
    return forecast;
})
.WithName("GetWeatherForecast");

app.MapGet("/health/live", () =>
    Results.Ok(new
    {
        status = "healthy",
        service = "EventFlow.Api"
    }));
app.MapHealthChecks("/health/ready");

await app.RunAsync();
return 0;

record WeatherForecast(DateOnly Date, int TemperatureC, string? Summary)
{
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}

public partial class Program;
