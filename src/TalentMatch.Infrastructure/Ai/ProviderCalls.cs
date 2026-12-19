using System.Net;
using Microsoft.Extensions.Configuration;

namespace TalentMatch.Infrastructure.Ai;

// What the chat and embedding clients share.
public static class ProviderCalls
{
    public static string RequireKey(IConfiguration config) =>
        config["Chat:ApiKey"] is { } key && !string.IsNullOrWhiteSpace(key) ? key : throw new MissingApiKeyException();

    // Providers name the quota that tripped in the error body; Gemini's is e.g.
    // "GenerateRequestsPerDayPerProjectPerModel-FreeTier".
    public static bool IsDailyQuota(string body) => body.Contains("PerDay", StringComparison.OrdinalIgnoreCase);

    // The provider explains a rejected key, an unknown model or a used-up quota in the response
    // body, which EnsureSuccessStatusCode throws away.
    public static async Task ThrowIfFailedAsync(HttpResponseMessage response, string operation, string model, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode) return;

        var body = await response.Content.ReadAsStringAsync(ct);
        throw new ProviderException(
            $"{operation} request to '{model}' failed with {(int)response.StatusCode} {response.ReasonPhrase}: {body}",
            response.StatusCode,
            response.StatusCode == HttpStatusCode.TooManyRequests && IsDailyQuota(body));
    }
}
