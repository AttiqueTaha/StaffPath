namespace TalentMatch.Domain;

public record CandidateProfile(
    string Name, string Headline, string Location, double YearsExperience, List<string> Skills, string Summary);
