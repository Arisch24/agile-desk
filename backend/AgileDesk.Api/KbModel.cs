using System.Text.Json.Serialization;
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

// Suggestions a user asked for per UTC day, for the per-user cap.
public class SuggestionUsage
{
    public string UserId { get; set; } = "";
    public DateOnly Day { get; set; }
    public int Calls { get; set; }
}
