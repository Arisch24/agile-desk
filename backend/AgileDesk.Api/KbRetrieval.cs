using Microsoft.EntityFrameworkCore;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace AgileDesk.Api;

public record KbHit(int ArticleId, string Title, string Text);

public static class KbRetrieval
{
    // Nearest chunks of Ready Articles: TopK, optionally dropping anything farther than Kb:MaxDistance.
    public static Task<List<KbHit>> FindAsync(AppDbContext db, Vector query, IConfiguration config, CancellationToken ct)
    {
        var chunks = db.KbChunks.Where(c => c.Article.Status == KbStatus.Ready);
        if (config.GetValue<double?>("Kb:MaxDistance") is { } max)
            chunks = chunks.Where(c => c.Embedding.CosineDistance(query) <= max);
        return chunks.OrderBy(c => c.Embedding.CosineDistance(query))
            .Take(config.GetValue("Kb:TopK", 4))
            .Select(c => new KbHit(c.ArticleId, c.Article.Title, c.Text))
            .ToListAsync(ct);
    }
}
