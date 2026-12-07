using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Pgvector;

namespace AgileDesk.Api;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KbStatus { Pending, Ready, Failed }

// Internal: staff only. Public: may also ground AI answers to Customers.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum KbAudience { Internal, Public }

// A Knowledge Base entry written by an Admin (or seeded by the app: CreatedById null).
public class KbArticle
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public KbStatus Status { get; set; } = KbStatus.Pending;
    public KbAudience Audience { get; set; } = KbAudience.Internal;
    public string? Error { get; set; }
    public int EmbedAttempts { get; set; }
    public bool IsDemo { get; set; }
    public string? CreatedById { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<KbChunk> Chunks { get; set; } = [];
}

public class KbChunk
{
    public int Id { get; set; }
    public int ArticleId { get; set; }
    public KbArticle Article { get; set; } = null!;
    public int Ordinal { get; set; }
    public string Text { get; set; } = "";
    public Vector Embedding { get; set; } = null!;
}

public static class Kb
{
    // Fixed by the vector(768) column: changing it means a migration and re-embedding every Article.
    public const int Dimensions = 768;
    public const int MaxEmbedAttempts = 3;
}

// AI uses per user, UTC day and purpose ("suggest", "assist"). Demo accounts share the user id "demo".
public class AiUsage
{
    public string UserId { get; set; } = "";
    public DateOnly Day { get; set; }
    public string Purpose { get; set; } = "";
    public int Calls { get; set; }

    // Takes one of today's uses in one atomic statement. False at the cap.
    public static async Task<bool> TryTake(AppDbContext db, string userId, string purpose, int cap, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return cap > 0 && await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "AiUsages" ("UserId", "Day", "Purpose", "Calls") VALUES ({userId}, {today}, {purpose}, 1)
            ON CONFLICT ("UserId", "Day", "Purpose") DO UPDATE SET "Calls" = "AiUsages"."Calls" + 1 WHERE "AiUsages"."Calls" < {cap}
            """, ct) > 0;
    }
}
