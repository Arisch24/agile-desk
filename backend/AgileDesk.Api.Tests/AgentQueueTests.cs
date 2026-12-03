using System.Net;
using System.Net.Http.Json;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class AgentQueueTests(ApiFactory factory)
{
    private async Task<(HttpClient Client, string Email)> Customer(string name)
    {
        var client = factory.CreateClient();
        var email = $"{Guid.NewGuid():N}@test.example";
        (await client.PostAsJsonAsync("/api/auth/register", new { email, password = "Passw0rdTest", displayName = name }))
            .EnsureSuccessStatusCode();
        return (client, email);
    }

    private async Task<int> Raise(HttpClient customer, string subject)
    {
        var res = await customer.PostAsJsonAsync("/api/tickets", new { subject, message = "Body of " + subject });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
    }

    private async Task<HttpClient> LoggedIn(string email, string password)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password })).EnsureSuccessStatusCode();
        return client;
    }

    // The real, non-demo staff account (the secret-backed Admin) sees every Customer's Tickets.
    private Task<HttpClient> Staff() => LoggedIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private static async Task<List<int>> QueueIds(HttpClient agent, string url = "/api/agent/tickets") =>
        (await agent.GetFromJsonAsync<List<AgentTicketSummary>>(url))!.Select(t => t.Id).ToList();

    [Fact]
    public async Task Agent_sees_every_Customers_Open_Tickets_oldest_first()
    {
        var (a, _) = await Customer("Ann");
        var (b, _) = await Customer("Bob");
        var first = await Raise(a, "first");
        var second = await Raise(b, "second");
        var agent = await Staff();

        var ids = await QueueIds(agent); // default filter is Open

        Assert.Contains(first, ids);
        Assert.Contains(second, ids);
        Assert.True(ids.IndexOf(first) < ids.IndexOf(second));
    }

    [Fact]
    public async Task Queue_rows_carry_the_Customer_name_and_status()
    {
        var (c, _) = await Customer("Cleo");
        var id = await Raise(c, "needs help");

        var rows = await (await Staff()).GetFromJsonAsync<List<AgentTicketSummary>>("/api/agent/tickets");

        var row = rows!.Single(t => t.Id == id);
        Assert.Equal(("needs help", TicketStatus.Open, "Cleo"), (row.Subject, row.Status, row.CustomerDisplayName));
    }

    [Fact]
    public async Task Status_filter_applies_and_unknown_status_is_400()
    {
        var (c, _) = await Customer("Dan");
        var id = await Raise(c, "filter me");
        var agent = await Staff();

        Assert.Contains(id, await QueueIds(agent, "/api/agent/tickets?status=Open"));
        Assert.Contains(id, await QueueIds(agent, "/api/agent/tickets?status=open"));
        Assert.Contains(id, await QueueIds(agent, "/api/agent/tickets?status=All"));
        Assert.DoesNotContain(id, await QueueIds(agent, "/api/agent/tickets?status=Resolved"));
        Assert.DoesNotContain(id, await QueueIds(agent, "/api/agent/tickets?status=Pending"));
        Assert.Equal(HttpStatusCode.BadRequest, (await agent.GetAsync("/api/agent/tickets?status=Closed")).StatusCode);
    }

    [Fact]
    public async Task Agent_reads_a_Ticket_with_its_Customer_and_thread()
    {
        var (c, email) = await Customer("Eve");
        var id = await Raise(c, "read me");

        var detail = await (await Staff()).GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}");

        Assert.Equal(new AgentCustomer("Eve", email), detail!.Customer);
        var message = Assert.Single(detail.Messages);
        Assert.Equal(("Eve", true, "Body of read me"), (message.AuthorDisplayName, message.AuthorIsCustomer, message.Body));
    }

    [Fact]
    public async Task Missing_Ticket_is_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await (await Staff()).GetAsync("/api/agent/tickets/99999999")).StatusCode);
    }

    [Fact]
    public async Task Admin_works_the_same_Queue()
    {
        var (c, _) = await Customer("Fay");
        var id = await Raise(c, "admin can see");
        var admin = await LoggedIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Contains(id, await QueueIds(admin));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"/api/agent/tickets/{id}")).StatusCode);
    }

    [Fact]
    public async Task Customers_are_403_and_anonymous_is_401()
    {
        var (c, _) = await Customer("Gus");
        var id = await Raise(c, "private");

        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/api/agent/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync($"/api/agent/tickets/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/api/agent/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync($"/api/agent/tickets/{id}")).StatusCode);
    }

    [Theory]
    [InlineData("Agent")]
    [InlineData("Admin")]
    public async Task Demo_staff_only_see_demo_Customers_Tickets(string demoRole)
    {
        var demoCustomer = await factory.As("Customer");
        var (real, _) = await Customer("Real Visitor");
        var demoTicket = await Raise(demoCustomer, "demo ticket");
        var realTicket = await Raise(real, "real ticket");
        var demoStaff = await factory.As(demoRole);

        var seen = await QueueIds(demoStaff, "/api/agent/tickets?status=All");

        Assert.Contains(demoTicket, seen);
        Assert.DoesNotContain(realTicket, seen);
        Assert.Equal(HttpStatusCode.OK, (await demoStaff.GetAsync($"/api/agent/tickets/{demoTicket}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await demoStaff.GetAsync($"/api/agent/tickets/{realTicket}")).StatusCode);

        var staff = await Staff(); // real staff still see both
        var all = await QueueIds(staff, "/api/agent/tickets?status=All");
        Assert.Contains(demoTicket, all);
        Assert.Contains(realTicket, all);
    }
}
