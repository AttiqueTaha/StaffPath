// Mirrors api/Models/Dtos.cs.

export type Priority = "must" | "nice";
export type MatchStatus = "met" | "partial" | "missing";

export interface CandidateProfile {
  name: string;
  headline: string;
  location: string;
  yearsExperience: number;
  skills: string[];
  summary: string;
}

export interface Candidate {
  id: string;
  fileName: string;
  uploadedAt: string;
  profile: CandidateProfile;
  isScan: boolean;
  duplicateOf: string | null;
}

export type DuplicateChoice = "new" | "old" | "both";

export interface CandidateDetail extends Omit<Candidate, "duplicateOf"> {
  resumeText: string;
}

export interface Requirement {
  id: string;
  text: string;
  priority: Priority;
}

export interface Job {
  id: string;
  title: string;
  description: string;
  createdAt: string;
  requirements: Requirement[];
}

export interface Verdict {
  requirementId: string;
  status: MatchStatus;
  evidence: string[];
  note: string;
  evidenceVerified: boolean;
}

export interface RankedCandidate {
  rank: number;
  candidate: Candidate;
  score: number;
  mustHavesMet: number;
  mustHavesTotal: number;
  verdicts: Verdict[];
  shortlisted: boolean;
}

export interface Ranking {
  jobId: string;
  totalCandidates: number;
  checkedCandidates: number;
  results: RankedCandidate[];
  couldNotCheck: string[];
}

export interface SampleSet {
  jobTitle: string;
  jobDescription: string;
  resumes: string[];
}

export interface ToolCallTrace {
  toolName: string;
  arguments: string;
  result: string;
}

export interface ChatResponse {
  answer: string;
  candidates: { id: string; name: string }[];
  toolCalls: ToolCallTrace[];
  conversationId: string;
}
