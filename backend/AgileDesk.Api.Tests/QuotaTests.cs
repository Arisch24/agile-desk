using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class QuotaTests(ApiFactory factory)
{

    // A host with small limits, sharing the same database as every other test.
    private WebApplicationFactoryWith With(params (string Key, string Value)[] settings) =>
        new(factory.WithWebHostBuilder(b => { foreach (var (k, v) in settings) b.UseSetting(k, v); }));

    private sealed class WebApplicationFactoryWith(Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> f)
    {
        public Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> Factory => f;
        public HttpClient Client => f.CreateClient();
    }

    private static async Task<HttpClient> NewCustomer(WebApplicationFactoryWith host)
    {
        var client = host.Client;
        (await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = "Passw0rdTest", displayName = "Pat" })).EnsureSuccessStatusCode();
        return client;
    }

    private static Task<HttpResponseMessage> Raise(HttpClient c, string subject = "Help") =>
        c.PostAsJsonAsync("/api/tickets", new { subject, message = "It broke." });

    private static async Task<string?> Detail(HttpResponseMessage res) =>
        (await res.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetProperty("detail").GetString();

    [Fact]
    public async Task A_Customer_hits_their_daily_cap_but_others_do_not()
    {
        var host = With(("Limits:TicketsPerDay", "2"));
        var a = await NewCustomer(host);
        var b = await NewCustomer(host);

        (await Raise(a)).EnsureSuccessStatusCode();
        (await Raise(a)).EnsureSuccessStatusCode();
        var third = await Raise(a);

        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Contains("today's limit of 2 Tickets", await Detail(third));
        (await Raise(b)).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task The_quota_endpoint_counts_what_is_left_today()
    {
        var host = With(("Limits:TicketsPerDay", "2"));
        var c = await NewCustomer(host);
        (await Raise(c)).EnsureSuccessStatusCode();

        var quota = await c.GetFromJsonAsync<QuotaResponse>("/api/quota");

        Assert.Equal(new QuotaResponse(2, 1), quota);
        Assert.Equal(HttpStatusCode.Unauthorized, (await host.Client.GetAsync("/api/quota")).StatusCode);
    }

    [Fact]
    public async Task The_shared_demo_Customer_gets_the_higher_cap()
    {
        var host = With(("Limits:TicketsPerDay", "1"), ("Limits:DemoTicketsPerDay", "100000"));
        var demo = host.Client;
        var accounts = await demo.GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");
        var login = accounts!.Single(x => x.Role == "Customer");
        (await demo.PostAsJsonAsync("/api/auth/login", new { login.Email, login.Password })).EnsureSuccessStatusCode();
        var normal = await NewCustomer(host);

        (await Raise(demo)).EnsureSuccessStatusCode();
        (await Raise(demo)).EnsureSuccessStatusCode(); // past the normal cap of 1
        (await Raise(normal)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.TooManyRequests, (await Raise(normal)).StatusCode);
    }

    [Fact]
    public async Task Customer_Tickets_and_Messages_share_one_rate_limit()
    {
        var host = With(("RateLimit:TicketsPerMinute", "3"));
        var c = await NewCustomer(host);

        var first = await Raise(c);
        first.EnsureSuccessStatusCode();
        var id = (await first.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
        (await Raise(c)).EnsureSuccessStatusCode();
        (await c.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "more" })).EnsureSuccessStatusCode();
        var fourth = await Raise(c);

        Assert.Equal(HttpStatusCode.TooManyRequests, fourth.StatusCode);
        Assert.False(string.IsNullOrEmpty(await Detail(fourth)));
        var message = await c.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "again" });
        Assert.Equal(HttpStatusCode.TooManyRequests, message.StatusCode);
    }

    [Fact]
    public async Task The_global_LLM_cap_leaves_extra_Tickets_Untriaged_but_saved()
    {
        // Start today's count from zero so the cap of 1 means exactly one call in this test.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            // Earlier tests' Triage may still be running in the background and spending the shared counter: let it finish.
            for (int last = -1, i = 0; i < 50; i++)
            {
                var now = await db.LlmUsages.SumAsync(u => u.Calls);
                if (now == last) break;
                last = now;
                await Task.Delay(300);
            }
            await db.LlmUsages.ExecuteDeleteAsync();
            // Other tests' leftovers (Untriaged Tickets, Pending Articles) would be re-queued by the new host and take its one call.
            await db.Tickets.ExecuteUpdateAsync(s => s.SetProperty(t => t.TriageAttempts, Triaging.MaxAttempts));
            await db.KbArticles.Where(a => a.Status == KbStatus.Pending).ExecuteUpdateAsync(s => s.SetProperty(a => a.EmbedAttempts, Kb.MaxEmbedAttempts));
        }
        var host = With(("Llm:DailyCallCap", "1"));
        var good = """{"category":"Billing","priority":"Low","sentiment":"Neutral","rationale":"x"}""";
        factory.Llm.When("Cap first", _ => good);
        factory.Llm.When("Cap second", _ => good);
        var customer = await NewCustomer(host);
        var agent = await factory.As("Agent");

        var a = await Raise(customer, "Cap first");
        var b = await Raise(customer, "Cap second");
        Assert.Equal(HttpStatusCode.Created, a.StatusCode);
        Assert.Equal(HttpStatusCode.Created, b.StatusCode);
        var idA = (await a.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
        var idB = (await b.Content.ReadFromJsonAsync<TicketDetail>())!.Id;

        // Triage runs one Ticket at a time in the background; wait for the first, then let the second be skipped.
        for (var i = 0; i < 100 && (await Seen(agent, idA)).Triage.Category is null; i++) await Task.Delay(50);
        await Task.Delay(300);

        Assert.Equal(1, factory.Llm.Calls("Cap first") + factory.Llm.Calls("Cap second"));
        Assert.NotNull((await Seen(agent, idA)).Triage.Category);
        Assert.Null((await Seen(agent, idB)).Triage.Category);
        var queue = (await agent.GetFromJsonAsync<List<AgentTicketSummary>>("/api/agent/tickets?status=All"))!;
        Assert.True(queue.FindIndex(t => t.Id == idB) < queue.FindIndex(t => t.Id == idA));
    }

    private static async Task<AgentTicketDetail> Seen(HttpClient agent, int id) =>
        (await agent.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!;
}
