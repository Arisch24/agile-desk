using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace AgileDesk.Api.Tests;

// A real SignalR client, logged in with the same cookie a browser would send.
public sealed class LiveClient : IAsyncDisposable
{
    private readonly HubConnection _hub;
    private readonly Channel<JsonElement> _events = Channel.CreateUnbounded<JsonElement>();

    private LiveClient(ApiFactory factory, string? cookie)
    {
        _hub = new HubConnectionBuilder().WithUrl(new Uri(factory.Server.BaseAddress, "/hubs/tickets"), o =>
        {
            o.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
            o.Transports = HttpTransportType.LongPolling; // the test server has no real socket
            if (cookie is not null) o.Headers["Cookie"] = cookie;
        }).Build();
        _hub.On<JsonElement>("ticketChanged", e =>
        {
            Received.Add(e.GetProperty("ticketId").GetInt32());
            _events.Writer.TryWrite(e);
        });
    }

    public static async Task<LiveClient> Connect(ApiFactory factory, string? cookie)
    {
        var c = new LiveClient(factory, cookie);
        await c._hub.StartAsync();
        return c;
    }

    public static Task<LiveClient> Anonymous(ApiFactory factory) => Connect(factory, null);

    // Reads events until one for this Ticket arrives. Fails the test if none does.
    public async Task<JsonElement> NextFor(int ticketId)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await foreach (var e in _events.Reader.ReadAllAsync(cts.Token))
            if (e.GetProperty("ticketId").GetInt32() == ticketId) return e;
        throw new InvalidOperationException("closed");
    }

    // Every Ticket id ever pushed to this client, including ones NextFor skipped.
    public System.Collections.Concurrent.ConcurrentBag<int> Received { get; } = [];

    public List<int> Pending()
    {
        var ids = new List<int>();
        while (_events.Reader.TryRead(out var e)) ids.Add(e.GetProperty("ticketId").GetInt32());
        return ids;
    }

    public ValueTask DisposeAsync() => _hub.DisposeAsync();
}

[Collection("api")]
public class LiveTests(ApiFactory factory)
{
    // Session cookie of a freshly registered Customer, plus a client that is logged in as them.
    private async Task<(HttpClient Client, string Cookie)> Customer()
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = "Passw0rdTest", displayName = "Pat" });
        res.EnsureSuccessStatusCode();
        return (client, CookieOf(res));
    }

    private async Task<(HttpClient Client, string Cookie)> Demo(string role)
    {
        var client = factory.CreateClient(new() { HandleCookies = false });
        var accounts = await client.GetFromJsonAsync<List<DemoAccount>>("/api/auth/demo-accounts");
        var demo = accounts!.Single(a => a.Role == role);
        var res = await client.PostAsJsonAsync("/api/auth/login", new { demo.Email, demo.Password });
        res.EnsureSuccessStatusCode();
        return (client, CookieOf(res));
    }

    private static string CookieOf(HttpResponseMessage res) =>
        string.Join("; ", res.Headers.GetValues("Set-Cookie").Select(c => c.Split(';')[0]));

    private static HttpClient With(HttpClient c, string cookie)
    {
        c.DefaultRequestHeaders.Add("Cookie", cookie);
        return c;
    }

    private static async Task<int> Raise(HttpClient customer, string subject = "Help")
    {
        var res = await customer.PostAsJsonAsync("/api/tickets", new { subject, message = "It broke." });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
    }

    private static Task<HttpResponseMessage> AgentPost(HttpClient agent, int id, string kind, bool resolve = false) =>
        agent.PostAsJsonAsync($"/api/agent/tickets/{id}/messages", new { body = "text", kind, resolve });

    [Fact]
    public async Task Agents_hear_about_new_Tickets_and_events_carry_only_the_id()
    {
        var (_, agentCookie) = await Demo("Agent");
        await using var agent = await LiveClient.Connect(factory, agentCookie);
        var (customer, cookie) = await Customer();

        var id = await Raise(With(customer, cookie));

        var e = await agent.NextFor(id);
        Assert.Equal(["ticketId"], e.EnumerateObject().Select(p => p.Name));
    }

    [Fact]
    public async Task Agents_hear_when_AI_Triage_finishes()
    {
        factory.Llm.When("Live triage",
            _ => """{"category":"Billing","priority":"Urgent","sentiment":"Negative","rationale":"x"}""");
        var (_, agentCookie) = await Demo("Agent");
        await using var agent = await LiveClient.Connect(factory, agentCookie);
        var (customer, cookie) = await Customer();

        var id = await Raise(With(customer, cookie), "Live triage");

        await agent.NextFor(id); // raised
        await agent.NextFor(id); // triaged
    }

    [Fact]
    public async Task Owning_Customer_hears_Replies_and_resolve_but_never_Internal_Notes()
    {
        var (agentClient, agentCookie) = await Demo("Agent");
        var agent = With(agentClient, agentCookie);
        var (customerClient, cookie) = await Customer();
        var id = await Raise(With(customerClient, cookie));
        await using var customer = await LiveClient.Connect(factory, cookie);

        await AgentPost(agent, id, "InternalNote");
        await AgentPost(agent, id, "Reply");
        await customer.NextFor(id);
        await agent.PostAsync($"/api/agent/tickets/{id}/resolve", null);
        await customer.NextFor(id);

        Assert.Empty(customer.Pending()); // a leaked Note would be a third event
    }

    [Fact]
    public async Task Customers_hear_nothing_about_other_Customers_Tickets()
    {
        var (agentClient, agentCookie) = await Demo("Agent");
        var agent = With(agentClient, agentCookie);
        var (a, aCookie) = await Customer();
        var (b, bCookie) = await Customer();
        await using var liveB = await LiveClient.Connect(factory, bCookie);

        var aTicket = await Raise(With(a, aCookie));
        await AgentPost(agent, aTicket, "Reply");
        var bTicket = await Raise(With(b, bCookie));

        await liveB.NextFor(bTicket); // sentinel: everything before it has been delivered
        Assert.DoesNotContain(aTicket, liveB.Received);
    }

    [Fact]
    public async Task Anonymous_visitors_cannot_connect()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => LiveClient.Anonymous(factory));
    }
}
