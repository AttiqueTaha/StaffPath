using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TalentMatch.Infrastructure.Accounts;
using TalentMatch.Infrastructure.Ai;
using TalentMatch.Infrastructure.Files;
using TalentMatch.Infrastructure.Persistence;

namespace TalentMatch.Infrastructure;

public static class DependencyInjection
{
    // Relative paths in the configuration start at basePath.
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration config, string basePath)
    {
        // Read when first used, not here, so tests can still change the configuration.
        string DatabasePath() => Path.GetFullPath(config["Storage:SqlitePath"] ?? "talentmatch.db", basePath);
        services.AddSingleton(_ => new AppDatabase(DatabasePath()));
        services.AddSingleton<ICandidateRepository, CandidateRepository>();
        services.AddSingleton<IJobRepository, JobRepository>();
        services.AddSingleton<IJobBudgetRepository, JobBudgetRepository>();
        services.AddSingleton<IListRepository, ListRepository>();
        services.AddSingleton<IHiringRepository, HiringRepository>();
        services.AddSingleton<IUserRepository, UserRepository>();
        services.AddSingleton<IConversationStore, ConversationStore>();

        services.AddSingleton(_ => JwtSettings.Load(config, Path.Combine(Path.GetDirectoryName(DatabasePath())!, "jwt.key")));
        services.AddSingleton<IAccessTokenIssuer, JwtIssuer>();
        services.AddSingleton<IPasswordHasher, PasswordHasher>();

        services.AddSingleton<IPdfReader, PdfReader>();
        services.AddSingleton<ISampleLibrary>(_ => new SampleLibrary(Path.GetFullPath(config["Samples:Path"] ?? "samples", basePath)));

        // Both clients retry rate-limit and overload responses. The timeout covers the whole call
        // including retries, so a provider that stays down fails in bounded time.
        services.AddTransient<RetryTransientHandler>();
        services.AddHttpClient<IChatService, OpenAiCompatibleChatService>(Configure).AddHttpMessageHandler<RetryTransientHandler>();
        services.AddHttpClient<IEmbeddingService, OpenAiCompatibleEmbeddingService>(Configure).AddHttpMessageHandler<RetryTransientHandler>();
        return services;

        void Configure(HttpClient client)
        {
            client.BaseAddress = new Uri(config["Chat:BaseUrl"] ?? throw new InvalidOperationException("Chat:BaseUrl is not configured."));
            client.Timeout = TimeSpan.FromMinutes(2);
        }
    }
}
