namespace TalentMatch.Application.Accounts;

public record Session(string AccessToken, DateTime ExpiresAt, UserView User);
