using System.Net;
using System.Net.Http.Json;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class AssignmentTests(ApiFactory factory)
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

    private static async Task<string> IdOf(HttpClient client) =>
        (await client.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Id;

    private static Task<HttpResponseMessage> Assign(HttpClient agent, int ticket, string? agentId) =>
        agent.PutAsJsonAsync($"/api/agent/tickets/{ticket}/assignee", new { agentId });

    private static async Task<AgentTicketDetail> Detail(HttpClient agent, int id) =>
        (await agent.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!;

    private static async Task<List<int>> Ids(HttpClient agent, string query) =>
        (await agent.GetFromJsonAsync<List<AgentTicketSummary>>($"/api/agent/tickets?{query}"))!.Select(t => t.Id).ToList();

    [Fact]
    public async Task An_Agent_can_take_hand_over_and_unassign_a_Ticket()
    {
        var id = await Raise(await Customer());
        var agent = await factory.As("Agent");
        var admin = await factory.As("Admin");

        (await Assign(agent, id, await IdOf(agent))).EnsureSuccessStatusCode();
        Assert.Equal("Demo Agent", (await Detail(agent, id)).Assignee!.DisplayName);

        // Taking a Ticket that is assigned to someone else is allowed.
        (await Assign(admin, id, await IdOf(admin))).EnsureSuccessStatusCode();
        Assert.Equal("Demo Admin", (await Detail(agent, id)).Assignee!.DisplayName);

        (await Assign(agent, id, null)).EnsureSuccessStatusCode();
        Assert.Null((await Detail(agent, id)).Assignee);
    }

    [Fact]
    public async Task Only_staff_can_be_assigned()
    {
        var customer = await Customer();
        var id = await Raise(customer);
        var agent = await factory.As("Agent");

        Assert.Equal(HttpStatusCode.BadRequest, (await Assign(agent, id, await IdOf(customer))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Assign(agent, id, "no-such-account")).StatusCode);
        Assert.Null((await Detail(agent, id)).Assignee);
    }

    [Fact]
    public async Task Missing_Ticket_is_404_and_Customers_cannot_assign()
    {
        var customer = await Customer();
        var id = await Raise(customer);
        var agent = await factory.As("Agent");

        Assert.Equal(HttpStatusCode.NotFound, (await Assign(agent, 99999999, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Assign(customer, id, null)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Assign(factory.CreateClient(), id, null)).StatusCode);
    }

    [Fact]
    public async Task Assignee_filter_combines_with_Status()
    {
        var customer = await Customer();
        var mineOpen = await Raise(customer);
        var minePending = await Raise(customer);
        var unassigned = await Raise(customer);
        var theirs = await Raise(customer);
        var agent = await factory.As("Agent");
        var admin = await factory.As("Admin");
        await Assign(agent, mineOpen, await IdOf(agent));
        await Assign(agent, minePending, await IdOf(agent));
        await Assign(admin, theirs, await IdOf(admin));
        await agent.PostAsJsonAsync($"/api/agent/tickets/{minePending}/messages", new { body = "hi", kind = "Reply" });

        var mine = await Ids(agent, "status=All&assignee=mine");
        Assert.Contains(mineOpen, mine);
        Assert.Contains(minePending, mine);
        Assert.DoesNotContain(theirs, mine);

        var minePendingOnly = await Ids(agent, "status=Pending&assignee=mine");
        Assert.Contains(minePending, minePendingOnly);
        Assert.DoesNotContain(mineOpen, minePendingOnly);

        var none = await Ids(agent, "status=All&assignee=unassigned");
        Assert.Contains(unassigned, none);
        Assert.DoesNotContain(mineOpen, none);

        var all = await Ids(agent, "status=All&assignee=all");
        Assert.All(new[] { mineOpen, unassigned, theirs }, i => Assert.Contains(i, all));
        Assert.Equal(HttpStatusCode.BadRequest, (await agent.GetAsync("/api/agent/tickets?assignee=bogus")).StatusCode);
    }

    [Fact]
    public async Task Queue_rows_show_the_Assignee_name()
    {
        var id = await Raise(await Customer());
        var agent = await factory.As("Agent");
        await Assign(agent, id, await IdOf(agent));

        var rows = (await agent.GetFromJsonAsync<List<AgentTicketSummary>>("/api/agent/tickets?status=All"))!;

        Assert.Equal("Demo Agent", rows.Single(t => t.Id == id).AssigneeDisplayName);
    }

    [Fact]
    public async Task Staff_list_has_Agents_and_Admins_only()
    {
        var customer = await Customer();
        var agent = await factory.As("Agent");

        var staff = (await agent.GetFromJsonAsync<List<StaffMember>>("/api/agent/staff"))!;

        Assert.Contains(staff, s => s.Id == agent.GetFromJsonAsync<MeResponse>("/api/auth/me").Result!.Id);
        Assert.Contains(staff, s => s.DisplayName == "Demo Admin");
        Assert.DoesNotContain(staff, s => s.DisplayName == "Demo Customer");
        Assert.Equal(HttpStatusCode.Forbidden, (await customer.GetAsync("/api/agent/staff")).StatusCode);
    }

    [Fact]
    public async Task Customer_sees_only_the_Assignees_display_name()
    {
        var customer = await Customer();
        var id = await Raise(customer);
        var agent = await factory.As("Agent");
        var agentId = await IdOf(agent);
        await Assign(agent, id, agentId);

        var raw = await customer.GetStringAsync($"/api/tickets/{id}");

        Assert.Contains("\"assigneeDisplayName\":\"Demo Agent\"", raw);
        Assert.DoesNotContain(agentId, raw);
        Assert.DoesNotContain("demo-agent@", raw);
    }
}
