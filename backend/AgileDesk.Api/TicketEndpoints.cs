using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

public record CreateTicketRequest(
    [Required, StringLength(200)] string Subject,
    [Required, StringLength(5000)] string Message);

public record PostMessageRequest([Required, StringLength(5000)] string Body);

public record TicketSummary(int Id, string Subject, TicketStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);

public record MessageDto(
    int Id, string AuthorDisplayName, bool AuthorIsCustomer, string Body, DateTimeOffset CreatedAt, bool AuthorIsAssistant);

// Customers see only the Assignee's display name, nothing else about them.
public record TicketDetail(
    int Id, string Subject, TicketStatus Status, DateTimeOffset CreatedAt, string? AssigneeDisplayName, List<MessageDto> Messages,
    bool CanAskForHuman);

public record QuotaResponse(int Limit, int Remaining);

public static class TicketEndpoints
{
    public static void MapTickets(this RouteGroupBuilder api)
    {
        // The caller's own daily limit, counted the same way it is enforced.
        api.MapGet("/quota", async (ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, IConfiguration config) =>
        {
            var caller = (await users.GetUserAsync(principal))!;
            int limit, used;
            if (principal.IsInRole(Roles.Customer))
            {
                limit = TicketCap(caller, config);
                used = await RaisedToday(db, caller.Id);
            }
            else
            {
                limit = KbEndpoints.SuggestionCap(caller, config);
                var pool = KbEndpoints.SuggestionPool(caller);
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                used = await db.AiUsages.Where(x => x.UserId == pool && x.Day == today && x.Purpose == "suggest")
                    .Select(x => x.Calls).FirstOrDefaultAsync();
            }
            return new QuotaResponse(limit, Math.Max(0, limit - used));
        }).RequireAuthorization();

        // Only Customers raise Tickets; an Agent gets 403 and anonymous gets 401.
        var tickets = api.MapGroup("/tickets").RequireAuthorization(Policies.Customer);

        tickets.MapPost("/", async (
            CreateTicketRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db,
            TriageQueue triage, TicketNotifier live, IConfiguration config) =>
        {
            var now = DateTimeOffset.UtcNow;
            var customer = (await users.GetUserAsync(principal))!;
            var customerId = customer.Id;

            var cap = TicketCap(customer, config);
            if (await RaisedToday(db, customerId) >= cap)
                return Results.Problem(
                    $"You've reached today's limit of {cap} Tickets. Try again tomorrow (UTC).",
                    statusCode: StatusCodes.Status429TooManyRequests);

            var ticket = new Ticket
            {
                CustomerId = customerId,
                Subject = req.Subject.Trim(),
                Status = TicketStatus.Open,
                CreatedAt = now,
                UpdatedAt = now,
                Messages =
                [
                    new Message { AuthorId = customerId, Body = req.Message.Trim(), Kind = MessageKind.Reply, CreatedAt = now },
                ],
            };
            db.Tickets.Add(ticket);
            await db.SaveChangesAsync();
            triage.Enqueue(ticket.Id); // Triage runs in the background; the Ticket is already saved.
            await live.Changed(ticket.Id, customerId);

            var detail = await LoadDetail(db, ticket.Id, customerId);
            return Results.Created($"/api/tickets/{ticket.Id}", detail);
        }).Produces<TicketDetail>(StatusCodes.Status201Created).ProducesValidationProblem()
          .ProducesProblem(StatusCodes.Status429TooManyRequests).RequireRateLimiting("tickets");

        // shortcut: unpaged; add cursor paging when a Customer can plausibly have > 100 Tickets.
        tickets.MapGet("/mine", async (ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var customerId = users.GetUserId(principal)!;
            return await db.Tickets
                .Where(t => t.CustomerId == customerId)
                .OrderByDescending(t => t.UpdatedAt)
                .Select(t => new TicketSummary(t.Id, t.Subject, t.Status, t.CreatedAt, t.UpdatedAt))
                .ToListAsync();
        }).Produces<List<TicketSummary>>();

        // 404 (not 403) for someone else's Ticket: don't reveal that it exists.
        tickets.MapGet("/{id:int}", async (int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            var detail = await LoadDetail(db, id, users.GetUserId(principal)!);
            return detail is null ? Results.Problem(statusCode: StatusCodes.Status404NotFound) : Results.Ok(detail);
        }).Produces<TicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);

        tickets.MapPost("/{id:int}/messages", async (
            int id, PostMessageRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, TicketNotifier live,
            AssistQueue assist) =>
        {
            var customerId = users.GetUserId(principal)!;
            var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id && t.CustomerId == customerId);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            // Always a Reply: Customers can't write Internal Notes.
            ticket.Post(new Message
            {
                AuthorId = customerId, Body = req.Body.Trim(), Kind = MessageKind.Reply, CreatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
            assist.Enqueue(id);
            await live.Changed(id, customerId);
            return Results.Ok(await LoadDetail(db, id, customerId));
        }).Produces<TicketDetail>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound)
          .ProducesProblem(StatusCodes.Status429TooManyRequests).RequireRateLimiting("tickets");

        tickets.MapPost("/{id:int}/human", async (
            int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, TicketNotifier live) =>
        {
            var customerId = users.GetUserId(principal)!;
            var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id && t.CustomerId == customerId);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            ticket.AskForHuman(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            await live.Changed(id, customerId);
            return Results.Ok(await LoadDetail(db, id, customerId));
        }).Produces<TicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);

        tickets.MapPost("/{id:int}/resolve", async (
            int id, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, TicketNotifier live) =>
        {
            var customerId = users.GetUserId(principal)!;
            var ticket = await db.Tickets.FirstOrDefaultAsync(t => t.Id == id && t.CustomerId == customerId);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            ticket.Resolve(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            await live.Changed(id, customerId);
            return Results.Ok(await LoadDetail(db, id, customerId));
        }).Produces<TicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);
    }

    // Customers never see Internal Notes.
    private static Task<TicketDetail?> LoadDetail(AppDbContext db, int id, string customerId) =>
        db.Tickets
            .Where(t => t.Id == id && t.CustomerId == customerId)
            .Select(t => new TicketDetail(
                t.Id, t.Subject, t.Status, t.CreatedAt, t.Assignee == null ? null : t.Assignee.DisplayName,
                t.Messages
                    .Where(m => m.Kind == MessageKind.Reply)
                    .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                    .Select(m => new MessageDto(m.Id, m.Author.DisplayName, m.AuthorId == t.CustomerId, m.Body, m.CreatedAt, m.Author.IsAssistant))
                    .ToList(),
                t.AssistantStoppedReason == null && t.Messages.Any(m => m.Author.IsAssistant)))
            .FirstOrDefaultAsync();

    // The shared demo Customer gets a higher cap: every visitor uses the same account.
    private static int TicketCap(AppUser customer, IConfiguration config) =>
        customer.IsDemo ? config.GetValue("Limits:DemoTicketsPerDay", 20) : config.GetValue("Limits:TicketsPerDay", 10);

    private static Task<int> RaisedToday(AppDbContext db, string customerId)
    {
        var midnight = new DateTimeOffset(DateTimeOffset.UtcNow.UtcDateTime.Date, TimeSpan.Zero);
        return db.Tickets.CountAsync(t => t.CustomerId == customerId && t.CreatedAt >= midnight);
    }
}
