import type { Candidate, MatchStatus } from "./types";

export const STATUS_LABEL: Record<MatchStatus, string> = { met: "Met", partial: "Partly met", missing: "Not shown" };

export const errorText = (e: unknown) => (e instanceof Error ? e.message : "Something went wrong.");

export function years(n: number): string {
  if (n < 1) return "Under 1 year";
  const whole = Math.floor(n);
  return `${whole} year${whole === 1 ? "" : "s"}`;
}

export const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? "" : "s"}`;

export const addedOn = (c: Candidate) =>
  `added ${new Date(c.uploadedAt).toLocaleDateString(undefined, { day: "numeric", month: "short", year: "numeric" })}`;

// Tells apart people who share a name. Empty for everyone else.
export function fileNote(c: Candidate, all: Candidate[]): string {
  const key = (x: Candidate) => x.profile.name.trim().replace(/\s+/g, " ").toUpperCase();
  return all.some((x) => x.id !== c.id && key(x) === key(c)) ? `${c.fileName}, ${addedOn(c)}` : "";
}

// For reading answers aloud, where symbols would be spoken.
export const plainText = (markdown: string) => markdown.replace(/[*#]/g, "");
