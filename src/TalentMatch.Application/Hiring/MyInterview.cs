namespace TalentMatch.Application.Hiring;

public record MyInterview(Interview Interview, Candidate Candidate, string ResumeText, List<Requirement> Requirements, List<Verdict> Verdicts);
