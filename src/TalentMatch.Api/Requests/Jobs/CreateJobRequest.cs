using TalentMatch.Application.Jobs;

namespace TalentMatch.Api;

public record CreateJobRequest(JobDetails Details, bool AsDraft = false);
