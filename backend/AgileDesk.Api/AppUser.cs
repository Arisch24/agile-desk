using Microsoft.AspNetCore.Identity;

namespace AgileDesk.Api;

public class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = "";

    // Seeded public demo account (reset nightly, protected from the demo Admin in #11). Sees every Ticket like any staff.
    public bool IsDemo { get; set; }

    // The seeded AI Assistant: author of bot Replies, never signs in.
    public bool IsAssistant { get; set; }

    // Set = deactivated: can't sign in, never deleted so Ticket history keeps its authors.
    public DateTimeOffset? DeactivatedAt { get; set; }
}

public static class Roles
{
    public const string Customer = "Customer";
    public const string Agent = "Agent";
    public const string Admin = "Admin";

    public static readonly string[] All = [Customer, Agent, Admin];
}

public static class Policies
{
    public const string Customer = "Customer";
    // An Admin is an Agent, so this policy admits both.
    public const string Agent = "Agent";
    public const string Admin = "Admin";
}
