using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace AgileDesk.Api;

public record StaffRow(string Id, string DisplayName, string Email, string Role, bool Active, bool IsDemo);

public record CreateAgentRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required, StringLength(100, MinimumLength = 1)] string DisplayName,
    [Required] string Password);

// A deactivated account can't sign in; the cookie check below ends sessions it already has.
public class ActiveSignInManager(
    UserManager<AppUser> users, IHttpContextAccessor ctx, IUserClaimsPrincipalFactory<AppUser> claims,
    IOptions<IdentityOptions> options, ILogger<SignInManager<AppUser>> log,
    IAuthenticationSchemeProvider schemes, IUserConfirmation<AppUser> confirmation)
    : SignInManager<AppUser>(users, ctx, claims, options, log, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(AppUser user) =>
        user.DeactivatedAt is null && !user.IsAssistant && await base.CanSignInAsync(user);
}

public static class AdminEndpoints
{
    public static void MapAdmin(this RouteGroupBuilder api)
    {
        var staff = api.MapGroup("/admin/staff").RequireAuthorization(Policies.Admin);

        staff.MapGet("/", async (ClaimsPrincipal principal, UserManager<AppUser> users) =>
        {
            // The public demo Admin must not even see the real staff's names and emails.
            var demoOnly = (await users.GetUserAsync(principal))!.IsDemo;
            var rows = new List<StaffRow>();
            foreach (var role in new[] { Roles.Admin, Roles.Agent })
                foreach (var u in await users.GetUsersInRoleAsync(role))
                    if (!demoOnly || u.IsDemo) rows.Add(Row(u, role));
            return rows.OrderBy(r => r.DisplayName).ThenBy(r => r.Id).ToList();
        }).Produces<List<StaffRow>>();

        staff.MapPost("/", async (CreateAgentRequest req, ClaimsPrincipal principal, UserManager<AppUser> users) =>
        {
            var name = req.DisplayName.Trim();
            if (name.Length == 0)
                return Results.ValidationProblem(new Dictionary<string, string[]> { ["displayName"] = ["Display name is required."] });

            var caller = (await users.GetUserAsync(principal))!;
            var email = req.Email.Trim();
            // Accounts made by the public demo Admin are demo accounts, so the nightly reseed can remove them.
            var user = new AppUser { UserName = email, Email = email, DisplayName = name, IsDemo = caller.IsDemo };
            var created = await users.CreateAsync(user, req.Password);
            if (!created.Succeeded) return Results.ValidationProblem(AuthEndpoints.ToErrors(created));
            await users.AddToRoleAsync(user, Roles.Agent);
            return Results.Created($"/api/admin/staff/{user.Id}", Row(user, Roles.Agent));
        }).Produces<StaffRow>(StatusCodes.Status201Created).ProducesValidationProblem();

        staff.MapPost("/{id}/promote", async (
            string id, ClaimsPrincipal principal, UserManager<AppUser> users, IConfiguration config) =>
        {
            var (target, role, denied) = await Target(id, principal, users, config);
            if (denied is not null) return denied;
            if (role == Roles.Agent)
            {
                await users.RemoveFromRoleAsync(target!, Roles.Agent);
                await users.AddToRoleAsync(target!, Roles.Admin);
                role = Roles.Admin;
            }
            return Results.Ok(Row(target!, role!));
        }).Produces<StaffRow>().ProducesProblem(StatusCodes.Status400BadRequest)
          .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound);

        staff.MapPost("/{id}/deactivate", async (
            string id, ClaimsPrincipal principal, UserManager<AppUser> users, IConfiguration config, AppDbContext db) =>
        {
            var (target, role, denied) = await Target(id, principal, users, config);
            if (denied is not null) return denied;
            if (target!.Id == users.GetUserId(principal))
                return Results.Problem("You can't deactivate yourself.", statusCode: StatusCodes.Status400BadRequest);

            if (target.DeactivatedAt is null)
            {
                target.DeactivatedAt = DateTimeOffset.UtcNow;
                await users.UpdateAsync(target);
                await users.UpdateSecurityStampAsync(target); // ends open sessions at the next cookie check
                // Back to the shared pool.
                await db.Tickets.Where(t => t.AssigneeId == target.Id)
                    .ExecuteUpdateAsync(s => s.SetProperty(t => t.AssigneeId, (string?)null));
            }
            return Results.Ok(Row(target, role!));
        }).Produces<StaffRow>().ProducesProblem(StatusCodes.Status400BadRequest)
          .ProducesProblem(StatusCodes.Status403Forbidden).ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static StaffRow Row(AppUser u, string role) =>
        new(u.Id, u.DisplayName, u.Email!, role, u.DeactivatedAt is null, u.IsDemo);

    // The one place that decides who may change whom. Returns the target and its Role, or the refusal.
    private static async Task<(AppUser? Target, string? Role, IResult? Denied)> Target(
        string id, ClaimsPrincipal principal, UserManager<AppUser> users, IConfiguration config)
    {
        var target = await users.FindByIdAsync(id);
        if (target is null) return (null, null, Results.Problem(statusCode: StatusCodes.Status404NotFound));

        var roles = await users.GetRolesAsync(target);
        var role = roles.FirstOrDefault(r => r is Roles.Agent or Roles.Admin);
        if (role is null)
            return (null, null, Results.Problem("Only Agents and Admins can be managed here.", statusCode: StatusCodes.Status400BadRequest));

        var caller = (await users.GetUserAsync(principal))!;
        var seeded = DemoAccount.FromConfig(config).Any(d => d.Email.Equals(target.Email, StringComparison.OrdinalIgnoreCase));
        // Seeded demo accounts are shared by every visitor; a demo Admin may only touch demo accounts.
        if (seeded || (caller.IsDemo && !target.IsDemo))
            return (null, null, Results.Problem("You can't change this account.", statusCode: StatusCodes.Status403Forbidden));

        return (target, role, null);
    }
}
