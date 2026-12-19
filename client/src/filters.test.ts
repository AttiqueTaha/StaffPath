import assert from "node:assert/strict";
import test from "node:test";
import { CURRENT_JOBS, matches, matchesJob, NO_FILTERS } from "./filters.ts";
import type { Candidate, Job, JobListItem } from "./types.ts";

const person = (categoryId: string | null, more: Partial<Candidate> = {}) =>
  ({ categoryId, isActive: true, seniority: "mid", email: null, profile: { name: "Sam Lee", headline: "Nurse", location: "Lahore", skills: ["First aid"] }, ...more }) as Candidate;
const job = (status: Job["status"], more: Partial<Job> = {}) =>
  ({ job: { title: "Head Nurse", description: "", location: null, categoryId: "a", departmentId: null, status, ...more }, hiringManager: null }) as JobListItem;

test("people are found in any of the chosen categories", () => {
  const filters = { ...NO_FILTERS, categories: ["a", "none"] };
  assert.deepEqual([person("a"), person("b"), person(null)].map((c) => matches(c, filters)), [true, false, true]);
  assert.ok(matches(person("b"), NO_FILTERS));
});

test("every filter has to match", () => {
  assert.ok(matches(person("a"), { text: "lahore aid", categories: ["a"], seniority: "mid", status: "active" }));
  assert.ok(!matches(person("a"), { ...NO_FILTERS, seniority: "lead" }));
  assert.ok(!matches(person("a", { isActive: false }), { ...NO_FILTERS, status: "active" }));
});

test("closed jobs are hidden until asked for", () => {
  assert.deepEqual([job("draft"), job("onHold"), job("closed")].map((j) => matchesJob(j, CURRENT_JOBS)), [true, true, false]);
  assert.ok(matchesJob(job("closed"), { ...CURRENT_JOBS, status: "closed" }));
  assert.ok(!matchesJob(job("open"), { ...CURRENT_JOBS, category: "b" }));
  assert.ok(matchesJob(job("open"), { ...CURRENT_JOBS, text: "nurse head" }));
});
