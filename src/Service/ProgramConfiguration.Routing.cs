namespace Innago.Public.IncrementingId;

using API;

using Prometheus;

internal static partial class ProgramConfiguration
{
    public static partial void ConfigureRouting(this WebApplication app)
    {
        app.MapOpenApi("/openapi.json").CacheOutput();
        app.MapHealthChecks("/healthz");
        app.MapMetrics("/metricsz");

        app.MapPost("/seed", Handlers.Seed).WithDescription("Sets the initial value for a key").WithTags("id");

        app.MapPost("/get-id", Handlers.GetNextValue).WithDescription("Gets the next id for an entity").WithTags("id");
    }
}