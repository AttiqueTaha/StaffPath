import type { Candidate, JobListItem, JobStatus, Seniority } from "./types";

export interface Filters {
  text: string;
  categories: string[]; // Empty for all. "none" stands for people without one.
  seniority: Seniority | "";
  status: "all" | "active" | "inactive";
}

export const NO_FILTERS: Filters = { text: "", categories: [], seniority: "", status: "all" };

const hasWords = (text: string, words: string) => words.toLowerCase().split(/\s+/).every((word) => text.toLowerCase().includes(word));

export function matches(c: Candidate, f: Filters): boolean {
  if (f.status !== "all" && c.isActive !== (f.status === "active")) return false;
  if (f.categories.length > 0 && !f.categories.includes(c.categoryId ?? "none")) return false;
  if (f.seniority && c.seniority !== f.seniority) return false;
  return hasWords([c.profile.name, c.profile.headline, c.profile.location, c.email ?? "", ...c.profile.skills].join(" "), f.text);
}

export interface JobFilters {
  text: string;
  status: JobStatus | "current" | "all"; // "current" is everything that isn't closed.
  category: string;
  department: string;
}

export const CURRENT_JOBS: JobFilters = { text: "", status: "current", category: "", department: "" };

export function matchesJob({ job, hiringManager }: JobListItem, f: JobFilters): boolean {
  if (f.status === "current" ? job.status === "closed" : f.status !== "all" && job.status !== f.status) return false;
  if (f.category && job.categoryId !== f.category) return false;
  if (f.department && job.departmentId !== f.department) return false;
  return hasWords([job.title, job.location ?? "", hiringManager ?? "", job.description].join(" "), f.text);
}
