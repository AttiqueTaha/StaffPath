import { useCallback, useEffect, useRef, useState } from "react";
import { api } from "../api/client";
import { count, errorText } from "../format";
import type { Candidate, CandidateGroup, DuplicateChoice, Job, JobDetails, JobListItem, JobStatus, Lists, Ranking, Requirement, Stage } from "../types";

const PARALLEL_UPLOADS = 3;
const SORT_AT_ONCE = 4; // The most the API takes in one request.

export const EMPTY_JOB: JobDetails = {
  title: "", description: "", categoryId: null, seniority: null, departmentId: null, location: null, workMode: "onSite",
  jobTypeId: null, hours: null, openings: 1, closingDate: null, hiringManagerId: null, budget: null,
};

export type Hiring = ReturnType<typeof useHiring>;

// All recruiting data and the actions on it. After any change the affected data is read again
// from the API, which is local and quick, so the screen never drifts from what was saved.
export function useHiring() {
  const [jobs, setJobs] = useState<JobListItem[]>([]);
  const [jobId, setJobId] = useState<string | null>(null);
  const [candidates, setCandidates] = useState<Candidate[]>([]);
  const [lists, setLists] = useState<Lists>({ categories: [], departments: [], jobTypes: [] });
  const [ranking, setRanking] = useState<Ranking | null>(null);
  const [topN, setTopN] = useState(5);
  const [busy, setBusy] = useState<string | null>("Loading…");
  const [error, setError] = useState<string | null>(null);

  // Goes up with every change, so open panels know to read their own data again.
  const [version, setVersion] = useState(0);

  // A background read can finish after the user has opened another job.
  const openJobId = useRef<string | null>(null);

  const jobItem = jobs.find((j) => j.job.id === jobId) ?? null;
  const job = jobItem?.job ?? null;

  function showJob(id: string | null) {
    openJobId.current = id;
    setJobId(id);
    setRanking(null);
  }

  const showRanking = (result: Ranking) => {
    if (openJobId.current === result.jobId) setRanking(result);
  };

  const reload = useCallback(async (n: number) => {
    const id = openJobId.current;
    const [allJobs, people, groups, saved] = await Promise.all([
      api.listJobs(),
      api.listCandidates(),
      api.getLists(),
      id ? api.savedRanking(id, n) : null,
    ]);
    setJobs(allJobs);
    setCandidates(people);
    setLists(groups);
    if (saved && openJobId.current === saved.jobId) setRanking(saved);
    setVersion((v) => v + 1);
  }, []);

  useEffect(() => {
    reload(5)
      .catch((e: unknown) => setError(errorText(e)))
      .finally(() => setBusy(null));
  }, [reload]);

  // Slow work: one at a time, with progress shown and controls disabled.
  async function run(message: string, work: () => Promise<void>) {
    setBusy(message);
    setError(null);
    try {
      await work();
    } catch (e) {
      setError(errorText(e));
    } finally {
      setBusy(null);
    }
  }

  // Quick changes: save, then read everything again. Returns whether it worked.
  async function change(work: () => Promise<unknown>): Promise<boolean> {
    setError(null);
    try {
      await work();
      await reload(topN);
      return true;
    } catch (e) {
      setError(errorText(e));
      return false;
    }
  }

  // Adds resumes a few at a time. One bad file is reported without stopping the others.
  async function addResumes(tasks: (() => Promise<Candidate>)[]) {
    const problems: string[] = [];
    let done = 0;
    const progress = () => setBusy(`Reading resumes: ${done} of ${tasks.length} done…`);
    progress();

    const queue = [...tasks];
    await Promise.all(
      Array.from({ length: PARALLEL_UPLOADS }, async () => {
        for (let task = queue.shift(); task; task = queue.shift()) {
          try {
            const added = await task();
            setCandidates((c) => [added, ...c.filter((x) => x.id !== added.id)]);
          } catch (e) {
            problems.push(errorText(e));
          }
          done++;
          progress();
        }
      }),
    );
    await reload(topN);
    if (problems.length > 0) throw new Error([...new Set(problems)].join(" "));
  }

  // New people are checked right away, so a job's ranking is up to date after an upload.
  async function rankNow(id: string, n = topN) {
    setBusy("Checking resumes against the job…");
    showRanking(await api.rank(id, n));
  }

  return {
    jobs, job, jobItem, candidates, lists, ranking, topN, busy, error, version,
    change,
    dismissError: () => setError(null),

    openJob: (id: string) => {
      if (id === openJobId.current) return;
      showJob(id);
      void run("Loading…", async () => showRanking(await api.savedRanking(id, topN)));
    },

    // Resolves to the new job's id, or null if it failed.
    createJob: async (details: JobDetails, asDraft: boolean) => {
      let id: string | null = null;
      await run("Reading the job description…", async () => {
        id = (await api.createJob(details, asDraft)).id;
        showJob(id);
        await reload(topN);
      });
      return id as string | null;
    },

    updateJob: (id: string, details: JobDetails) => change(() => api.updateJob(id, details)),
    setJobStatus: (id: string, status: JobStatus) => change(() => api.setJobStatus(id, status)),

    // Only resumes without a saved check cost an AI request, so this is instant when all have one.
    rank: (n: number) => {
      setTopN(n);
      if (jobId) void run("Checking resumes…", () => rankNow(jobId, n));
    },

    setRankedGroups: (groups: CandidateGroup[], libraryCategoryIds?: string[]) => change(() => api.setRankedGroups(jobId!, groups, libraryCategoryIds)),

    deleteJob: async (target: Job) =>
      window.confirm(`Delete "${target.title}" with its ranking, stages and interviews? To keep them, close the job instead.`) &&
      (await change(async () => {
        await api.deleteJob(target.id);
        showJob(null);
      })),

    updateRequirements: (requirements: Requirement[]) => change(() => api.updateRequirements(jobId!, requirements)),

    rebuildRequirements: () => {
      if (!window.confirm("Read the checklist again from the description? Every saved check for this job is cleared, and people have to be checked again.")) return;
      void run("Reading the job description…", async () => {
        await api.rebuildRequirements(jobId!);
        await reload(topN);
      });
    },

    setStage: (targetJob: string, ids: string[], stage: Stage, reason: string | null = null) =>
      change(() => api.setStage(targetJob, ids, stage, reason)),

    // They stay on any job they are on already.
    addToJob: (targetJob: string, ids: string[]) =>
      change(async () => {
        const { added } = await api.addApplicants(targetJob, ids);
        if (added === 0) throw new Error(ids.length === 1 ? "This person is already on that job." : "All of them are already on that job.");
      }),

    removeFromJob: (targetJob: string, ids: string[]) =>
      change(async () => {
        const { removed } = await api.removeApplicants(targetJob, ids);
        if (removed === ids.length) return;
        await reload(topN);
        throw new Error(`${count(ids.length - removed, "person", "people")} stayed on the job. Only people at the New stage without an interview can be taken off. Reject the others instead.`);
      }),

    // To a job's applicants, or only to the library.
    upload: (files: File[], targetJob: string | null) =>
      run("Reading resumes…", async () => {
        try {
          await addResumes(files.map((f) => () => (targetJob ? api.uploadToJob(targetJob, f) : api.uploadResume(f))));
        } finally {
          if (targetJob) await rankNow(targetJob);
        }
      }),

    // A made-up job with eight made-up applicants.
    loadSamples: async () => {
      let id: string | null = null;
      await run("Loading sample data…", async () => {
        const samples = await api.getSamples();
        // Only managers may do this. Without it, the samples simply have no category.
        if (lists.categories.length === 0) await api.addStarter("categories", "Software and IT").catch(() => {});
        const created = await api.createJob({ ...EMPTY_JOB, title: samples.jobTitle, description: samples.jobDescription }, false);
        id = created.id;
        showJob(created.id);
        await addResumes(samples.resumes.map((name) => () => api.addSample(name, created.id)));
        await rankNow(created.id);
      });
      return id as string | null;
    },

    // Replaces the category and seniority people have now.
    sort: (ids: string[]) =>
      run("Sorting people…", async () => {
        let sorted = 0;
        try {
          for (let i = 0; i < ids.length; i += SORT_AT_ONCE) {
            setBusy(`Sorting people: ${i} of ${ids.length} done…`);
            sorted += (await api.categorize(ids.slice(i, i + SORT_AT_ONCE))).categorized;
          }
        } finally {
          await reload(topN);
        }
        if (sorted < ids.length) throw new Error(`No category fitted ${count(ids.length - sorted, "person", "people")}. Set theirs by hand, or add a category.`);
      }),

    resolveDuplicate: (added: Candidate, keep: DuplicateChoice) =>
      run("Saving…", async () => {
        await api.resolveDuplicate(added.id, keep);
        await reload(topN);
        if (keep !== "new" || !jobId || !ranking || ranking.checkedCandidates === 0) return;

        // The kept resume replaced one that had been checked, so check it too.
        setBusy("Checking the newer resume…");
        showRanking(await api.rank(jobId, topN));
      }),

    // The assistant may have checked more resumes while answering.
    refreshRanking: () => {
      if (jobId) api.savedRanking(jobId, topN).then(showRanking, () => {});
    },

    deleteCandidates: async (ids: string[]) =>
      window.confirm(`Delete ${count(ids.length, "resume")} with all results, notes and interviews? This can't be undone.`) &&
      (await change(() => api.deleteCandidates(ids))),
  };
}
