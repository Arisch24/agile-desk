using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace AgileDesk.Api;

public record RegisterRequest(
    [Required, EmailAddress, StringLength(256)] string Email,
    [Required] string Password,
    [Required, StringLength(100, MinimumLength = 1)] string DisplayName);

public record LoginRequest([Required] string Email, [Required] string Password);

public record MeResponse(string Id, string Email, string DisplayName, string Role);

public record DemoLoginResponse(string Email, string Password);

public static class AuthEndpoints
{
    public static void MapAuth(this RouteGroupBuilder api)
    {
        var auth = api.MapGroup("/auth").RequireRateLimiting("auth");

        // Customer only: there is no way to register as Agent or Admin.
        auth.MapPost("/register", async (
            RegisterRequest req, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
        {
            var email = req.Email.Trim();
            var name = req.DisplayName.Trim();
            if (name.Length == 0)
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["displayName"] = ["Display name is required."],
                });

            var user = new AppUser { UserName = email, Email = email, DisplayName = name };
            var created = await users.CreateAsync(user, req.Password);
            if (!created.Succeeded) return Results.ValidationProblem(ToErrors(created));

            await users.AddToRoleAsync(user, Roles.Customer);
            await signIn.SignInAsync(user, isPersistent: true);
            return Results.Ok(new MeResponse(user.Id, email, name, Roles.Customer));
        }).Produces<MeResponse>().ProducesValidationProblem();

        // Same 401 for bad credentials and lockout: no account enumeration.
        auth.MapPost("/login", async (LoginRequest req, SignInManager<AppUser> signIn) =>
        {
            var result = await signIn.PasswordSignInAsync(
                req.Email.Trim(), req.Password, isPersistent: true, lockoutOnFailure: true);
            return result.Succeeded
                ? Results.NoContent()
                : Results.Problem("Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);
        }).Produces(StatusCodes.Status204NoContent).ProducesProblem(StatusCodes.Status401Unauthorized);

        auth.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
        {
            await signIn.SignOutAsync();
            return Results.NoContent();
        }).Produces(StatusCodes.Status204NoContent);

        auth.MapGet("/me", async (ClaimsPrincipal principal, UserManager<AppUser> users) =>
        {
            var user = await users.GetUserAsync(principal);
            if (user is null) return Results.Unauthorized();
            var role = (await users.GetRolesAsync(user)).FirstOrDefault() ?? Roles.Customer;
            return Results.Ok(new MeResponse(user.Id, user.Email!, user.DisplayName, role));
        }).RequireAuthorization().Produces<MeResponse>().Produces(StatusCodes.Status401Unauthorized);

        // Public by design: the login page shows the demo Agent's credentials.
        auth.MapGet("/demo-login", (IConfiguration config) =>
        {
            var email = config["Seed:DemoAgentEmail"];
            var password = config["Seed:DemoAgentPassword"];
            return string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password)
                ? Results.NotFound()
                : Results.Ok(new DemoLoginResponse(email, password));
        }).Produces<DemoLoginResponse>().Produces(StatusCodes.Status404NotFound);
    }

    private static Dictionary<string, string[]> ToErrors(IdentityResult result) =>
        result.Errors
            .GroupBy(e => e.Code.Contains("Password") ? "password" : e.Code.Contains("Email") || e.Code.Contains("UserName") ? "email" : "")
            .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray());
}
