using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Pgvector;

namespace AgileDesk.Api;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DraftStatus { Ready, NoMatch, Skipped, Failed, Sent }

// The latest Suggested Reply of a Ticket, for staff only. One row per Ticket, overwritten; an Agent Reply removes it.
public class TicketDraft
{
    public int TicketId { get; set; }
    public int ForMessageId { get; set; } // the Customer Message it answers
    public DraftStatus Status { get; set; }
    public string? Body { get; set; }
    public string SourcesJson { get; set; } = "[]";
    public string? Reason { get; set; }
    public string? Summary { get; set; } // recap of the thread, long threads only
    public DateTimeOffset CreatedAt { get; set; }
}

public record DraftDto(DraftStatus Status, string? Body, List<KbSource> Sources, string? Reason, int ForMessageId, DateTimeOffset CreatedAt,
    string? Summary = null);

public record ThreadMessage(int Id, bool FromCustomer, string Body, bool FromAssistant, DateTimeOffset CreatedAt);

public record DraftResult(DraftStatus Status, string? Body, List<KbSource> Sources, string? Reason = null, string? Summary = null)
{
    // Set only when the model was asked to answer the Customer directly (Public Articles only).
    public Suggestion? ForCustomer { get; init; }
}

public static class Drafting
{
    public const string NoBudget = "Today's AI budget is used up.";

    // Embed, retrieve, one chat call. Used by the Agent's button and the background worker; throws when the LLM fails.
    public static async Task<DraftResult> Run(
        AppDbContext db, IChatClient chat, IEmbeddingGenerator<string, Embedding<float>> embedder, LlmBudget budget,
        IConfiguration config, string subject, IReadOnlyList<ThreadMessage> thread, int? ceiling, CancellationToken ct,
        bool forCustomer = false, ILogger? log = null)
    {
        var timeout = TimeSpan.FromSeconds(config.GetValue("Suggest:TimeoutSeconds", 30));
        var firstCustomer = thread.FirstOrDefault(m => m.FromCustomer)?.Body ?? "";
        var lastCustomer = thread.LastOrDefault(m => m.FromCustomer)?.Body ?? "";
        var queryText = $"{subject}\n{firstCustomer}\n{lastCustomer}";
        if (queryText.Length > Suggesting.MaxQuery) queryText = queryText[..Suggesting.MaxQuery];

        var skipped = new DraftResult(DraftStatus.Skipped, null, [], NoBudget);
        if (!await budget.TryTake(db, "Suggested Replies", ct, ceiling)) return skipped;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        var emb = await embedder.GenerateAsync([queryText], new EmbeddingGenerationOptions { Dimensions = Kb.Dimensions }, cts.Token);
        if (emb.Count != 1 || emb[0].Vector.Length != Kb.Dimensions) throw new InvalidOperationException("Unexpected embedding size.");

        var query = new Vector(emb[0].Vector);
        List<KbHit> hits = [];
        if (forCustomer)
        {
            // The Assistant may only ever see Public Articles, and may be held to a stricter distance.
            var max = config.GetValue<double?>("Bot:MaxDistance");
            hits = (await KbRetrieval.FindAsync(db, query, config, ct, KbAudience.Public))
                .Where(h => max is null || h.Distance <= max).ToList();
            forCustomer = hits.Count > 0;
        }
        // Nothing public to answer from: still write the Agent's draft from everything.
        if (hits.Count == 0) hits = await KbRetrieval.FindAsync(db, query, config, ct);
        if (hits.Count == 0) return new DraftResult(DraftStatus.NoMatch, null, []);

        if (!await budget.TryTake(db, "Suggested Replies", ct, ceiling)) return skipped;
        cts.CancelAfter(timeout);
        var summarize = thread.Count >= config.GetValue("Assist:SummaryMinReplies", 4);
        var response = await chat.GetResponseAsync(
            Suggesting.Prompt(subject, thread.Select(m => (m.FromCustomer, m.Body)), hits.Select(h => (h.Title, h.Text)), summarize, forCustomer),
            new ChatOptions { ResponseFormat = ChatResponseFormat.Json }, cts.Token);
        var parsed = Suggesting.Parse(response.Text, hits.Count) ?? throw new InvalidOperationException("Unusable draft.");
        // What reached the model, for tuning Kb:RelativeMargin and Bot:MaxDistance. No Ticket or Article text.
        log?.LogInformation("Draft retrieval (article.section=distance): {Hits}; cited {Cited}; answerable {Answerable}",
            string.Join(", ", hits.Select(h => FormattableString.Invariant($"{h.ArticleId}.{h.Section}={h.Distance:F3}"))),
            string.Join(", ", parsed.Cited.Select(n => $"{hits[n - 1].ArticleId}.{hits[n - 1].Section}")),
            forCustomer ? parsed.Answerable : null);
        // Sources are only the Articles the draft says it used, not everything that was retrieved.
        var sources = parsed.Cited.Select(n => hits[n - 1]).DistinctBy(h => h.ArticleId)
            .Select(h => new KbSource(h.ArticleId, h.Title)).ToList();
        return new DraftResult(DraftStatus.Ready, parsed.Draft, sources, Summary: summarize ? parsed.Summary : null)
        {
            ForCustomer = forCustomer ? parsed : null,
        };
    }

    // Replies only: Internal Notes never enter a prompt.
    public static Task<List<ThreadMessage>> Thread(AppDbContext db, int ticketId, CancellationToken ct) =>
        db.Messages.Where(m => m.TicketId == ticketId && m.Kind == MessageKind.Reply)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new ThreadMessage(m.Id, m.AuthorId == m.Ticket.CustomerId, m.Body, m.Author.IsAssistant, m.CreatedAt))
            .ToListAsync(ct);

    // One atomic statement, so the worker and the Agent's button can't collide.
    public static Task Save(AppDbContext db, int ticketId, int forMessageId, DraftResult r, CancellationToken ct)
    {
        var status = r.Status.ToString();
        var sources = JsonSerializer.Serialize(r.Sources);
        var now = DateTimeOffset.UtcNow;
        return db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "TicketDrafts" ("TicketId", "ForMessageId", "Status", "Body", "SourcesJson", "Reason", "CreatedAt", "Summary")
            VALUES ({ticketId}, {forMessageId}, {status}, {r.Body}, {sources}, {r.Reason}, {now}, {r.Summary})
            ON CONFLICT ("TicketId") DO UPDATE SET "ForMessageId" = EXCLUDED."ForMessageId", "Status" = EXCLUDED."Status",
              "Body" = EXCLUDED."Body", "SourcesJson" = EXCLUDED."SourcesJson", "Reason" = EXCLUDED."Reason", "CreatedAt" = EXCLUDED."CreatedAt", "Summary" = EXCLUDED."Summary"
            """, ct);
    }

    public static DraftDto ToDto(TicketDraft d) => new(
        d.Status, d.Body, JsonSerializer.Deserialize<List<KbSource>>(d.SourcesJson) ?? [], d.Reason, d.ForMessageId, d.CreatedAt, d.Summary);
}

// Ticket Ids with a new Customer Message. Like Triage: never on the request path, one at a time.
public class AssistQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(new() { SingleReader = true });
    public void Enqueue(int ticketId) => _channel.Writer.TryWrite(ticketId);
    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public class AssistWorker(
    AssistQueue queue, IServiceScopeFactory scopes, IConfiguration config, TicketNotifier live, LlmBudget budget, LlmClients llm, ILogger<AssistWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await RequeueRecent(ct);
        await foreach (var id in queue.ReadAllAsync(ct))
        {
            try { await Assist(id, ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception e) { log.LogError(e, "Auto-draft for Ticket {Id} crashed.", id); }
        }
    }

    // Messages that arrived just before the app stopped (Render sleeps). Older ones would be stale.
    private async Task RequeueRecent(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var since = DateTimeOffset.UtcNow.AddHours(-1);
            var ids = await db.Tickets
                .Where(t => t.Status == TicketStatus.Open && t.Messages.Any(m => m.AuthorId == t.CustomerId && m.CreatedAt >= since
                    && !db.TicketDrafts.Any(d => d.TicketId == t.Id && d.ForMessageId >= m.Id)))
                .OrderBy(t => t.Id).Select(t => t.Id).ToListAsync(ct);
            foreach (var id in ids) queue.Enqueue(id);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            // Build-time OpenAPI generation and DB-less runs have no database.
            log.LogWarning(e, "Could not look for Messages waiting for a draft.");
        }
    }

    private async Task Assist(int id, CancellationToken ct)
    {
        var chat = llm.Chat();
        var embedder = llm.Embedder();
        if (chat is null || embedder is null) return;
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var t = await db.Tickets.AsNoTracking().Include(x => x.Customer).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is null) return;
        var thread = await Drafting.Thread(db, id, ct);
        if (thread.LastOrDefault() is not { FromCustomer: true } latest) return; // already answered
        if (latest.CreatedAt < DateTimeOffset.UtcNow.AddHours(-1)) return; // stale (an old Ticket re-triaged at startup)
        if (await db.TicketDrafts.AnyAsync(d => d.TicketId == id && d.ForMessageId == latest.Id, ct)) return;

        var bot = (Eligible: false, Stop: (AssistantStop?)null);
        if (await Assistant.Enabled(db, config, ct)) bot = Assistant.Check(t, thread, config);
        if (bot.Stop is { } early) await Assistant.Stop(db, id, early, ct);

        var result = await Generate(db, chat, embedder, t, thread, bot.Eligible, ct);

        // A newer Message (its own job is queued) or an Agent's answer makes this draft stale.
        if ((await Drafting.Thread(db, id, ct)).LastOrDefault()?.Id != latest.Id) return;

        var sent = false;
        // Skipped and Failed are about budget or the provider, not this Ticket: no permanent stop for those.
        if (bot.Eligible && result.Status is DraftStatus.Ready or DraftStatus.NoMatch)
        {
            var answer = result.ForCustomer;
            if (answer is { WantsHuman: true })
                await Assistant.Stop(db, id, AssistantStop.CustomerAskedForHuman, ct);
            else if (answer is not { Answerable: true, Cited.Count: > 0 } || !Assistant.OutputOk(answer.Draft))
                await Assistant.Stop(db, id, AssistantStop.NotAnswerable, ct);
            else
                sent = await Assistant.TryReply(db, config, id, latest.Id, answer.Draft, ct);
        }
        if (sent) result = result with { Status = DraftStatus.Sent, Body = null, Sources = [] };
        await Drafting.Save(db, id, latest.Id, result, ct);
        await live.Changed(id, t.CustomerId, customerSees: sent);
    }

    // Over any cap the AI stays silent: the Ticket is saved as normal and the Agent sees why there is no draft.
    private async Task<DraftResult> Generate(
        AppDbContext db, IChatClient chat, IEmbeddingGenerator<string, Embedding<float>> embedder, Ticket t,
        List<ThreadMessage> thread, bool forCustomer, CancellationToken ct)
    {
        static DraftResult Skip(string why) => new(DraftStatus.Skipped, null, [], why);
        if (t.AssistRuns >= config.GetValue("Assist:MaxPerTicket", 10)) return Skip("This Ticket reached its automatic draft limit.");
        var cap = t.Customer.IsDemo ? config.GetValue("Limits:DemoAssistsPerDay", 40) : config.GetValue("Limits:AssistsPerDay", 20);
        if (!await AiUsage.TryTake(db, t.Customer.IsDemo ? "demo" : t.CustomerId, "assist", cap, ct))
            return Skip("This Customer reached today's automatic draft limit.");
        await db.Tickets.Where(x => x.Id == t.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.AssistRuns, x => x.AssistRuns + 1), ct);
        try
        {
            // Background work stops at the ceiling, leaving the rest of the day's calls for Triage and staff.
            return await Drafting.Run(db, chat, embedder, budget, config, t.Subject, thread, config.GetValue("Llm:AssistCeiling", 150), ct, forCustomer, log);
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            // No retry: the budget matters more, and the Agent can regenerate.
            log.LogWarning(e, "Auto-draft for Ticket {Id} failed.", t.Id);
            return new DraftResult(DraftStatus.Failed, null, [], "The AI couldn't write a draft.");
        }
    }
}
