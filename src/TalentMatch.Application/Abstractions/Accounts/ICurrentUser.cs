namespace TalentMatch.Application.Abstractions;

// Whoever is making the current request.
public interface ICurrentUser
{
    string Id { get; }
    IReadOnlyList<Role> Roles { get; }
}
