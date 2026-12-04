using System.Net;
using System.Net.Http.Json;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class AdminTests(ApiFactory factory)
{
    private const string Password = "Passw0rdTest";

    private async Task<HttpClient> LogIn(string email, string password)
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/login", new { email, password })).EnsureSuccessStatusCode();
        return client;
    }

    private Task<HttpClient> RealAdmin() => LogIn(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

    private static async Task<StaffRow> CreateAgent(HttpClient admin, string? name = null)
    {
        var email = $"{Guid.NewGuid():N}@test.example";
        var res = await admin.PostAsJsonAsync("/api/admin/staff", new { email, displayName = name ?? "New Agent", password = Password });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<StaffRow>())!;
    }

    private static Task<HttpResponseMessage> Deactivate(HttpClient admin, string id) =>
        admin.PostAsync($"/api/admin/staff/{id}/deactivate", null);

    private async Task<StaffRow> StaffRowOf(HttpClient admin, string id) =>
        (await admin.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!.Single(r => r.Id == id);

    private static async Task<int> RaiseTicket(HttpClient customer)
    {
        var res = await customer.PostAsJsonAsync("/api/tickets", new { subject = "Help", message = "It broke." });
        res.EnsureSuccessStatusCode();
        return (await res.Content.ReadFromJsonAsync<TicketDetail>())!.Id;
    }

    private async Task<HttpClient> NewCustomer()
    {
        var client = factory.CreateClient();
        (await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = Password, displayName = "Pat" })).EnsureSuccessStatusCode();
        return client;
    }

    [Fact]
    public async Task A_created_Agent_can_log_in_and_land_as_Agent()
    {
        var admin = await RealAdmin();
        var agent = await CreateAgent(admin);

        var client = await LogIn(agent.Email, Password);
        Assert.Equal("Agent", (await client.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Role);
        Assert.Contains((await admin.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!, r => r.Id == agent.Id && r.Active);
    }

    [Fact]
    public async Task Duplicate_email_and_weak_password_are_rejected()
    {
        var admin = await RealAdmin();
        var agent = await CreateAgent(admin);

        var dup = await admin.PostAsJsonAsync("/api/admin/staff", new { agent.Email, displayName = "X", password = Password });
        var weak = await admin.PostAsJsonAsync("/api/admin/staff", new { email = $"{Guid.NewGuid():N}@test.example", displayName = "X", password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, dup.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
    }

    [Fact]
    public async Task Promote_makes_an_Admin_who_can_manage_staff()
    {
        var admin = await RealAdmin();
        var agent = await CreateAgent(admin);

        (await admin.PostAsync($"/api/admin/staff/{agent.Id}/promote", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"/api/admin/staff/{agent.Id}/promote", null)).EnsureSuccessStatusCode(); // no-op

        var promoted = await LogIn(agent.Email, Password);
        Assert.Equal("Admin", (await promoted.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Role);
        (await promoted.GetAsync("/api/admin/staff")).EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Deactivation_blocks_login_ends_open_sessions_and_releases_Tickets()
    {
        var admin = await RealAdmin();
        var agent = await CreateAgent(admin, "Leaving Larry");
        var session = await LogIn(agent.Email, Password); // open before deactivation
        var customer = await NewCustomer();
        var id = await RaiseTicket(customer);
        (await session.PutAsJsonAsync($"/api/agent/tickets/{id}/assignee", new { agentId = agent.Id })).EnsureSuccessStatusCode();
        (await session.PostAsJsonAsync($"/api/agent/tickets/{id}/messages", new { body = "On it", kind = "Reply" })).EnsureSuccessStatusCode();

        (await Deactivate(admin, agent.Id)).EnsureSuccessStatusCode();

        var login = await factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email = agent.Email, password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);

        var seen = (await admin.GetFromJsonAsync<AgentTicketDetail>($"/api/agent/tickets/{id}"))!;
        Assert.Null(seen.Assignee);
        Assert.Contains(seen.Messages, m => m.AuthorDisplayName == "Leaving Larry");
        Assert.DoesNotContain((await admin.GetFromJsonAsync<List<StaffMember>>("/api/agent/staff"))!, s => s.Id == agent.Id);
        Assert.False((await StaffRowOf(admin, agent.Id)).Active);

        var assign = await admin.PutAsJsonAsync($"/api/agent/tickets/{id}/assignee", new { agentId = agent.Id });
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
    }

    [Fact]
    public async Task Deactivating_twice_is_fine_but_not_yourself_or_a_Customer()
    {
        var admin = await RealAdmin();
        var agent = await CreateAgent(admin);
        var me = (await admin.GetFromJsonAsync<MeResponse>("/api/auth/me"))!;
        var customer = await NewCustomer();
        var customerId = (await customer.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Id;

        (await Deactivate(admin, agent.Id)).EnsureSuccessStatusCode();
        (await Deactivate(admin, agent.Id)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.BadRequest, (await Deactivate(admin, me.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Deactivate(admin, customerId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Deactivate(admin, "nobody")).StatusCode);
    }

    [Fact]
    public async Task Only_Admins_reach_the_admin_endpoints()
    {
        var agent = await factory.As("Agent");
        var customer = await NewCustomer();
        var anon = factory.CreateClient();
        var body = JsonContent.Create(new { email = "x@test.example", displayName = "X", password = Password });

        foreach (var (client, expected) in new[] { (agent, HttpStatusCode.Forbidden), (customer, HttpStatusCode.Forbidden), (anon, HttpStatusCode.Unauthorized) })
        {
            Assert.Equal(expected, (await client.GetAsync("/api/admin/staff")).StatusCode);
            Assert.Equal(expected, (await client.PostAsync("/api/admin/staff", body)).StatusCode);
            Assert.Equal(expected, (await client.PostAsync("/api/admin/staff/x/promote", null)).StatusCode);
            Assert.Equal(expected, (await client.PostAsync("/api/admin/staff/x/deactivate", null)).StatusCode);
        }
    }

    [Fact]
    public async Task The_demo_Admin_cannot_touch_the_real_Admin_or_the_seeded_demo_accounts()
    {
        var real = await RealAdmin();
        var demoAdmin = await factory.As("Admin");
        var realId = (await real.GetFromJsonAsync<MeResponse>("/api/auth/me"))!.Id;
        var staff = await demoAdmin.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff");
        var demoAgent = staff!.Single(r => r.Email == "demo-agent@agiledesk.example");

        Assert.Equal(HttpStatusCode.Forbidden, (await Deactivate(demoAdmin, realId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Deactivate(demoAdmin, demoAgent.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await demoAdmin.PostAsync($"/api/admin/staff/{demoAgent.Id}/promote", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await real.PostAsync($"/api/admin/staff/{demoAgent.Id}/promote", null)).StatusCode); // protected for everyone
        Assert.True((await StaffRowOf(real, realId)).Active);
    }

    [Fact]
    public async Task The_demo_Admin_never_sees_real_staff_in_the_list()
    {
        var real = await RealAdmin();
        var realAgent = await CreateAgent(real);
        var demoAdmin = await factory.As("Admin");

        var seen = (await demoAdmin.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!;

        Assert.DoesNotContain(seen, r => r.Id == realAgent.Id || r.Email == ApiFactory.AdminEmail);
        Assert.All(seen, r => Assert.True(r.IsDemo));
        Assert.Contains((await real.GetFromJsonAsync<List<StaffRow>>("/api/admin/staff"))!, r => r.Id == realAgent.Id);
    }

    [Fact]
    public async Task The_demo_Admin_manages_the_demo_Agents_it_created()
    {
        var demoAdmin = await factory.As("Admin");
        var agent = await CreateAgent(demoAdmin);

        Assert.True(agent.IsDemo);
        (await Deactivate(demoAdmin, agent.Id)).EnsureSuccessStatusCode();
        Assert.False((await StaffRowOf(demoAdmin, agent.Id)).Active);
    }
}
