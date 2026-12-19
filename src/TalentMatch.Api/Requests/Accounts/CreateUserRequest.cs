using TalentMatch.Domain;

namespace TalentMatch.Api;

public record CreateUserRequest(string Name, string Email, List<Role> Roles, string Password);
