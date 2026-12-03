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
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public List<Message> Messages { get; set; } = [];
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
