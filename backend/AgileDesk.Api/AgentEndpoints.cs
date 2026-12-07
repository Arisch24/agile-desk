using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Agent DTOs are separate from the Customer ones on purpose: Internal Notes (#6) and Triage fields (#8)
// get added here only, so a Customer response can't leak them through a forgotten filter.
public record AgentTicketSummary(
    int Id, string Subject, TicketStatus Status, string CustomerDisplayName, string? AssigneeDisplayName, DateTimeOffset CreatedAt, TriageInfo Triage);

public record StaffMember(string Id, string DisplayName);

public record AgentAssignee(string Id, string DisplayName);

public record AssignRequest(string? AgentId);

// Strings, not enums: a JSON enum converter would also accept raw numbers like 99.
public record TriageOverrideRequest(string? Category = null, string? Priority = null, string? Sentiment = null);

public record AgentCustomer(string DisplayName, string Email);

public record AgentMessageDto(
    int Id, string AuthorDisplayName, bool AuthorIsCustomer, MessageKind Kind, string Body, DateTimeOffset CreatedAt,
    bool AuthorIsAssistant);

public record AgentPostMessageRequest(
    [Required, StringLength(5000)] string Body, MessageKind Kind = MessageKind.Reply, bool Resolve = false);

public record AgentTicketDetail(
    int Id, string Subject, TicketStatus Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    AgentCustomer Customer, AgentAssignee? Assignee, TriageInfo Triage, List<AgentMessageDto> Messages,
    DraftDto? Draft = null, AssistantStop? AssistantStoppedReason = null);

public static class AgentEndpoints
{
    public static void MapAgent(this RouteGroupBuilder api)
    {
        // Admins pass the Agent policy and are assignable like any Agent.
        api.MapGet("/agent/staff", async (UserManager<AppUser> users) =>
        {
            var staff = (await users.GetUsersInRoleAsync(Roles.Agent)).Concat(await users.GetUsersInRoleAsync(Roles.Admin));
            return staff.Where(u => u.DeactivatedAt is null).DistinctBy(u => u.Id).OrderBy(u => u.DisplayName).ThenBy(u => u.Id)
                .Select(u => new StaffMember(u.Id, u.DisplayName)).ToList();
        }).RequireAuthorization(Policies.Agent).Produces<List<StaffMember>>();

        // Agent policy admits Agents and Admins. Single organization: every Agent sees every Ticket.
        var tickets = api.MapGroup("/agent/tickets").RequireAuthorization(Policies.Agent);

        // shortcut: unpaged; add paging when the Queue plausibly exceeds a few hundred Tickets.
        tickets.MapGet("/", async (string? status, string? assignee, string? category, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db) =>
        {
            status ??= "Open";
            var all = status.Equals("All", StringComparison.OrdinalIgnoreCase);
            if (!all && !Enum.TryParse<TicketStatus>(status, ignoreCase: true, out _))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be Open, Pending, Resolved or All."],
                });
            var wanted = all ? (TicketStatus?)null : Enum.Parse<TicketStatus>(status, ignoreCase: true);

            assignee ??= "all";
            if (!new[] { "all", "mine", "unassigned" }.Contains(assignee, StringComparer.OrdinalIgnoreCase))
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["assignee"] = ["Assignee must be mine, unassigned or all."],
                });

            var untriagedOnly = "untriaged".Equals(category, StringComparison.OrdinalIgnoreCase);
            TicketCategory? wantedCategory = null;
            if (category is not null && !untriagedOnly)
            {
                if (!Enum.TryParse<TicketCategory>(category, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["category"] = ["Category must be Billing, Technical, Account, FeatureRequest, Other or Untriaged."],
                    });
                wantedCategory = parsed;
            }

            var me = users.GetUserId(principal)!;
            var mine = assignee.Equals("mine", StringComparison.OrdinalIgnoreCase);
            var unassigned = assignee.Equals("unassigned", StringComparison.OrdinalIgnoreCase);

            var queue = await db.Tickets
                .Where(t => wanted == null || t.Status == wanted)
                .Where(t => !mine || t.AssigneeId == me)
                .Where(t => !unassigned || t.AssigneeId == null)
                .Where(t => wantedCategory == null || t.Category == wantedCategory)
                .Where(t => !untriagedOnly || t.Category == null || t.Priority == null || t.Sentiment == null)
                // Untriaged first so nothing the AI missed is overlooked, then Priority (Urgent first), then oldest.
                .OrderByDescending(t => t.Category == null || t.Priority == null || t.Sentiment == null)
                .ThenByDescending(t => t.Priority == TicketPriority.Urgent ? 3 : t.Priority == TicketPriority.High ? 2 : t.Priority == TicketPriority.Normal ? 1 : 0)
                .ThenBy(t => t.CreatedAt).ThenBy(t => t.Id)
                .Select(t => new AgentTicketSummary(t.Id, t.Subject, t.Status, t.Customer.DisplayName, t.Assignee == null ? null : t.Assignee.DisplayName, t.CreatedAt, TriageOf(t)))
                .ToListAsync();
            return Results.Ok(queue);
        }).Produces<List<AgentTicketSummary>>().ProducesValidationProblem();

        tickets.MapGet("/{id:int}", async (int id, AppDbContext db) =>
        {
            var detail = await LoadDetail(db, id);
            return detail is null ? Results.Problem(statusCode: StatusCodes.Status404NotFound) : Results.Ok(detail);
        }).Produces<AgentTicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);

        tickets.MapPost("/{id:int}/messages", async (
            int id, AgentPostMessageRequest req, ClaimsPrincipal principal, UserManager<AppUser> users, AppDbContext db, TicketNotifier live) =>
        {
            if (req.Kind == MessageKind.InternalNote && req.Resolve)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["resolve"] = ["An Internal Note can't resolve a Ticket."],
                });
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            ticket.Post(new Message
            {
                AuthorId = users.GetUserId(principal)!, Body = req.Body.Trim(), Kind = req.Kind, CreatedAt = DateTimeOffset.UtcNow,
            }, req.Resolve);
            if (req.Kind == MessageKind.Reply) ticket.AssistantStoppedReason ??= AssistantStop.AgentReplied;
            await db.SaveChangesAsync();
            // The Customer has been answered, so the draft is spent.
            if (req.Kind == MessageKind.Reply) await db.TicketDrafts.Where(d => d.TicketId == id).ExecuteDeleteAsync();
            await live.Changed(id, ticket.CustomerId, customerSees: req.Kind != MessageKind.InternalNote);
            return Results.Ok(await LoadDetail(db, id));
        }).Produces<AgentTicketDetail>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Last write wins. "Take" is the UI sending the caller's own id.
        tickets.MapPut("/{id:int}/assignee", async (int id, AssignRequest req, UserManager<AppUser> users, AppDbContext db, TicketNotifier live) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            if (req.AgentId is not null)
            {
                var target = await users.FindByIdAsync(req.AgentId);
                if (target is null || target.DeactivatedAt is not null || !(await users.IsInRoleAsync(target, Roles.Agent) || await users.IsInRoleAsync(target, Roles.Admin)))
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["agentId"] = ["Tickets can only be assigned to an Agent or Admin."],
                    });
            }
            ticket.AssigneeId = req.AgentId;
            if (req.AgentId is not null) ticket.AssistantStoppedReason ??= AssistantStop.Assigned;
            await db.SaveChangesAsync();
            await live.Changed(id, ticket.CustomerId);
            return Results.Ok(await LoadDetail(db, id));
        }).Produces<AgentTicketDetail>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        // Partial update: only the fields sent change, and each changed field is marked as set by an Agent.
        tickets.MapPatch("/{id:int}/triage", async (int id, TriageOverrideRequest req, AppDbContext db, TicketNotifier live) =>
        {
            var errors = new Dictionary<string, string[]>();
            TicketCategory? category = null; TicketPriority? priority = null; TicketSentiment? sentiment = null;
            if (req.Category is not null)
            { if (Triaging.TryName(req.Category, out TicketCategory c)) category = c; else errors["category"] = ["Category must be Billing, Technical, Account, FeatureRequest or Other."]; }
            if (req.Priority is not null)
            { if (Triaging.TryName(req.Priority, out TicketPriority p)) priority = p; else errors["priority"] = ["Priority must be Low, Normal, High or Urgent."]; }
            if (req.Sentiment is not null)
            { if (Triaging.TryName(req.Sentiment, out TicketSentiment s)) sentiment = s; else errors["sentiment"] = ["Sentiment must be Positive, Neutral or Negative."]; }
            if (errors.Count == 0 && req.Category is null && req.Priority is null && req.Sentiment is null)
                errors["triage"] = ["Send at least one of category, priority or sentiment."];
            if (errors.Count > 0) return Results.ValidationProblem(errors);

            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            ticket.OverrideTriage(category, priority, sentiment);
            await db.SaveChangesAsync();
            await live.Changed(id, ticket.CustomerId, customerSees: false);
            return Results.Ok(await LoadDetail(db, id));
        }).Produces<AgentTicketDetail>().ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);

        tickets.MapPost("/{id:int}/resolve", async (int id, AppDbContext db, TicketNotifier live) =>
        {
            var ticket = await db.Tickets.FindAsync(id);
            if (ticket is null) return Results.Problem(statusCode: StatusCodes.Status404NotFound);

            ticket.Resolve(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync();
            await live.Changed(id, ticket.CustomerId);
            return Results.Ok(await LoadDetail(db, id));
        }).Produces<AgentTicketDetail>().ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static TriageInfo TriageOf(Ticket t) => new(
        t.Category, t.Priority, t.Sentiment, t.CategorySource, t.PrioritySource, t.SentimentSource, t.TriageRationale);

    private static async Task<AgentTicketDetail?> LoadDetail(AppDbContext db, int id)
    {
        var detail = await Detail(db, id);
        var draft = await db.TicketDrafts.AsNoTracking().FirstOrDefaultAsync(d => d.TicketId == id);
        if (detail is null) return null;
        var stopped = await db.Tickets.Where(t => t.Id == id).Select(t => t.AssistantStoppedReason).FirstAsync();
        return detail with { Draft = draft is null ? null : Drafting.ToDto(draft), AssistantStoppedReason = stopped };
    }

    private static Task<AgentTicketDetail?> Detail(AppDbContext db, int id) =>
        db.Tickets
            .Where(t => t.Id == id)
            .Select(t => new AgentTicketDetail(
                t.Id, t.Subject, t.Status, t.CreatedAt, t.UpdatedAt,
                new AgentCustomer(t.Customer.DisplayName, t.Customer.Email!),
                t.Assignee == null ? null : new AgentAssignee(t.Assignee.Id, t.Assignee.DisplayName),
                TriageOf(t),
                t.Messages
                    .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
                    .Select(m => new AgentMessageDto(m.Id, m.Author.DisplayName, m.AuthorId == t.CustomerId, m.Kind, m.Body, m.CreatedAt, m.Author.IsAssistant))
                    .ToList()))
            .FirstOrDefaultAsync();
}
