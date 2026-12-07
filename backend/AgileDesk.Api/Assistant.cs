using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Why the AI Assistant no longer answers a Ticket. Permanent: from then on it belongs to humans.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AssistantStop { AgentReplied, Assigned, CustomerAskedForHuman, NotAnswerable, ReplyLimit, Escalated }

// ADR 0003: the gates under which an AI draft may be sent to the Customer as a Reply.
public static class Assistant
{
    public const string DisplayName = "Agile Desk AI";
    public const string Email = "assistant@agiledesk.invalid";
    public const string SettingKey = "Bot:Enabled";
    public const int MaxReply = 1200;

    // The Admin's switch in Settings, else config. Off when neither says otherwise.
    public static async Task<bool> Enabled(AppDbContext db, IConfiguration config, CancellationToken ct)
    {
        var saved = await db.AppSettings.AsNoTracking().Where(x => x.Key == SettingKey).Select(x => x.Value).FirstOrDefaultAsync(ct);
        return bool.TryParse(saved, out var on) ? on : config.GetValue(SettingKey, false);
    }

    // The author of bot Replies: no password, no Role, so it can't sign in, be assigned or be managed.
    public static async Task Seed(UserManager<AppUser> users)
    {
        if (await users.FindByEmailAsync(Email) is not null) return;
        var result = await users.CreateAsync(new AppUser { UserName = Email, Email = Email, DisplayName = DisplayName, IsAssistant = true });
        if (!result.Succeeded)
            throw new InvalidOperationException("Seeding the AI Assistant failed: " + string.Join("; ", result.Errors.Select(e => e.Description)));
    }

    // Whether the Assistant may answer this Ticket now, and the reason if it must stop for good.
    public static (bool Eligible, AssistantStop? Stop) Check(
        Ticket t, IReadOnlyList<ThreadMessage> thread, IConfiguration config)
    {
        if (t.Status == TicketStatus.Resolved || t.AssistantStoppedReason is not null) return (false, null);
        if (t.AssigneeId is not null) return (false, AssistantStop.Assigned);
        if (thread.Any(m => !m.FromCustomer && !m.FromAssistant)) return (false, AssistantStop.AgentReplied);
        if (thread.Count(m => m.FromAssistant) >= config.GetValue("Bot:MaxRepliesPerTicket", 2)) return (false, AssistantStop.ReplyLimit);
        // Untriaged isn't a verdict: no answer now, but no permanent stop either.
        if (t.Priority is null || t.Sentiment is null) return (false, null);
        if (t.Priority == TicketPriority.Urgent || t.Sentiment == TicketSentiment.Negative) return (false, AssistantStop.Escalated);
        return (true, null);
    }

    // Plain text, short, and nothing that looks like our prompt leaking back.
    public static bool OutputOk(string text) =>
        text.Length <= MaxReply &&
        !new[] { "<article", "<ticket", "```", Suggesting.SystemMarker, "DATA from untrusted" }
            .Any(bad => text.Contains(bad, StringComparison.OrdinalIgnoreCase));

    public static Task Stop(AppDbContext db, int ticketId, AssistantStop why, CancellationToken ct) =>
        db.Tickets.Where(t => t.Id == ticketId && t.AssistantStoppedReason == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.AssistantStoppedReason, why), ct);

    // Sends the Reply only if nothing changed while the model was thinking. The row lock makes an Agent's
    // reply or assignment either come first (and be seen here) or wait until this commits.
    public static async Task<bool> TryReply(
        AppDbContext db, IConfiguration config, int ticketId, int forMessageId, string body, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""SELECT 1 FROM "Tickets" WHERE "Id" = {ticketId} FOR UPDATE""", ct);
        db.ChangeTracker.Clear();
        var ticket = await db.Tickets.FirstAsync(t => t.Id == ticketId, ct);
        var thread = await Drafting.Thread(db, ticketId, ct);
        if (thread.LastOrDefault()?.Id != forMessageId || !Check(ticket, thread, config).Eligible || !await Enabled(db, config, ct))
            return false;
        var author = await db.Users.Where(u => u.IsAssistant).Select(u => u.Id).FirstAsync(ct);
        // A non-Customer Reply: the Ticket becomes Pending. The Assistant never resolves.
        ticket.Post(new Message { AuthorId = author, Body = body, Kind = MessageKind.Reply, CreatedAt = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
