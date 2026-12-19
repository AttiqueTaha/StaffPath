namespace TalentMatch.Application;

// Sign-in failed or the session has ended.
public class NotSignedInException(string message) : Exception(message);
