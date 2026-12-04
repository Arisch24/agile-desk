using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace AgileDesk.Api;

// The only payload ever pushed: an id. Clients refetch through the REST API, which enforces who sees what.
public record TicketChanged(int TicketId);

// No client-callable methods; groups are chosen here from the caller's Role.
[Authorize]
public class TicketHub : Hub
{
    public const string Staff = "staff";
    public static string Owner(string customerId) => $"customer:{customerId}";

    public override async Task OnConnectedAsync()
    {
        var user = Context.User!;
        var group = user.IsInRole(Roles.Agent) || user.IsInRole(Roles.Admin)
            ? Staff
            : Owner(Context.UserIdentifier!);
        await Groups.AddToGroupAsync(Context.ConnectionId, group);
        await base.OnConnectedAsync();
    }
}

// Owns who hears about what. Call after a successful save; a failed push never fails the request.
public class TicketNotifier(IHubContext<TicketHub> hub, ILogger<TicketNotifier> log)
{
    // customerSees = false for staff-only changes (Internal Notes, Triage).
    public async Task Changed(int ticketId, string customerId, bool customerSees = true)
    {
        try
        {
            var msg = new TicketChanged(ticketId);
            await hub.Clients.Group(TicketHub.Staff).SendAsync("ticketChanged", msg);
            if (customerSees) await hub.Clients.Group(TicketHub.Owner(customerId)).SendAsync("ticketChanged", msg);
        }
        catch (Exception e) { log.LogWarning(e, "Live update for Ticket {Id} failed.", ticketId); }
    }
}
