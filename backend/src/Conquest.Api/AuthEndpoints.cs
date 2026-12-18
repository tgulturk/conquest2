using System.Security.Claims;
using Conquest.Application;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Conquest.Api;

public sealed record RegisterRequest(string UserName, string Email, string Password);
public sealed record ConfirmEmailRequest(Guid UserId, string Token);
public sealed record EmailRequest(string Email);
public sealed record LoginRequest(string UserNameOrEmail, string Password);
public sealed record ResetPasswordRequest(Guid UserId, string Token, string Password);
public sealed record ErrorResponse(IReadOnlyList<string> Errors);
public sealed record CsrfResponse(string Token);
public sealed record MeResponse(string UserName);
public sealed record ConfirmEmailChangeRequest(Guid UserId, string Email, string Token);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
public sealed record ChangeEmailRequest(string Password, string Email);
public sealed record DeleteAccountRequest(string Password);

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuth(this IEndpointRouteBuilder app)
    {
        var auth = app.MapGroup("/api/auth");

        auth.MapGet("/csrf", (IAntiforgery antiforgery, HttpContext context) =>
            TypedResults.Ok(new CsrfResponse(antiforgery.GetAndStoreTokens(context).RequestToken!)));

        auth.MapGet("/turnstile", (TurnstileVerifier turnstile) => TypedResults.Ok(new TurnstileResponse(turnstile.SiteKey)));

        auth.MapGet("/me", (ClaimsPrincipal user) => TypedResults.Ok(new MeResponse(user.Identity!.Name!)))
            .RequireAuthorization();

        auth.MapPost("/logout", async (IAccountService accounts) =>
        {
            await accounts.SignOutAsync();
            return TypedResults.NoContent();
        });

        var limited = auth.MapGroup("").RequireRateLimiting(RateLimiting.AuthPolicy);

        limited.MapPost("/register", async (RegisterRequest request, IAccountService accounts, CancellationToken ct) =>
            ToResult(await accounts.RegisterAsync(
                request.UserName ?? "", request.Email ?? "", request.Password ?? "", ct)))
            .AddEndpointFilter<TurnstileFilter>();

        limited.MapPost("/confirm-email", async (ConfirmEmailRequest request, IAccountService accounts) =>
            ToResult(await accounts.ConfirmEmailAsync(request.UserId, request.Token ?? "")));

        limited.MapPost("/resend-confirmation", async (
            EmailRequest request, IAccountService accounts, CancellationToken ct) =>
        {
            await accounts.ResendConfirmationAsync(request.Email ?? "", ct);
            return TypedResults.NoContent();
        });

        limited.MapPost("/login", async Task<Results<NoContent, JsonHttpResult<ErrorResponse>>> (
            LoginRequest request, IAccountService accounts, HttpContext context, CancellationToken ct) =>
        {
            var ip = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var outcome = await accounts.SignInAsync(request.UserNameOrEmail ?? "", request.Password ?? "", ip, ct);

            return outcome == SignInOutcome.Success
                ? TypedResults.NoContent()
                : TypedResults.Json(new ErrorResponse([outcome.ToString()]), statusCode: StatusCodes.Status401Unauthorized);
        }).AddEndpointFilter<TurnstileFilter>().Produces<ErrorResponse>(StatusCodes.Status401Unauthorized);

        limited.MapPost("/forgot-password", async (
            EmailRequest request, IAccountService accounts, CancellationToken ct) =>
        {
            await accounts.RequestPasswordResetAsync(request.Email ?? "", ct);
            return TypedResults.NoContent();
        });

        limited.MapPost("/reset-password", async (ResetPasswordRequest request, IAccountService accounts) =>
            ToResult(await accounts.ResetPasswordAsync(request.UserId, request.Token ?? "", request.Password ?? "")));

        limited.MapPost("/confirm-email-change", async (ConfirmEmailChangeRequest request, IAccountService accounts) =>
            ToResult(await accounts.ConfirmEmailChangeAsync(
                request.UserId, request.Email ?? "", request.Token ?? "")));

        app.MapGet("/api/account", async Task<Results<Ok<AccountDetails>, NotFound>> (
            ClaimsPrincipal user, IAccountService accounts, CancellationToken ct) =>
            await accounts.DetailsAsync(VillageEndpoints.UserId(user), ct) is { } details
                ? TypedResults.Ok(details)
                : TypedResults.NotFound()).RequireAuthorization();

        var account = app.MapGroup("/api/account").RequireAuthorization().RequireRateLimiting(RateLimiting.AuthPolicy);

        account.MapPost("/password", async (
            ChangePasswordRequest request, ClaimsPrincipal user, IAccountService accounts) =>
            ToResult(await accounts.ChangePasswordAsync(
                VillageEndpoints.UserId(user), request.CurrentPassword ?? "", request.NewPassword ?? "")));

        account.MapPost("/email", async (
            ChangeEmailRequest request, ClaimsPrincipal user, IAccountService accounts, CancellationToken ct) =>
            ToResult(await accounts.RequestEmailChangeAsync(
                VillageEndpoints.UserId(user), request.Password ?? "", request.Email ?? "", ct)));

        account.MapPost("/delete", async (
            DeleteAccountRequest request, ClaimsPrincipal user, IAccountService accounts, CancellationToken ct) =>
            ToResult(await accounts.DeleteAsync(VillageEndpoints.UserId(user), request.Password ?? "", ct)));

        return app;
    }

    private static Results<NoContent, BadRequest<ErrorResponse>> ToResult(AccountResult result) =>
        result.Succeeded ? TypedResults.NoContent() : TypedResults.BadRequest(new ErrorResponse(result.Errors));
}
