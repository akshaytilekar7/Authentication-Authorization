using System.Net.Http.Headers;

namespace Demo.Worker;

/// <summary>
/// Adds the service access token to every outgoing request, so callers never deal with tokens.
/// </summary>
public sealed class BearerTokenHandler(ServiceTokenProvider tokenProvider) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = await tokenProvider.GetTokenAsync(cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return await base.SendAsync(request, cancellationToken);
    }
}
