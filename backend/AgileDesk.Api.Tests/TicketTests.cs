using System.Net;
using System.Net.Http.Json;

namespace AgileDesk.Api.Tests;

[Collection("api")]
public class TicketTests(ApiFactory factory)
{
    private async Task<HttpClient> CustomerClient(string name = "Pat")
    {
        var client = factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/register",
            new { email = $"{Guid.NewGuid():N}@test.example", password = "Passw0rdTest", displayName = name });
        res.EnsureSuccessStatusCode();
        return client;
    }

    private Task<HttpClient> AgentClient() => factory.As("Agent");

    private static Task<HttpResponseMessage> Raise(HttpClient c, string subject = "Printer on fire", string message = "It is smoking.") =>
        c.PostAsJsonAsync("/api/tickets", new { subject, message });

    [Fact]
    public async Task Create_returns_an_Open_Ticket_with_the_first_Reply_by_the_Customer()
    {
        var client = await CustomerClient("Pat");

        var res = await Raise(client);

        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var ticket = (await res.Content.ReadFromJsonAsync<TicketDetail>())!;
        Assert.Equal(TicketStatus.Open, ticket.Status);
        var message = Assert.Single(ticket.Messages);
        Assert.Equal(("Pat", true, "It is smoking."), (message.AuthorDisplayName, message.AuthorIsCustomer, message.Body));
    }

    [Fact]
    public async Task Blank_subject_or_oversized_message_is_400()
    {
        var client = await CustomerClient();

        Assert.Equal(HttpStatusCode.BadRequest, (await Raise(client, subject: "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Raise(client, message: new string('x', 5001))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Raise(client, subject: new string('x', 201))).StatusCode);
    }

    [Fact]
    public async Task Mine_lists_only_own_Tickets_most_recently_updated_first()
    {
        var client = await CustomerClient();
        var other = await CustomerClient();
        await Raise(client, "first");
        await Raise(client, "second");
        await Raise(other, "not mine");

        var mine = await client.GetFromJsonAsync<List<TicketSummary>>("/api/tickets/mine");

        Assert.Equal(["second", "first"], mine!.Select(t => t.Subject));
    }

    [Fact]
    public async Task Another_Customers_Ticket_is_404()
    {
        var owner = await CustomerClient();
        var other = await CustomerClient();
        var ticket = (await (await Raise(owner)).Content.ReadFromJsonAsync<TicketDetail>())!;

        Assert.Equal(HttpStatusCode.OK, (await owner.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode);
    }

    [Fact]
    public async Task Agent_cannot_raise_a_Ticket_and_anonymous_is_401()
    {
        Assert.Equal(HttpStatusCode.Forbidden, (await Raise(await AgentClient())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Raise(factory.CreateClient())).StatusCode);
    }
}
