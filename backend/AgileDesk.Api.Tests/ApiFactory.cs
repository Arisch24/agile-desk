using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace AgileDesk.Api.Tests;

[CollectionDefinition("api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;

public class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@test.example";
    public const string AdminPassword = "AdminTest123";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("pgvector/pgvector:pg17").Build();

    // Started synchronously: xunit v2's IAsyncLifetime clashes with WebApplicationFactory's ValueTask DisposeAsync.
    public FakeChatClient Llm { get; } = new();
    public FakeEmbeddingGenerator Embeddings { get; } = new();
    public System.Collections.Concurrent.ConcurrentBag<string> BuiltWithKeys { get; } = [];

    public ApiFactory() => _db.StartAsync().GetAwaiter().GetResult();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Default", _db.GetConnectionString());
        builder.UseSetting("Database:MigrateOnStartup", "true");
        builder.UseSetting("Seed:AdminEmail", AdminEmail);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("RateLimit:AuthPerMinute", "1000");
        builder.UseSetting("Triage:RetryDelayMs", "0");
        // Out of the way of ordinary tests; the quota tests set small values themselves.
        builder.UseSetting("RateLimit:TicketsPerMinute", "100000");
        builder.UseSetting("Limits:TicketsPerDay", "100000");
        builder.UseSetting("Limits:DemoTicketsPerDay", "100000");
        builder.UseSetting("Llm:DailyCallCap", "100000");
        builder.UseSetting("Auth:RevalidationMinutes", "0"); // an open session ends on the next request
        builder.UseSetting("Limits:KbUploadsPerDay", "100000");
        builder.UseSetting("RateLimit:SuggestionsPerMinute", "100000");
        builder.UseSetting("Limits:SuggestionsPerDay", "100000");
        builder.UseSetting("Limits:DemoSuggestionsPerDay", "100000");
        builder.UseSetting("Kb:RetryDelayMs", "0");
        // Auto-drafts off for the other suites (they script the same fake); AssistTests turns them on.
        builder.UseSetting("Assist:MaxPerTicket", "0");
        builder.UseSetting("Llm:ApiKey", "test-key");
        builder.ConfigureServices(services =>
        {
            // Tests swap the provider for fakes; the builder records the key it was given.
            services.AddSingleton<LlmClientBuilder>((key, _) =>
            {
                BuiltWithKeys.Add(key);
                return (key.StartsWith("bad") ? new FakeChatClient { Rejecting = true } : Llm, Embeddings);
            });
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) _db.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }
}

public static class DemoLogin
{
    // A client logged in as the public demo account for the given Role, via the same list the login page uses.
    public static async Task<HttpClient> As(this ApiFactory factory, string role)
    {
        var client = factory.CreateClient();
        var accounts = await client.GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");
        var demo = accounts!.Single(a => a.Role == role);
        (await client.PostAsJsonAsync("/api/auth/login", new { demo.Email, demo.Password })).EnsureSuccessStatusCode();
        return client;
    }
}
