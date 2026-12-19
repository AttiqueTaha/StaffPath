// Mirrors the records in Domain and Application.

export type Role = "employee" | "hr" | "hrManager" | "admin";
export type Priority = "must" | "nice";
export type MatchStatus = "met" | "partial" | "missing";
export type Stage = "new" | "shortlisted" | "interview" | "offer" | "hired" | "rejected";
export type Seniority = "intern" | "junior" | "mid" | "senior" | "lead";
export type JobStatus = "draft" | "open" | "onHold" | "closed";
export type WorkMode = "onSite" | "remote" | "hybrid";
export type PayPeriod = "hour" | "month" | "year";
export type CandidateGroup = "applicants" | "referrals" | "library";
export type ApplicationSource = "applied" | "referred" | "library";
export type ListKind = "categories" | "departments" | "jobTypes";
export type DuplicateChoice = "new" | "old" | "both";

export interface User {
  id: string;
  name: string;
  email: string;
  roles: Role[];
  isActive: boolean;
  mustChangePassword: boolean;
}

export interface Session {
  accessToken: string;
  user: User;
}

export interface ListItem {
  id: string;
  name: string;
}

// The lists a company manages itself.
export type Lists = Record<ListKind, ListItem[]>;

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
  seniority: Seniority | null;
}

export interface Requirement {
  id: string;
  text: string;
  priority: Priority;
}

// What people fill in on the job form, apart from the budget.
export interface JobFields {
  title: string;
  description: string;
  categoryId: string | null;
  seniority: Seniority | null;
  departmentId: string | null;
  location: string | null;
  workMode: WorkMode;
  jobTypeId: string | null;
  hours: string | null;
  openings: number;
  closingDate: string | null;
  hiringManagerId: string | null;
}

export interface Job extends JobFields {
  id: string;
  createdAt: string;
  requirements: Requirement[];
  status: JobStatus;
  rankedGroups: CandidateGroup[];
  // The categories of the library that are ranked: the chosen ones, or else the job's own.
  rankedCategoryIds: string[];
}

// Never part of a Job, and only the hiring team may ask for it.
export interface JobBudget {
  amount: number;
  currency: string;
  period: PayPeriod;
}

export interface JobDetails extends JobFields {
  budget: JobBudget | null;
}

export interface JobListItem {
  job: Job;
  acceptsPeople: boolean;
  hiringManager: string | null;
  stages: Partial<Record<Stage, number>>;
}

export interface JobEvent {
  at: string;
  text: string;
  userName: string | null;
}

// What every employee may see of a job.
export interface OpenJob {
  id: string;
  title: string;
  department: string | null;
  location: string | null;
  workMode: WorkMode;
  jobType: string | null;
  description: string;
}

export interface JobApplication {
  stage: Stage;
  rejectReason: string | null;
  source: ApplicationSource;
  appliedAt: string;
  referredBy: string | null;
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
  // Null for people in the library who aren't in this job's process.
  application: JobApplication | null;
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
  jobs: { jobId: string; title: string; status: JobStatus; stages: Partial<Record<Stage, number>> }[];
  upcoming: Interview[];
  awaitingFeedback: Interview[];
  // Referred people who aren't on any job.
  waitingReferrals: { candidateId: string; name: string; referredBy: string; addedAt: string }[];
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
