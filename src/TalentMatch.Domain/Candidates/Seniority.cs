namespace TalentMatch.Domain;

// Kept apart from the category, which is the kind of work. A suggestion from the AI that people can
// change. Used for filtering only, never for scores.
public enum Seniority { Intern, Junior, Mid, Senior, Lead }
