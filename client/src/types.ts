// Mirrors Domain/Entities.cs, Domain/User.cs and the contracts in Application.

export type Role = "employee" | "hr" | "hrManager" | "admin";
export type Priority = "must" | "nice";
export type MatchStatus = "met" | "partial" | "missing";
export type Stage = "new" | "shortlisted" | "interview" | "offer" | "hired" | "rejected";
export type DuplicateChoice = "new" | "old" | "both";

export interface User {
  id: string;
  name: string;
  email: string;
  role: Role;
  isActive: boolean;
  mustChangePassword: boolean;
}

export interface Session {
  accessToken: string;
  user: User;
}

export interface Category {
  id: string;
  name: string;
}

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
  email: string | null;
  categoryId: string | null;
  isActive: boolean;
  referredBy: string | null;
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
  categoryId: string | null;
}

export interface Verdict {
  requirementId: string;
  status: MatchStatus;
  evidence: string[];
  note: string;
  evidenceVerified: boolean;
}

export interface JobCandidate {
  rank: number | null;
  candidate: Candidate;
  stage: Stage;
  rejectReason: string | null;
  score: number | null;
  mustHavesMet: number;
  mustHavesTotal: number;
  verdicts: Verdict[];
}

export interface Ranking {
  jobId: string;
  totalCandidates: number;
  checkedCandidates: number;
  results: JobCandidate[];
  couldNotCheck: string[];
}

export interface Interview {
  id: string;
  jobId: string;
  jobTitle: string;
  candidateId: string;
  candidateName: string;
  startsAt: string;
  interviewerId: string | null;
  interviewerName: string | null;
  feedback: string;
  rating: number | null;
}

export interface InterviewDetails {
  candidateId: string;
  startsAt: string;
  interviewerId: string | null;
  feedback: string;
  rating: number | null;
}

export interface TimelineEntry {
  id: string;
  at: string;
  isNote: boolean;
  text: string;
  jobTitle: string | null;
  authorId: string | null;
  authorName: string | null;
}

export interface HiringRecord {
  interviews: Interview[];
  timeline: TimelineEntry[];
}

export interface Dashboard {
  jobs: { jobId: string; title: string; stages: Partial<Record<Stage, number>> }[];
  upcoming: Interview[];
  awaitingFeedback: Interview[];
}

export interface MyInterview {
  interview: Interview;
  candidate: Candidate;
  resumeText: string;
  requirements: Requirement[];
  verdicts: Verdict[];
}

export interface Referral {
  candidateName: string;
  fileName: string;
  addedAt: string;
  stages: { jobTitle: string; stage: Stage }[];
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
