namespace TalentMatch.Application;

// The model answered, but not with anything usable.
public class ModelOutputException(string message, Exception? inner = null) : Exception(message, inner);
