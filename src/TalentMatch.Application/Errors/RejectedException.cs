namespace TalentMatch.Application;

// Something the user can fix. The message is written for them and shown as it is.
public class RejectedException(string message) : Exception(message);
