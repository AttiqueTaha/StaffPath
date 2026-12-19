import type { ApplicationSource, Candidate, CandidateGroup, JobApplication, JobBudget, JobStatus, ListItem, MatchStatus, PayPeriod, Role, Seniority, Stage, WorkMode } from "./types";

export const STATUS_LABEL: Record<MatchStatus, string> = { met: "Met", partial: "Partly met", missing: "Not shown" };

export const STAGES: Stage[] = ["new", "shortlisted", "interview", "offer", "hired", "rejected"];
export const STAGE_LABEL: Record<Stage, string> = {
  new: "New",
  shortlisted: "Shortlisted",
  interview: "Interview",
  offer: "Offer",
  hired: "Hired",
  rejected: "Rejected",
};

export const ROLE_LABEL: Record<Role, string> = { employee: "Employee", hr: "HR", hrManager: "HR manager", admin: "Admin" };

export const SENIORITY_LABEL: Record<Seniority, string> = { intern: "Intern", junior: "Junior", mid: "Mid", senior: "Senior", lead: "Lead" };
export const JOB_STATUS_LABEL: Record<JobStatus, string> = { draft: "Draft", open: "Open", onHold: "On hold", closed: "Closed" };
export const WORK_MODE_LABEL: Record<WorkMode, string> = { onSite: "On-site", remote: "Remote", hybrid: "Hybrid" };
export const PAY_PERIOD_LABEL: Record<PayPeriod, string> = { hour: "per hour", month: "per month", year: "per year" };
export const GROUP_LABEL: Record<CandidateGroup, string> = { applicants: "Applicants", referrals: "Referrals", library: "Library" };
export const SOURCE_LABEL: Record<ApplicationSource, string> = { applied: "Applied", referred: "Referred", library: "From the library" };

// How someone came to a job. No application means they are only in the library.
export const sourceText = (a: JobApplication | null) =>
  !a ? "In the library, hasn't applied" : a.source === "referred" && a.referredBy ? `Referred by ${a.referredBy}` : SOURCE_LABEL[a.source];

export const nameOf = (list: ListItem[], id: string | null) => list.find((x) => x.id === id)?.name ?? null;

export const money = (b: JobBudget) =>
  `${new Intl.NumberFormat(undefined, { style: "currency", currency: b.currency, currencyDisplay: "code", trailingZeroDisplay: "stripIfInteger" }).format(b.amount)} ${PAY_PERIOD_LABEL[b.period]}`;

// These hide what a role can't use. The API enforces the same rules (Permissions.cs in Domain).
export const canManageHiring = (roles: Role[]) => roles.includes("hrManager") || roles.includes("admin");
export const canRecruit = (roles: Role[]) => roles.includes("hr") || canManageHiring(roles);
export const canMove = (roles: Role[], from: Stage, to: Stage) =>
  canManageHiring(roles) || ![from, to].some((s) => s === "offer" || s === "hired");

export const errorText = (e: unknown) => (e instanceof Error ? e.message : "Something went wrong.");

export function years(n: number): string {
  if (n < 1) return "Under 1 year";
  const whole = Math.floor(n);
  return `${whole} year${whole === 1 ? "" : "s"}`;
}

export const count = (n: number, noun: string, plural = `${noun}s`) => `${n} ${n === 1 ? noun : plural}`;

export const date = (iso: string) =>
  new Date(iso).toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" });
export const dateTime = (iso: string) =>
  new Date(iso).toLocaleString(undefined, { weekday: "short", day: "numeric", month: "short", year: "numeric", hour: "2-digit", minute: "2-digit" });

export const addedOn = (c: Candidate) => `added ${date(c.uploadedAt)}`;

// Tells apart people who share a name. Empty for everyone else.
export function fileNote(c: Candidate, all: Candidate[]): string {
  const key = (x: Candidate) => x.profile.name.trim().replace(/\s+/g, " ").toUpperCase();
  return all.some((x) => x.id !== c.id && key(x) === key(c)) ? `${c.fileName}, ${addedOn(c)}` : "";
}

// For reading answers aloud, where symbols would be spoken.
export const plainText = (markdown: string) => markdown.replace(/[*#]/g, "");
