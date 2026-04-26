using System.Security.Claims;
using Homeapp.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.Options;

namespace Homeapp.Endpoints;

public static class AuthEndpoints
{
    public sealed record LoginRequest(string User, string Password);
    public sealed record MeResponse(string Name);

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // ----- Form-based endpoints used by the HTML <form> on the login page -----
        // These do a 302 redirect on success/failure (browser-friendly).

        app.MapPost("/auth/login", async (HttpContext ctx, IOptions<AuthOptions> options) =>
        {
            var form = await ctx.Request.ReadFormAsync();
            var name = form["user"].ToString();
            var password = form["password"].ToString();
            var returnUrl = form["returnUrl"].ToString();
            if (string.IsNullOrWhiteSpace(returnUrl) || !Uri.IsWellFormedUriString(returnUrl, UriKind.Relative))
                returnUrl = "/";

            var ok = await TrySignInAsync(ctx, options.Value, name, password);
            return ok
                ? Results.Redirect(returnUrl)
                : Results.Redirect($"/login?error=1&returnUrl={Uri.EscapeDataString(returnUrl)}");
        }).DisableAntiforgery().ExcludeFromDescription();

        app.MapPost("/auth/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login");
        }).DisableAntiforgery().ExcludeFromDescription();

        // ----- JSON API equivalents (visible in Scalar/Swagger) -----

        var api = app.MapGroup("/api/auth").WithTags("Auth");

        api.MapPost("/login", async (LoginRequest body, HttpContext ctx, IOptions<AuthOptions> options) =>
        {
            var ok = await TrySignInAsync(ctx, options.Value, body.User, body.Password);
            return ok
                ? Results.Ok(new MeResponse(body.User))
                : Results.Unauthorized();
        })
        .AllowAnonymous()
        .DisableAntiforgery()
        .WithSummary("Sign in. Sets an auth cookie on success.")
        .Produces<MeResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        api.MapPost("/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .DisableAntiforgery()
        .WithSummary("Sign out and clear the auth cookie.");

        api.MapGet("/me", (HttpContext ctx) =>
        {
            var name = ctx.User.Identity?.Name;
            return string.IsNullOrEmpty(name)
                ? Results.Unauthorized()
                : Results.Ok(new MeResponse(name));
        })
        .RequireAuthorization()
        .WithSummary("Get the currently signed-in user.")
        .Produces<MeResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<bool> TrySignInAsync(HttpContext ctx, AuthOptions options, string name, string password)
    {
        var match = options.Users.FirstOrDefault(u =>
            string.Equals(u.Name, name, StringComparison.OrdinalIgnoreCase));

        // Constant-time compare so timing can't easily distinguish wrong-user from wrong-password.
        var ok = match is not null && FixedTimeEquals(match.Password, password);
        if (!ok) return false;

        var claims = new List<Claim>
        {
            new(ClaimTypes.Name, match!.Name),
            new(ClaimTypes.NameIdentifier, match.Name),
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));

        await ctx.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(365),
                AllowRefresh = true,
            });
        return true;
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var ba = System.Text.Encoding.UTF8.GetBytes(a ?? "");
        var bb = System.Text.Encoding.UTF8.GetBytes(b ?? "");
        if (ba.Length != bb.Length) return false;
        return System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(ba, bb);
    }
}

