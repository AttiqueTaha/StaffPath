using TalentMatch.Domain;

namespace TalentMatch.Api;

public record UpdateUserRequest(string Name, Role Role, bool IsActive);
