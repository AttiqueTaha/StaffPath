using System.Text.Json;

namespace TalentMatch.Api.Services;

public class ModelOutputException(string message, Exception? inner = null) : Exception(message, inner);

// Gets typed data from the model instead of prose, by offering a single "submit" tool and
// requiring the model to call it. The tool is never executed: its arguments are the answer,
// already shaped by the JSON schema.
//
// A schema doesn't guarantee a complete answer, so callers pass a check that returns what's wrong
// (or null). An answer that fails it is asked for again and never passed on.
public class StructuredOutput(IChatService chat, ILogger<StructuredOutput> logger)
{
    private const int MaxAttempts = 3;

    public async Task<T> GetAsync<T>(
        string system, string user, ToolDefinition submit, Func<T, string?> findProblem, CancellationToken ct,
        IReadOnlyList<byte[]>? images = null)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var reply = await chat.ChatAsync(
                    [new() { Role = "system", Content = system }, new() { Role = "user", Content = user, Images = images }],
                    [submit], ct, requireToolCall: true);

                var call = reply.ToolCalls?.FirstOrDefault(c => c.Name == submit.Name)
                    ?? throw new ModelOutputException($"The model did not call {submit.Name}.");

                var data = call.Arguments.Deserialize<T>(AppDatabase.Json)
                    ?? throw new ModelOutputException($"{submit.Name} was called with no data.");

                return findProblem(data) is { } problem ? throw new ModelOutputException(problem) : data;
            }
            catch (Exception ex) when (ex is JsonException or ModelOutputException)
            {
                if (attempt == MaxAttempts)
                    throw new ModelOutputException($"{submit.Name} failed {MaxAttempts} times. Last problem: {ex.Message}", ex);
                logger.LogWarning("{Tool} attempt {Attempt} was unusable: {Problem}", submit.Name, attempt, ex.Message);
            }
        }
    }
}
