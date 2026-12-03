using AgileDesk.Api;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Keep startup free of side effects (DB, network): build-time OpenAPI generation runs this file.
builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));
builder.Services.AddHostedService<MigrationService>();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Production serves the built SPA from wwwroot, same-origin with the API.
app.UseDefaultFiles();
app.UseStaticFiles();

var api = app.MapGroup("/api");
api.MapGet("/health", async (HealthCheckService health, CancellationToken ct) =>
{
    var report = await health.CheckHealthAsync(ct);
    return new HealthResponse(
        report.Status.ToString(),
        report.Entries.TryGetValue("database", out var db) && db.Status == HealthStatus.Healthy);
});
// Unknown API routes must 404, not fall through to the SPA's index.html.
api.MapFallback(() => Results.Problem(statusCode: StatusCodes.Status404NotFound));

app.MapFallbackToFile("index.html");

app.Run();

public record HealthResponse(string Status, bool Database);

public partial class Program;
