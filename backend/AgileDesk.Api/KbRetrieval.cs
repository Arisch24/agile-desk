using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace AgileDesk.Api;

public record KbHit(int ArticleId, string Title, string Text, double Distance);

public static class KbRetrieval
{
    // Nearest chunks of Ready Articles: TopK, then dropping anything farther than the best hit plus
    // Kb:RelativeMargin (an off-topic Article that merely ranks 2nd), and farther than Kb:MaxDistance if set.
    public static async Task<List<KbHit>> FindAsync(AppDbContext db, Vector query, IConfiguration config, CancellationToken ct, KbAudience? only = null)
    {
        // `only` narrows to one audience; null means every Article (what Agent drafts use).
        var chunks = db.KbChunks.Where(c => c.Article.Status == KbStatus.Ready && (only == null || c.Article.Audience == only));
        if (config.GetValue<double?>("Kb:MaxDistance") is { } max)
            chunks = chunks.Where(c => c.Embedding.CosineDistance(query) <= max);
        var hits = await chunks.OrderBy(c => c.Embedding.CosineDistance(query))
            .Take(config.GetValue("Kb:TopK", 4))
            .Select(c => new KbHit(c.ArticleId, c.Article.Title, c.Text, c.Embedding.CosineDistance(query)))
            .ToListAsync(ct);
        if (hits.Count == 0) return hits;
        var limit = hits[0].Distance + config.GetValue("Kb:RelativeMargin", 0.08);
        return hits.Where(h => h.Distance <= limit).ToList();
    }
}
