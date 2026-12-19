using System.Net;

namespace TalentMatch.Application;

// Something the user can fix. The message is written for them and shown as it is.
public class RejectedException(string message) : Exception(message);

// The user is signed in but may not do this.
public class ForbiddenException(string message) : Exception(message);

// Sign-in failed or the session has ended.
public class NotSignedInException(string message) : Exception(message);

// The model answered, but not with anything usable.
public class ModelOutputException(string message, Exception? inner = null) : Exception(message, inner);

// The first thing anyone who clones the project meets, so the message says exactly what to do.
public class MissingApiKeyException() : Exception(
    "No AI provider key is set. In the project folder, run: " +
    "dotnet user-secrets set \"Chat:ApiKey\" \"<your-key>\" --project src/TalentMatch.Api. Then restart the API.");

// A failed call to the AI provider. The two kinds of 429 want opposite treatment: a per-minute
// limit clears in seconds and is worth retrying, while a daily one stays used up until tomorrow.
public class ProviderException(string message, HttpStatusCode status, bool dailyQuotaExhausted)
    : HttpRequestException(message, inner: null, status)
{
    public bool DailyQuotaExhausted { get; } = dailyQuotaExhausted;
}
