import type { ApplicationSource, Candidate, JobCandidate, JobListItem, JobStatus, Role, Seniority, User } from "./types";

export interface Filters {
  text: string;
  categories: string[]; // Empty for all. "none" stands for people without one.
  seniority: Seniority | "";
  minYears: number;
  referrer: string; // Empty for everyone, ANY_REFERRER, or an employee's name.
  status: "all" | "active" | "inactive";
}

export const ANY_REFERRER = "*";

export const NO_FILTERS: Filters = { text: "", categories: [], seniority: "", minYears: 0, referrer: "", status: "all" };

// Whether the text contains every word, in any order.
export const hasWords = (text: string, words: string) => words.toLowerCase().trim().split(/\s+/).every((word) => text.toLowerCase().includes(word));

const about = (c: Candidate) => [c.profile.name, c.profile.headline, c.profile.location, c.email ?? "", c.referredBy ?? "", ...c.profile.skills].join(" ");

export function matches(c: Candidate, f: Filters): boolean {
  if (f.status !== "all" && c.isActive !== (f.status === "active")) return false;
  if (f.categories.length > 0 && !f.categories.includes(c.categoryId ?? "none")) return false;
  if (f.seniority && c.seniority !== f.seniority) return false;
  if (c.profile.yearsExperience < f.minYears) return false;
  if (f.referrer && (f.referrer === ANY_REFERRER ? !c.referredBy : c.referredBy !== f.referrer)) return false;
  return hasWords(about(c), f.text);
}

export interface JobFilters {
  text: string;
  status: JobStatus | "current" | "all"; // "current" is everything that isn't closed.
  category: string;
  department: string;
  jobType: string;
}

export const CURRENT_JOBS: JobFilters = { text: "", status: "current", category: "", department: "", jobType: "" };

export function matchesJob({ job, hiringManager }: JobListItem, f: JobFilters): boolean {
  if (f.status === "current" ? job.status === "closed" : f.status !== "all" && job.status !== f.status) return false;
  if (f.category && job.categoryId !== f.category) return false;
  if (f.department && job.departmentId !== f.department) return false;
  if (f.jobType && job.jobTypeId !== f.jobType) return false;
  return hasWords([job.title, job.location ?? "", hiringManager ?? "", job.description].join(" "), f.text);
}

// People within one job.
export interface ApplicantFilters {
  text: string;
  source: ApplicationSource | "notApplied" | "";
  category: string;
  seniority: Seniority | "";
}

export const ALL_APPLICANTS: ApplicantFilters = { text: "", source: "", category: "", seniority: "" };

export function matchesApplicant({ candidate, application }: JobCandidate, f: ApplicantFilters): boolean {
  if (f.source && (application?.source ?? "notApplied") !== f.source) return false;
  if (f.category && candidate.categoryId !== f.category) return false;
  if (f.seniority && candidate.seniority !== f.seniority) return false;
  return hasWords(`${about(candidate)} ${application?.referredBy ?? ""}`, f.text);
}

export interface UserFilters {
  text: string;
  role: Role | "";
  status: "all" | "active" | "inactive";
}

export const ALL_USERS: UserFilters = { text: "", role: "", status: "all" };

export function matchesUser(u: User, f: UserFilters): boolean {
  if (f.role && !u.roles.includes(f.role)) return false;
  if (f.status !== "all" && u.isActive !== (f.status === "active")) return false;
  return hasWords(`${u.name} ${u.email}`, f.text);
}
