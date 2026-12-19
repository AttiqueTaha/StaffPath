namespace TalentMatch.Application.Abstractions;

// Separate from IJobRepository so that a class has to ask for budgets by name. Nothing that talks to
// the AI or serves employees may depend on it, and a test checks that.
public interface IJobBudgetRepository
{
    Task<JobBudget?> GetAsync(string jobId, CancellationToken ct);

    // Null removes it. Returns whether anything changed.
    Task<bool> SetAsync(string jobId, JobBudget? budget, CancellationToken ct);
}
