namespace TalentMatch.Application.Abstractions;

public interface IAccessTokenIssuer
{
    (string Token, DateTime ExpiresAt) Issue(User user);
}
