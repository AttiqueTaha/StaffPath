namespace TalentMatch.Application.Abstractions;

public record RefreshToken(string UserId, DateTime ExpiresAt, DateTime? UsedAt);
