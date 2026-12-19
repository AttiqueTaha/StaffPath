using System.Net;

namespace TalentMatch.Application;

// A failed call to the AI provider. The two kinds of 429 want opposite treatment: a per-minute
// limit clears in seconds and is worth retrying, while a daily one stays used up until tomorrow.
public class ProviderException(string message, HttpStatusCode status, bool dailyQuotaExhausted)
    : HttpRequestException(message, inner: null, status)
{
    public bool DailyQuotaExhausted { get; } = dailyQuotaExhausted;
}
