using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;

namespace AgileDesk.Api;

// Runtime app settings (key/value). Secrets are stored encrypted with Data Protection.
public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public string? UpdatedById { get; set; }
}

public record LlmSettingsResponse(string Source, string? Last4, string Model, DateTimeOffset? UpdatedAt, string? UpdatedBy);

public record SetLlmKeyRequest([Required] string ApiKey);

public record LlmKeyTestResponse(bool Ok, string? Error);

public record BotSettingsResponse(bool Enabled, bool CanChange);

public record SetBotRequest(bool Enabled);

public static class SettingsEndpoints
{
    public const int MaxKeyChars = 200;
    public const string Probe = "Reply with the single word: ok";

    public static void MapSettings(this RouteGroupBuilder api)
    {
        // Every Admin may see whether the AI Assistant answers Customers; only a real one may switch it,
        // so a visitor on the demo Admin can't turn it off (or on) for everyone.
        var bot = api.MapGroup("/admin/settings/bot").RequireAuthorization(Policies.Admin);
        bot.MapGet("/", async (ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, IConfiguration config, CancellationToken ct) =>
            new BotSettingsResponse(await Assistant.Enabled(db, config, ct), !(await users.GetUserAsync(principal))!.IsDemo))
            .Produces<BotSettingsResponse>();
        bot.MapPut("/", async (SetBotRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, CancellationToken ct) =>
        {
            var row = await db.AppSettings.FindAsync([Assistant.SettingKey], ct);
            if (row is null) db.AppSettings.Add(row = new AppSetting { Key = Assistant.SettingKey });
            row.Value = req.Enabled.ToString();
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedById = users.GetUserId(principal);
            await db.SaveChangesAsync(ct);
            return Results.Ok(new BotSettingsResponse(req.Enabled, true));
        }).AddEndpointFilter(RealAdmin).Produces<BotSettingsResponse>().ProducesProblem(StatusCodes.Status403Forbidden);

        // The nightly job on demand.
        api.MapPost("/admin/demo/reset", async (IServiceProvider services, CancellationToken ct) =>
        {
            await DemoReset.RunAsync(services, onlyIfDue: false, ct);
            return Results.NoContent();
        }).RequireAuthorization(Policies.Admin).AddEndpointFilter(RealAdmin)
          .Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status403Forbidden);

        // Real Admins only: the public demo Admin must never see or change the shared key.
        var g = api.MapGroup("/admin/settings/llm").RequireAuthorization(Policies.Admin).AddEndpointFilter(RealAdmin);

        g.MapGet("/", (AppDbContext db, LlmClients llm, IConfiguration config) => Current(db, llm, config))
            .Produces<LlmSettingsResponse>().ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPut("/", async (
            SetLlmKeyRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db,
            LlmClients llm, LlmBudget budget, IConfiguration config, ILogger<LlmClients> log, CancellationToken ct) =>
        {
            var key = req.ApiKey.Trim();
            if (key.Length == 0 || key.Length > MaxKeyChars || key.Any(char.IsWhiteSpace) || key.Any(char.IsControl))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["apiKey"] = [$"Enter a key of up to {MaxKeyChars} characters, without spaces."],
                });

            var (ok, error) = await TestKey(key, db, budget, llm, ct);
            if (!ok) return Results.Problem(error, statusCode: StatusCodes.Status400BadRequest);

            var userId = users.GetUserId(principal)!;
            var row = await db.AppSettings.FindAsync([LlmClients.SettingKey], ct);
            if (row is null) db.AppSettings.Add(row = new AppSetting { Key = LlmClients.SettingKey });
            row.Value = llm.Protect(key);
            row.UpdatedAt = DateTimeOffset.UtcNow;
            row.UpdatedById = userId;
            await db.SaveChangesAsync(ct);
            llm.Invalidate();
            log.LogInformation("LLM key updated by {UserId}, last4 {Last4}", userId, key[^Math.Min(4, key.Length)..]);
            return Results.Ok(await Current(db, llm, config));
        }).Produces<LlmSettingsResponse>().ProducesValidationProblem()
          .ProducesProblem(StatusCodes.Status400BadRequest).ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapPost("/test", async (AppDbContext db, LlmClients llm, LlmBudget budget, CancellationToken ct) =>
        {
            var key = llm.CurrentKey();
            if (key is null) return Results.Ok(new LlmKeyTestResponse(false, "No API key is set."));
            var (ok, error) = await TestKey(key, db, budget, llm, ct);
            return Results.Ok(new LlmKeyTestResponse(ok, error));
        }).RequireRateLimiting("suggest").Produces<LlmKeyTestResponse>().ProducesProblem(StatusCodes.Status403Forbidden);

        g.MapDelete("/", async (AppDbContext db, LlmClients llm, IConfiguration config, CancellationToken ct) =>
        {
            await db.AppSettings.Where(x => x.Key == LlmClients.SettingKey).ExecuteDeleteAsync(ct);
            llm.Invalidate();
            return Results.Ok(await Current(db, llm, config));
        }).Produces<LlmSettingsResponse>().ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static async ValueTask<object?> RealAdmin(EndpointFilterInvocationContext ctx, EndpointFilterDelegate next)
    {
        var users = ctx.HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>();
        var caller = await users.GetUserAsync(ctx.HttpContext.User);
        return caller is null || caller.IsDemo
            ? Results.Problem("Only the real Admin can change settings.", statusCode: StatusCodes.Status403Forbidden)
            : await next(ctx);
    }

    // One tiny chat call with the candidate key, taken from the shared daily budget.
    private static async Task<(bool Ok, string? Error)> TestKey(
        string key, AppDbContext db, LlmBudget budget, LlmClients llm, CancellationToken ct)
    {
        if (!await budget.TryTake(db, "key test", ct)) return (false, "The daily AI call cap is reached. Try again tomorrow.");
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(20));
            var (chat, _) = llm.BuildFor(key);
            await chat.GetResponseAsync([new ChatMessage(ChatRole.User, Probe)], new ChatOptions { MaxOutputTokens = 16 }, cts.Token);
            return (true, null);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception e)
        {
            // Short and key-free: the provider's message can echo request details.
            var msg = e.Message.Replace(key, "***");
            return (false, "The provider rejected the key: " + (msg.Length > 200 ? msg[..200] : msg));
        }
    }

    private static async Task<LlmSettingsResponse> Current(AppDbContext db, LlmClients llm, IConfiguration config)
    {
        var model = config["Llm:Model"] ?? "";
        var row = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == LlmClients.SettingKey);
        if (row is not null && llm.CurrentKey() is { } key)
        {
            var by = row.UpdatedById is null ? null
                : await db.Users.Where(u => u.Id == row.UpdatedById).Select(u => u.DisplayName).FirstOrDefaultAsync();
            return new("Database", key[^Math.Min(4, key.Length)..], model, row.UpdatedAt, by);
        }
        return llm.EnvKey is { } env
            ? new("Environment", env[^Math.Min(4, env.Length)..], model, null, null)
            : new("None", null, model, null, null);
    }
}
