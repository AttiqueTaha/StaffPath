namespace TalentMatch.Application;

// The first thing anyone who clones the project meets, so the message says exactly what to do.
public class MissingApiKeyException() : Exception(
    "No AI provider key is set. In the project folder, run: " +
    "dotnet user-secrets set \"Chat:ApiKey\" \"<your-key>\" --project src/TalentMatch.Api. Then restart the API.");
