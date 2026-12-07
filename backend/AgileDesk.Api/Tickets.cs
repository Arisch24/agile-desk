using System.Text.Json.Serialization;

namespace AgileDesk.Api;

// Serialized as strings so the OpenAPI spec and generated TS types carry readable values.
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TicketStatus { Open, Pending, Resolved }

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum MessageKind { Reply, InternalNote }

public class Ticket
{
    public int Id { get; set; }
    public string CustomerId { get; set; } = "";
    public AppUser Customer { get; set; } = null!;
    public string Subject { get; set; } = "";
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    // Optional: any Agent may take, hand over or clear it. Only staff accounts are ever assigned.
    public string? AssigneeId { get; set; }
    public AppUser? Assignee { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<Message> Messages { get; set; } = [];

    // Triage (#8, #9): each field is set independently and remembers who set it.
    public TicketCategory? Category { get; set; }
    public TicketPriority? Priority { get; set; }
    public TicketSentiment? Sentiment { get; set; }
    public TriageSource? CategorySource { get; set; }
    public TriageSource? PrioritySource { get; set; }
    public TriageSource? SentimentSource { get; set; }
    public string? TriageRationale { get; set; } // The AI's, kept even after an Agent overrides a field.
    public int TriageAttempts { get; set; }
    public int AssistRuns { get; set; } // automatic drafts spent on this Ticket
    public AssistantStop? AssistantStoppedReason { get; set; }

    // Only a real change marks the field as set by an Agent. The AI's rationale is kept as written.
    public void OverrideTriage(TicketCategory? category, TicketPriority? priority, TicketSentiment? sentiment)
    {
        if (category is not null && (Category != category || CategorySource is null))
        { Category = category; CategorySource = TriageSource.Agent; }
        if (priority is not null && (Priority != priority || PrioritySource is null))
        { Priority = priority; PrioritySource = TriageSource.Agent; }
        if (sentiment is not null && (Sentiment != sentiment || SentimentSource is null))
        { Sentiment = sentiment; SentimentSource = TriageSource.Agent; }
    }

    // Fills only fields nobody has set yet, so a late AI result never overwrites an Agent.
    public void ApplyAi(TriageResult result)
    {
        if (CategorySource is null) { Category = result.Category; CategorySource = TriageSource.AI; }
        if (PrioritySource is null) { Priority = result.Priority; PrioritySource = TriageSource.AI; }
        if (SentimentSource is null) { Sentiment = result.Sentiment; SentimentSource = TriageSource.AI; }
        TriageRationale ??= result.Rationale;
    }

    // The only place Status changes after creation, so the rules in CONTEXT.md live here.
    public void Post(Message message, bool resolve = false)
    {
        Messages.Add(message);
        // Internal Notes don't touch UpdatedAt: Customers sort by it and must not see staff activity.
        if (message.Kind == MessageKind.InternalNote) return;
        UpdatedAt = message.CreatedAt;
        Status = message.AuthorId == CustomerId ? TicketStatus.Open
            : resolve ? TicketStatus.Resolved
            : TicketStatus.Pending;
    }

    // "Talk to a person": back to the Queue and the Assistant stays out.
    public void AskForHuman(DateTimeOffset now)
    {
        AssistantStoppedReason ??= AssistantStop.CustomerAskedForHuman;
        Status = TicketStatus.Open;
        UpdatedAt = now;
    }

    public void Resolve(DateTimeOffset now)
    {
        if (Status == TicketStatus.Resolved) return;
        Status = TicketStatus.Resolved;
        UpdatedAt = now;
    }
}

// Immutable: there is no update or delete path for Messages.
public class Message
{
    public int Id { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public string AuthorId { get; set; } = "";
    public AppUser Author { get; set; } = null!;
    public string Body { get; set; } = "";
    public MessageKind Kind { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

// Calls made to the LLM per UTC day, persisted so a sleeping host can't reset the global cap.
public class LlmUsage
{
    public DateOnly Day { get; set; }
    public int Calls { get; set; }
}
