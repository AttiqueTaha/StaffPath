namespace TalentMatch.Application.Hiring;

// Deliberately small: no score, reasons, notes or feedback.
public record Referral(string CandidateName, string FileName, DateTime AddedAt, List<ReferralStage> Stages);
