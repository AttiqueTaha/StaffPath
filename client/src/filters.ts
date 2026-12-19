import type { Candidate } from "./types";

export interface Filters {
  text: string;
  category: string; // "" for all, "none" for people without one
  status: "all" | "active" | "inactive";
}

export const NO_FILTERS: Filters = { text: "", category: "", status: "all" };

export function matches(c: Candidate, f: Filters): boolean {
  if (f.status !== "all" && c.isActive !== (f.status === "active")) return false;
  if (f.category && (c.categoryId ?? "none") !== f.category) return false;
  const text = [c.profile.name, c.profile.headline, c.profile.location, c.email ?? "", ...c.profile.skills].join(" ").toLowerCase();
  return f.text.toLowerCase().split(/\s+/).every((word) => text.includes(word));
}
