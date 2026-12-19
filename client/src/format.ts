import type { Candidate, MatchStatus, Role, Stage } from "./types";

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

// These hide what a role can't use. The API enforces the same rules (Domain/User.cs).
export const canRecruit = (role: Role) => role !== "employee";
export const canManageHiring = (role: Role) => role === "hrManager" || role === "admin";
export const canMove = (role: Role, from: Stage, to: Stage) =>
  canManageHiring(role) || ![from, to].some((s) => s === "offer" || s === "hired");

export const errorText = (e: unknown) => (e instanceof Error ? e.message : "Something went wrong.");

export function years(n: number): string {
  if (n < 1) return "Under 1 year";
  const whole = Math.floor(n);
  return `${whole} year${whole === 1 ? "" : "s"}`;
}

export const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? "" : "s"}`;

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
