using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Agent DTOs are separate from the Customer ones on purpose: Internal Notes (#6) and Triage fields (#8)
// get added here only, so a Customer response can't leak them through a forgotten filter.
public record AgentTicketSummary(int Id, string Subject, TicketStatus Status, string CustomerDisplayName, DateTimeOffset CreatedAt);

public record AgentCustomer(string DisplayName, string Email);

public record AgentMessageDto(int Id, string AuthorDisplayName, bool AuthorIsCustomer, string Body, DateTimeOffset CreatedAt);

public record AgentTicketDetail(
    int Id, string Subject, TicketStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    AgentCustomer Customer, List<AgentMessageDto> Messages);

public static class AgentEndpoints
{
    public static void MapAgent(this RouteGroupBuilder api)
    {
        // Agent policy admits Agents and Admins. Single organization: every Agent sees every Ticket.
        var tickets = api.MapGroup("/agent/tickets").RequireAuthorization(Policies.Agent);

        // shortcut: unpaged; add paging when the Queue plausibly exceeds a few hundred Tickets.
        tickets.MapGet("/", async (string? status, AppDbContext db) =>
        {
            status ??= "Open";
            var all = status.Equals("All", StringComparison.OrdinalIgnoreCase);
            if (!all && !Enum.TryParse<TicketStatus>(status, ignoreCase: true, out _))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be Open, Pending, Resolved or All."],
                });
            var wanted = all ? (TicketStatus?)null : Enum.Parse<TicketStatus>(status, ignoreCase: true);

            var queue = await db.Tickets
                .Where(t => wanted == null || t.Status == wanted)
                .OrderBy(t => t.CreatedAt).ThenBy(t => t.Id)
                .Select(t => new AgentTicketSummary(t.Id, t.Subject, t.Status, t.Customer.DisplayName, t.CreatedAt))
                .ToListAsync();
            return Results.Ok(queue);
        }).Produces<List<AgentTicketSummary>>().ProducesValidationProblem();

        tickets.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var detail = await db.Tickets
                .Where(t => t.Id == id)
                .Select(t => new AgentTicketDetail(
                    t.Id, t.Subject, t.Status, t.CreatedAt, t.UpdatedAt,
                    new AgentCustomer(t.Customer.DisplayName, t.Customer.Email!),
                    t.Messages
                        .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                        .Select(m => new AgentMessageDto(m.Id, m.Author.DisplayName, m.AuthorId == t.CustomerId, m.Body, m.CreatedAt))
                        .ToList()))
                .FirstOrDefaultAsync();
            return detail is null ? Results.Problem(statusCode: StatusCodes.Status404NotFound) : Results.Ok(detail);
        }).Produces<AgentTicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);
    }
}
