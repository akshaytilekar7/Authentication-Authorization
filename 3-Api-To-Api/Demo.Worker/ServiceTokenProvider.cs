using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace Demo.Worker;

/// <summary>
/// Gets a client-credentials access token from Keycloak and caches it until shortly before expiry.
/// </summary>
public sealed class ServiceTokenProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<ServiceAuthOptions> options,
    ILogger<ServiceTokenProvider> logger)
{
    public const string HttpClientName = "keycloak-token";

    // Refresh this long before the real expiry so a token never expires mid-request.
    private static readonly TimeSpan ExpirySkew = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _lock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt = DateTimeOffset.MinValue;

    public async Task<string> GetTokenAsync(CancellationToken ct)
    {
        if (IsValid())
        {
            return _accessToken!;
        }

        // Only one caller fetches; others wait and reuse the result.
        await _lock.WaitAsync(ct);
        try
        {
            if (IsValid())
            {
                return _accessToken!;
            }

            var cfg = options.Value;
            var http = httpClientFactory.CreateClient(HttpClientName);

            using var response = await http.PostAsync(cfg.TokenEndpoint, new FormUrlEncodedContent(
            [
                new("grant_type", "client_credentials"),
                new("client_id", cfg.ClientId),
                new("client_secret", cfg.ClientSecret)
            ]), ct);

            response.EnsureSuccessStatusCode();

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(ct)
                        ?? throw new InvalidOperationException("Empty token response.");

            _accessToken = token.AccessToken;
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresIn) - ExpirySkew;

            logger.LogInformation("Fetched new service token, expires in {Seconds}s", token.ExpiresIn);
            return _accessToken;
        }
        finally
        {
            _lock.Release();
        }
    }

    private bool IsValid() => _accessToken is not null && DateTimeOffset.UtcNow < _expiresAt;

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
