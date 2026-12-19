import type { MatchStatus } from "./types";

export const STATUS_LABEL: Record<MatchStatus, string> = { met: "Met", partial: "Partly met", missing: "Not shown" };

export const errorText = (e: unknown) => (e instanceof Error ? e.message : "Something went wrong.");

export function years(n: number): string {
  if (n < 1) return "Under 1 year";
  const whole = Math.floor(n);
  return `${whole} year${whole === 1 ? "" : "s"}`;
}

export const count = (n: number, noun: string) => `${n} ${noun}${n === 1 ? "" : "s"}`;

// For reading answers aloud, where symbols would be spoken.
export const plainText = (markdown: string) => markdown.replace(/[*#]/g, "");
