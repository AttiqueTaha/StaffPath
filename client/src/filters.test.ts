import assert from "node:assert/strict";
import test from "node:test";
import { ALL_APPLICANTS, ANY_REFERRER, ALL_USERS, CURRENT_JOBS, matches, matchesApplicant, matchesJob, matchesUser, NO_FILTERS } from "./filters.ts";
import type { ApplicationSource, Candidate, Job, JobCandidate, JobListItem, User } from "./types.ts";

const person = (categoryId: string | null, more: Partial<Candidate> = {}) =>
  ({ categoryId, isActive: true, seniority: "mid", email: null, profile: { name: "Sam Lee", headline: "Nurse", location: "Lahore", yearsExperience: 4, skills: ["First aid"] }, ...more }) as Candidate;
const job = (status: Job["status"], more: Partial<Job> = {}) =>
  ({ job: { title: "Head Nurse", description: "", location: null, categoryId: "a", departmentId: null, status, ...more }, hiringManager: null }) as JobListItem;

test("people are found in any of the chosen categories", () => {
  const filters = { ...NO_FILTERS, categories: ["a", "none"] };
  assert.deepEqual([person("a"), person("b"), person(null)].map((c) => matches(c, filters)), [true, false, true]);
  assert.ok(matches(person("b"), NO_FILTERS));
});

test("every filter has to match", () => {
  assert.ok(matches(person("a"), { text: " lahore aid ", categories: ["a"], seniority: "mid", minYears: 4, referrer: "", status: "active" }));
  assert.ok(!matches(person("a"), { ...NO_FILTERS, seniority: "lead" }));
  assert.ok(!matches(person("a"), { ...NO_FILTERS, minYears: 5 }));
  assert.ok(!matches(person("a", { isActive: false }), { ...NO_FILTERS, status: "active" }));
});

test("people are found by who referred them", () => {
  const people = [person("a"), person("a", { referredBy: "Dana" }), person("a", { referredBy: "Emery" })];
  assert.deepEqual(people.map((c) => matches(c, { ...NO_FILTERS, referrer: ANY_REFERRER })), [false, true, true]);
  assert.deepEqual(people.map((c) => matches(c, { ...NO_FILTERS, referrer: "Dana" })), [false, true, false]);
  assert.deepEqual(people.map((c) => matches(c, { ...NO_FILTERS, text: "emery" })), [false, false, true]);
});

test("closed jobs are hidden until asked for", () => {
  assert.deepEqual([job("draft"), job("onHold"), job("closed")].map((j) => matchesJob(j, CURRENT_JOBS)), [true, true, false]);
  assert.ok(matchesJob(job("closed"), { ...CURRENT_JOBS, status: "closed" }));
  assert.ok(!matchesJob(job("open"), { ...CURRENT_JOBS, category: "b" }));
  assert.ok(matchesJob(job("open"), { ...CURRENT_JOBS, text: "nurse head" }));
});

test("applicants are found by source, and by who referred them", () => {
  const on = (source: ApplicationSource | null, referredBy: string | null = null) =>
    ({ candidate: person("a"), application: source && { source, referredBy } }) as JobCandidate;
  const bySource = (source: typeof ALL_APPLICANTS.source) => [on("applied"), on("referred", "Dana"), on(null)].map((r) => matchesApplicant(r, { ...ALL_APPLICANTS, source }));
  assert.deepEqual(bySource(""), [true, true, true]);
  assert.deepEqual(bySource("referred"), [false, true, false]);
  assert.deepEqual(bySource("notApplied"), [false, false, true]);
  assert.ok(matchesApplicant(on("referred", "Dana"), { ...ALL_APPLICANTS, text: "dana" }));
  assert.ok(!matchesApplicant(on("applied"), { ...ALL_APPLICANTS, category: "b" }));
});

test("users are found by any of their roles", () => {
  const user = { name: "Sam Lee", email: "sam@example.com", roles: ["employee", "hr"], isActive: false } as User;
  assert.ok(matchesUser(user, { ...ALL_USERS, role: "hr", text: "sam@" }));
  assert.ok(!matchesUser(user, { ...ALL_USERS, role: "admin" }));
  assert.ok(!matchesUser(user, { ...ALL_USERS, status: "active" }));
});
