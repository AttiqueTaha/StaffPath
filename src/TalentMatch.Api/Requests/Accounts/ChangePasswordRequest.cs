namespace TalentMatch.Api;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
