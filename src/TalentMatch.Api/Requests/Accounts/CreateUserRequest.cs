using TalentMatch.Domain;

namespace TalentMatch.Api;

public record CreateUserRequest(string Name, string Email, Role Role, string Password);
