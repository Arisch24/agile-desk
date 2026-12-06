using System.Threading.RateLimiting;
using AgileDesk.Api;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Diagnostics.HealthChecks;

var builder = WebApplication.CreateBuilder(args);

// Keep startup free of side effects (DB, network): build-time OpenAPI generation runs this file.
builder.Services.AddOpenApi();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default"), o => o.UseVector()));
builder.Services.AddHostedService<MigrationService>();
builder.Services.AddValidation();
builder.Services.AddSignalR();
builder.Services.AddSingleton<TicketNotifier>();

// LLM provider = config (OpenAI-compatible endpoint). No key, no client: Tickets just stay Untriaged.
if (!string.IsNullOrWhiteSpace(builder.Configuration["Llm:ApiKey"]))
{
    builder.Services.AddSingleton<IChatClient>(sp =>
    {
        var cfg = sp.GetRequiredService<IConfiguration>();
        var options = new OpenAI.OpenAIClientOptions { Endpoint = new Uri(cfg["Llm:Endpoint"]!) };
        return new OpenAI.OpenAIClient(new System.ClientModel.ApiKeyCredential(cfg["Llm:ApiKey"]!), options)
            .GetChatClient(cfg["Llm:Model"]!).AsIChatClient();
    });
    builder.Services.AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(sp =>
    {
        var cfg = sp.GetRequiredService<IConfiguration>();
        var options = new OpenAI.OpenAIClientOptions { Endpoint = new Uri(cfg["Llm:Endpoint"]!) };
        return new OpenAI.OpenAIClient(new System.ClientModel.ApiKeyCredential(cfg["Llm:ApiKey"]!), options)
            .GetEmbeddingClient(cfg["Llm:EmbeddingModel"] ?? "gemini-embedding-001").AsIEmbeddingGenerator();
    });
}
builder.Services.AddSingleton<LlmBudget>();
builder.Services.AddSingleton<KbQueue>();
builder.Services.AddHostedService<KbWorker>();
builder.Services.AddSingleton<TriageQueue>();
builder.Services.AddHostedService<TriageWorker>();

builder.Services.AddDataProtection().SetApplicationName("AgileDesk").PersistKeysToDbContext<AppDbContext>();
builder.Services
    .AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager<ActiveSignInManager>();
builder.Services.AddHttpContextAccessor();
// How soon a deactivated account's open session ends.
builder.Services.Configure<SecurityStampValidatorOptions>(o =>
    o.ValidationInterval = TimeSpan.FromMinutes(builder.Configuration.GetValue("Auth:RevalidationMinutes", 1.0)));
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(o =>
{
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
    o.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    // An API never redirects to a login page: 401 = not logged in, 403 = wrong Role.
    o.Events.OnRedirectToLogin = ctx => { ctx.Response.StatusCode = StatusCodes.Status401Unauthorized; return Task.CompletedTask; };
    o.Events.OnRedirectToAccessDenied = ctx => { ctx.Response.StatusCode = StatusCodes.Status403Forbidden; return Task.CompletedTask; };
});
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Customer, p => p.RequireRole(Roles.Customer))
    .AddPolicy(Policies.Agent, p => p.RequireRole(Roles.Agent, Roles.Admin))
    .AddPolicy(Policies.Admin, p => p.RequireRole(Roles.Admin));

// Slows brute force and signup spam on the public demo.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // A body, so clients can show why instead of seeing an empty response.
    o.OnRejected = (ctx, _) => new ValueTask(Results.Problem(
        detail: "Too many attempts. Wait a minute and try again.",
        statusCode: StatusCodes.Status429TooManyRequests).ExecuteAsync(ctx.HttpContext));
    // Raising a Ticket costs an LLM call: slow bursts per visitor IP.
    o.AddPolicy("tickets", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:TicketsPerMinute", 5),
            Window = TimeSpan.FromMinutes(1),
        }));
    // A suggestion costs two LLM calls: limit per signed-in user (the limiter runs after authentication).
    o.AddPolicy("suggest", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:SuggestionsPerMinute", 5),
            Window = TimeSpan.FromMinutes(1),
        }));
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("RateLimit:AuthPerMinute", 20),
            Window = TimeSpan.FromMinutes(1),
        }));
});
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Public demo: keep it out of search results (a header, so it also covers the API and static files).
app.Use((ctx, next) =>
{
    ctx.Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
    return next();
});

// Production serves the built SPA from wwwroot, same-origin with the API.
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapAuth();
api.MapTickets();
api.MapAgent();
api.MapAdmin();
api.MapKb();
app.MapHub<TicketHub>("/hubs/tickets");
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
