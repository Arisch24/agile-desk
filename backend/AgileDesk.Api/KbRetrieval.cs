using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace AgileDesk.Api;

public record KbHit(int ArticleId, string Title, string Text, double Distance, int Section);

public static class KbRetrieval
{
    // Nearest chunks of Ready Articles: TopK, then dropping whole Articles whose closest chunk is farther than
    // the best hit plus Kb:RelativeMargin (off-topic, merely ranked 2nd). A kept Article keeps its other
    // sections: the answer is often split across them. Kb:MaxDistance, if set, still applies to every chunk.
    public static async Task<List<KbHit>> FindAsync(AppDbContext db, Vector query, IConfiguration config, CancellationToken ct, KbAudience? only = null)
    {
        // `only` narrows to one audience; null means every Article (what Agent drafts use).
        var chunks = db.KbChunks.Where(c => c.Article.Status == KbStatus.Ready && (only == null || c.Article.Audience == only));
        // Public-only means "may be sent to a Customer": never relay what an anonymous demo visitor uploaded.
        if (only == KbAudience.Public) chunks = chunks.Where(c => !(c.Article.IsDemo && c.Article.CreatedById != null));
        if (config.GetValue<double?>("Kb:MaxDistance") is { } max)
            chunks = chunks.Where(c => c.Embedding.CosineDistance(query) <= max);
        var hits = await chunks.OrderBy(c => c.Embedding.CosineDistance(query))
            .Take(config.GetValue("Kb:TopK", 4))
            .Select(c => new KbHit(c.ArticleId, c.Article.Title, c.Text, c.Embedding.CosineDistance(query), c.Ordinal))
            .ToListAsync(ct);
        if (hits.Count == 0) return hits;
        var limit = hits[0].Distance + config.GetValue("Kb:RelativeMargin", 0.08);
        var relevant = hits.Where(h => h.Distance <= limit).Select(h => h.ArticleId).ToHashSet();
        return hits.Where(h => relevant.Contains(h.ArticleId)).ToList();
    }
}
