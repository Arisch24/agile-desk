using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// Puts the public demo back to a clean, known state once a UTC day (#13).
// Removed: every Ticket, every self-signed-up Customer, and whatever demo accounts created.
// Kept: the real Admin, staff and Articles the real Admin made, settings and the day's AI usage counters.
public static class DemoReset
{
    private const string LastKey = "Demo:LastReset";

    public static async Task RunAsync(IServiceProvider services, bool onlyIfDue, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var config = sp.GetRequiredService<IConfiguration>();
        if (!config.GetValue<bool>("Demo:Enabled")) return;
        var db = sp.GetRequiredService<AppDbContext>();
        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("O");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(13)", ct); // one reset at a time
        var last = await db.AppSettings.FindAsync([LastKey], ct);
        if (onlyIfDue && last?.Value == today) return;

        var seeded = DemoAccount.FromConfig(config).Select(d => users.NormalizeEmail(d.Email)).ToList();
        await db.Tickets.ExecuteDeleteAsync(ct); // Messages and drafts cascade
        await db.KbArticles.Where(a => a.IsDemo && a.CreatedById != null).ExecuteDeleteAsync(ct);
        var customers = from ur in db.UserRoles
                        join r in db.Roles on ur.RoleId equals r.Id
                        where r.Name == Roles.Customer
                        select ur.UserId;
        await db.Users.Where(u => !u.IsAssistant && !seeded.Contains(u.NormalizedEmail!) && (u.IsDemo || customers.Contains(u.Id)))
            .ExecuteDeleteAsync(ct);

        // The Admin (from secrets) and the demo logins must always work afterwards.
        var admin = users.NormalizeEmail(config["Seed:AdminEmail"]);
        await db.Users.Where(u => u.NormalizedEmail == admin || seeded.Contains(u.NormalizedEmail!))
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.DeactivatedAt, (DateTimeOffset?)null), ct);
        await Seeder.SeedAsync(users, sp.GetRequiredService<RoleManager<IdentityRole>>(), db, config,
            sp.GetRequiredService<ILogger<AppDbContext>>());
        await SeedTickets(db, users, config, ct);

        if (last is null) db.AppSettings.Add(last = new AppSetting { Key = LastKey });
        last.Value = today;
        last.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    private static async Task SeedTickets(AppDbContext db, UserManager<AppUser> users, IConfiguration config, CancellationToken ct)
    {
        var accounts = DemoAccount.FromConfig(config);
        async Task<string?> Id(string role) =>
            accounts.FirstOrDefault(a => a.Role == role) is { } a ? (await users.FindByEmailAsync(a.Email))?.Id : null;
        if (await Id(Roles.Customer) is not { } customer || await Id(Roles.Agent) is not { } agent) return;

        // Dated before today, so they don't use up the demo Customer's daily Ticket limit.
        var today = new DateTimeOffset(DateTime.UtcNow.Date, TimeSpan.Zero);
        Ticket Sample(int hoursAgo, string subject, string message, TicketCategory category, TicketPriority priority,
            TicketSentiment sentiment, string rationale)
        {
            var at = today.AddHours(-hoursAgo);
            var t = new Ticket { CustomerId = customer, Subject = subject, CreatedAt = at, UpdatedAt = at };
            t.Post(new Message { AuthorId = customer, Body = message, Kind = MessageKind.Reply, CreatedAt = at });
            t.ApplyAi(new TriageResult(category, priority, sentiment, rationale));
            return t;
        }
        void Answer(Ticket t, string body, MessageKind kind = MessageKind.Reply, bool resolve = false) =>
            t.Post(new Message { AuthorId = agent, Body = body, Kind = kind, CreatedAt = t.CreatedAt.AddHours(1) }, resolve);

        var charged = Sample(5, "Charged twice this month", "I can see two identical charges on my card. Can you refund one?",
            TicketCategory.Billing, TicketPriority.Urgent, TicketSentiment.Negative, "A double charge puts the Customer's money at risk.");
        Answer(charged, "Check last month's invoice too before refunding.", MessageKind.InternalNote);
        var safari = Sample(20, "Login keeps looping in Safari", "I enter my password and land on the login page again.",
            TicketCategory.Technical, TicketPriority.High, TicketSentiment.Neutral, "The Customer cannot sign in.");
        var export = Sample(30, "How do I export my data?", "I need a copy of my past tickets for our records.",
            TicketCategory.Account, TicketPriority.Low, TicketSentiment.Neutral, "A routine how-to question.");
        Answer(export, "Go to Settings, then Data, then Export. The CSV is emailed to you.");
        var thanks = Sample(55, "Dark mode would be great", "Love the product. Any plans for a dark mode?",
            TicketCategory.FeatureRequest, TicketPriority.Low, TicketSentiment.Positive, "A friendly feature request.");
        Answer(thanks, "Thanks! I've passed it to the product team.", resolve: true);

        db.Tickets.AddRange(charged, safari, export, thanks);
    }
}

// The free host sleeps, so a midnight timer would often be missed: check on wake-up and then hourly.
public class DemoResetService(IServiceProvider services, IConfiguration config, ILogger<DemoResetService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!config.GetValue<bool>("Demo:Reseed")) return;
        do
        {
            try { await DemoReset.RunAsync(services, onlyIfDue: true, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception e) { log.LogError(e, "Demo reset failed; will try again."); }
            await Task.Delay(TimeSpan.FromHours(1), ct);
        } while (!ct.IsCancellationRequested);
    }
}
