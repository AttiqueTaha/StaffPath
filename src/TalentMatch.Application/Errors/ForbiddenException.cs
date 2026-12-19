namespace TalentMatch.Application;

// The user is signed in but may not do this.
public class ForbiddenException(string message) : Exception(message);
