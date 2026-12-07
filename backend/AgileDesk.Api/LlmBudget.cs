using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

// The one global daily cap on provider calls (Triage, embeddings, suggestions), persisted in LlmUsages.
public class LlmBudget(IConfiguration config, ILogger<LlmBudget> log)
{
    private DateOnly _warnedDay;

    // Takes one of today's calls. False at the cap: the caller degrades (Triage/embedding wait, suggestions 429).
    // `ceiling` stops background work earlier than the hard cap.
    public async Task<bool> TryTake(AppDbContext db, string purpose, CancellationToken ct, int? ceiling = null)
    {
        var cap = config.GetValue("Llm:DailyCallCap", 200);
        if (ceiling is { } c) cap = Math.Min(cap, c);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        // One atomic statement: insert today's row, or add 1 while still under the cap.
        var taken = cap > 0 && await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "LlmUsages" ("Day", "Calls") VALUES ({today}, 1)
            ON CONFLICT ("Day") DO UPDATE SET "Calls" = "LlmUsages"."Calls" + 1 WHERE "LlmUsages"."Calls" < {cap}
            """, ct) > 0;
        if (!taken && _warnedDay != today)
        {
            _warnedDay = today;
            log.LogWarning("Daily LLM call cap ({Cap}) reached; {Purpose} is paused until tomorrow (UTC).", cap, purpose);
        }
        return taken;
    }
}
