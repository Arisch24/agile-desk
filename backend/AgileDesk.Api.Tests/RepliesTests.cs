using System.Net;
using System.Net.Http.Json;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class RepliesTests(ApiFactory factory)
{
    private async Task<HttpClient> Customer()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = "Passw0rdTest", displayName = "Pat" }))
            .EnsureSuccessStatusCode();
        return client;
    }

    private static async Task<int> Raise(HttpClient customer)
    {
        var res = await customer.PostAsJsonAsync("/api/tickets", new { subject = "Help", message = "It broke." });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
    }

    private static Task<HttpResponseMessage> AgentPost(HttpClient agent, int id, string kind, bool resolve = false, string body = "text") =>
        agent.PostAsJsonAsync($"/api/agent/tickets/{id}/messages", new { body, kind, resolve });

    private static async Task<TicketStatus> StatusSeenByAgent(HttpClient agent, int id) =>
        (await agent.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!.Status;

    // One row per line of the Status table in the issue: the setup brings the Ticket to a starting Status.
    [Theory]
    [InlineData("customer replies", "Open", "Open")]
    [InlineData("customer replies", "Resolved", "Open")] // reopens
    [InlineData("customer resolves", "Open", "Resolved")]
    [InlineData("customer resolves", "Resolved", "Resolved")] // no-op
    [InlineData("agent replies", "Open", "Pending")]
    [InlineData("agent replies and resolves", "Open", "Resolved")]
    [InlineData("agent resolves", "Open", "Resolved")]
    [InlineData("agent notes", "Open", "Open")]
    [InlineData("agent notes", "Pending", "Pending")]
    public async Task Status_follows_the_rules(string action, string start, string expected)
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);
        if (start == "Pending") (await AgentPost(agent, id, "Reply")).EnsureSuccessStatusCode();
        if (start == "Resolved") (await agent.PostAsync($"/api/agent/tickets/{id}/resolve", null)).EnsureSuccessStatusCode();

        var res = action switch
        {
            "customer replies" => await customer.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "more" }),
            "customer resolves" => await customer.PostAsync($"/api/tickets/{id}/resolve", null),
            "agent replies" => await AgentPost(agent, id, "Reply"),
            "agent replies and resolves" => await AgentPost(agent, id, "Reply", resolve: true),
            "agent resolves" => await agent.PostAsync($"/api/agent/tickets/{id}/resolve", null),
            "agent notes" => await AgentPost(agent, id, "InternalNote"),
            _ => throw new ArgumentException(action),
        };

        res.EnsureSuccessStatusCode();
        Assert.Equal(Enum.Parse<TicketStatus>(expected), await StatusSeenByAgent(agent, id));
    }

    [Fact]
    public async Task Internal_Notes_never_reach_the_Customer()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);

        await AgentPost(agent, id, "InternalNote", body: "secret thoughts");
        await AgentPost(agent, id, "Reply", body: "visible reply");

        var seen = (await customer.GetFromJsonAsync<TicketDetail>($"/api/tickets/{id}"))!;
        Assert.DoesNotContain(seen.Messages, m => m.Body == "secret thoughts");
        Assert.Contains(seen.Messages, m => m.Body == "visible reply" && !m.AuthorIsCustomer);

        var agentSeen = (await agent.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!;
        Assert.Contains(agentSeen.Messages, m => m.Body == "secret thoughts" && m.Kind == MessageKind.InternalNote);
    }

    [Fact]
    public async Task Customer_response_to_a_post_hides_Internal_Notes_too()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);
        await AgentPost(agent, id, "InternalNote", body: "secret thoughts");

        var res = await customer.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "hello" });

        Assert.DoesNotContain("secret thoughts", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Another_Customer_gets_404_on_reply_and_resolve()
    {
        var owner = await Customer();
        var other = await Customer();
        var id = await Raise(owner);

        Assert.Equal(HttpStatusCode.NotFound,
            (await other.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "hi" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsync($"/api/tickets/{id}/resolve", null)).StatusCode);
    }

    [Fact]
    public async Task Internal_Note_with_resolve_is_400_and_changes_nothing()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);

        var res = await AgentPost(agent, id, "InternalNote", resolve: true);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(TicketStatus.Open, await StatusSeenByAgent(agent, id));
    }

    [Fact]
    public async Task Blank_or_oversized_bodies_are_400()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);

        Assert.Equal(HttpStatusCode.BadRequest, (await AgentPost(agent, id, "Reply", body: "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AgentPost(agent, id, "Reply", body: new string('x', 5001))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await customer.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "  " })).StatusCode);
    }

    [Fact]
    public async Task Roles_are_enforced_and_missing_Tickets_are_404()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var id = await Raise(customer);

        Assert.Equal(HttpStatusCode.Forbidden, (await AgentPost(customer, id, "Reply")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await agent.PostAsJsonAsync($"/api/tickets/{id}/messages", new { body = "x" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await factory.CreateClient().PostAsync($"/api/agent/tickets/{id}/resolve", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AgentPost(agent, 99999999, "Reply")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await agent.PostAsync("/api/agent/tickets/99999999/resolve", null)).StatusCode);
    }

    [Fact]
    public async Task Replying_bumps_the_Ticket_in_the_Customers_list()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var first = await Raise(customer);
        await Raise(customer);

        await AgentPost(agent, first, "Reply");

        var mine = (await customer.GetFromJsonAsync<List<TicketSummary>>("/api/tickets/mine"))!;
        Assert.Equal(first, mine[0].Id);
    }

    [Fact]
    public async Task Internal_Notes_dont_reorder_the_Customers_list()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");
        var older = await Raise(customer);
        var newer = await Raise(customer);

        await AgentPost(agent, older, "InternalNote");

        var mine = (await customer.GetFromJsonAsync<List<TicketSummary>>("/api/tickets/mine"))!;
        Assert.Equal(newer, mine[0].Id);
    }
}
