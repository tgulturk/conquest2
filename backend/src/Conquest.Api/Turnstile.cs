using System.Text.Json.Serialization;

namespace Conquest.Api;

public sealed record TurnstileResponse(string? SiteKey);

public sealed class TurnstileOptions
{
    /// <summary>Public. Null or empty leaves the check off, as in development and in the tests.</summary>
    public string? SiteKey { get; set; }

    /// <summary>Secret. Set it in the environment (Turnstile__SecretKey), never in a file in the repository.</summary>
    public string? SecretKey { get; set; }

    public bool Enabled => !string.IsNullOrWhiteSpace(SiteKey) && !string.IsNullOrWhiteSpace(SecretKey);
}

/// <summary>Asks Cloudflare whether the token a page got from its Turnstile widget is genuine and unused.</summary>
public sealed class TurnstileVerifier(HttpClient http, IConfiguration configuration, ILogger<TurnstileVerifier> logger)
{
    public const string Header = "X-Turnstile-Token";
    private const string Url = "https://challenges.cloudflare.com/turnstile/v0/siteverify";

    private readonly TurnstileOptions _options = configuration.GetSection("Turnstile").Get<TurnstileOptions>() ?? new();

    public bool Enabled => _options.Enabled;
    public string? SiteKey => Enabled ? _options.SiteKey : null;

    public async Task<bool> VerifyAsync(string? token, string? address, CancellationToken cancellationToken)
    {
        if (!Enabled)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            using var response = await http.PostAsync(Url, new FormUrlEncodedContent(
                new Dictionary<string, string>
                {
                    ["secret"] = _options.SecretKey!,
                    ["response"] = token,
                    ["remoteip"] = address ?? "",
                }), cancellationToken);

            var result = await response.Content.ReadFromJsonAsync<SiteVerify>(cancellationToken);
            return result?.Success == true;
        }
        catch (Exception exception) when (exception is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            // Cloudflare out of reach must not lock every player out; the rate limit still stands.
            logger.LogWarning(exception, "Turnstile verification could not be completed");
            return true;
        }
    }

    private sealed record SiteVerify([property: JsonPropertyName("success")] bool Success);
}

/// <summary>Refuses a request that does not carry a good Turnstile token. Does nothing while Turnstile is off.</summary>
public sealed class TurnstileFilter(TurnstileVerifier verifier) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var token = http.Request.Headers[TurnstileVerifier.Header].ToString();

        if (!await verifier.VerifyAsync(token, http.Connection.RemoteIpAddress?.ToString(), http.RequestAborted))
        {
            return TypedResults.Json(new ErrorResponse(["TurnstileFailed"]), statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(context);
    }
}
