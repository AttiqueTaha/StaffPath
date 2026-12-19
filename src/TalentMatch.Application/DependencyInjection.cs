using Microsoft.Extensions.DependencyInjection;
using TalentMatch.Application.Accounts;
using TalentMatch.Application.Ai;
using TalentMatch.Application.Assistant;
using TalentMatch.Application.Candidates;
using TalentMatch.Application.Company;
using TalentMatch.Application.Hiring;
using TalentMatch.Application.Jobs;

namespace TalentMatch.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddSingleton<SetupCode>()
        .AddScoped<AuthService>()
        .AddScoped<UserService>()
        .AddScoped<StructuredOutput>()
        .AddScoped<ScannedResumeReader>()
        .AddScoped<CandidateIngestionService>()
        .AddScoped<CategorizationService>()
        .AddScoped<ListService>()
        .AddScoped<ChecklistReader>()
        .AddScoped<JobService>()
        .AddScoped<ApplicantService>()
        .AddScoped<DemoReferralService>()
        .AddScoped<RankingService>()
        .AddScoped<HiringService>()
        .AddScoped<MyWorkService>()
        .AddScoped<AgentTools>()
        .AddScoped<RecruitingAssistant>();
}
