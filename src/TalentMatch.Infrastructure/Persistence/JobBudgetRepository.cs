namespace TalentMatch.Infrastructure.Persistence;

public class JobBudgetRepository(AppDatabase db) : IJobBudgetRepository
{
    public async Task<JobBudget?> GetAsync(string jobId, CancellationToken ct) =>
        (await db.QueryAsync("SELECT Amount, Currency, Period FROM JobBudgets WHERE JobId = $job",
            r => new JobBudget(r.GetDecimal(0), r.GetString(1), Enum.Parse<PayPeriod>(r.GetString(2))), ct, ("$job", jobId))).FirstOrDefault();

    public async Task<bool> SetAsync(string jobId, JobBudget? budget, CancellationToken ct)
    {
        if (budget is null) return await db.ExecuteAsync("DELETE FROM JobBudgets WHERE JobId = $job", ct, ("$job", jobId)) > 0;
        if (await GetAsync(jobId, ct) == budget) return false;

        return await db.ExecuteAsync("""
            INSERT OR REPLACE INTO JobBudgets (JobId, Amount, Currency, Period)
            SELECT Id, $amount, $currency, $period FROM Jobs WHERE Id = $job
            """, ct,
            ("$job", jobId), ("$amount", budget.Amount), ("$currency", budget.Currency), ("$period", budget.Period.ToString())) > 0;
    }
}
