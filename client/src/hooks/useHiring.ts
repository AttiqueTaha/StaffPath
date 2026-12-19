import { useCallback, useEffect, useRef, useState } from "react";
import { api } from "../api/client";
import { count, errorText } from "../format";
import type { Candidate, Category, DuplicateChoice, Job, Ranking, Requirement, Stage } from "../types";

const EMPTY_DRAFT = { title: "", description: "", categoryId: null as string | null };
const PARALLEL_UPLOADS = 3;

export type Hiring = ReturnType<typeof useHiring>;

// All recruiting data and the actions on it. After any change the affected data is read again
// from the API, which is local and quick, so the screen never drifts from what was saved.
export function useHiring() {
  const [jobs, setJobs] = useState<Job[]>([]);
  const [jobId, setJobId] = useState<string | null>(null);
  const [draft, setDraft] = useState(EMPTY_DRAFT);
  const [candidates, setCandidates] = useState<Candidate[]>([]);
  const [categories, setCategories] = useState<Category[]>([]);
  const [ranking, setRanking] = useState<Ranking | null>(null);
  const [topN, setTopN] = useState(5);
  const [busy, setBusy] = useState<string | null>("Loading…");
  const [error, setError] = useState<string | null>(null);

  // Goes up with every change, so open panels know to read their own data again.
  const [version, setVersion] = useState(0);

  // A background read can finish after the user has opened another job.
  const openJobId = useRef<string | null>(null);

  const job = jobs.find((j) => j.id === jobId) ?? null;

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
      api.listCategories(),
      id ? api.savedRanking(id, n) : null,
    ]);
    setJobs(allJobs);
    setCandidates(people);
    setCategories(groups);
    if (saved && openJobId.current === saved.jobId) setRanking(saved);
    setVersion((v) => v + 1);
    return allJobs;
  }, []);

  useEffect(() => {
    reload(5)
      .then(async (allJobs) => {
        if (allJobs.length === 0 || openJobId.current) return;
        openJobId.current = allJobs[0].id;
        setJobId(allJobs[0].id);
        setRanking(await api.savedRanking(allJobs[0].id, 5));
      })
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

  return {
    jobs, job, draft, setDraft, candidates, categories, ranking, topN, busy, error, version,
    change,
    dismissError: () => setError(null),

    openJob: (id: string | null) => {
      showJob(id);
      if (id) void run("Loading…", async () => showRanking(await api.savedRanking(id, topN)));
    },

    createJob: () =>
      run("Reading the job description…", async () => {
        const created = await api.createJob(draft);
        showJob(created.id);
        setDraft(EMPTY_DRAFT);
        await reload(topN);
        setBusy("Checking resumes against the job…");
        showRanking(await api.rank(created.id, topN));
      }),

    // Only resumes without a saved check cost an AI request, so this is instant when all have one.
    rank: (n: number) => {
      setTopN(n);
      if (jobId && candidates.length > 0) void run("Checking resumes…", async () => showRanking(await api.rank(jobId, n)));
    },

    deleteJob: (target: Job) => {
      if (!window.confirm(`Delete "${target.title}" with its ranking, stages and interviews?`)) return;
      const next = jobs.find((j) => j.id !== target.id)?.id ?? null;
      void change(async () => {
        await api.deleteJob(target.id);
        showJob(next);
      });
    },

    updateRequirements: (requirements: Requirement[]) => change(() => api.updateRequirements(jobId!, requirements)),
    setJobCategory: (categoryId: string | null) => change(() => api.setJobCategory(jobId!, categoryId)),

    setStage: (targetJob: string, ids: string[], stage: Stage, reason: string | null = null) =>
      change(() => api.setStage(targetJob, ids, stage, reason)),

    upload: (files: File[]) => run("Reading resumes…", () => addResumes(files.map((f) => () => api.uploadResume(f)))),

    loadSamples: () =>
      run("Loading sample data…", async () => {
        const samples = await api.getSamples();
        if (!job && !draft.title && !draft.description)
          setDraft({ title: samples.jobTitle, description: samples.jobDescription, categoryId: null });
        await addResumes(samples.resumes.map((name) => () => api.addSample(name)));
      }),

    categorize: () =>
      run("Sorting people into categories…", async () => {
        const { categorized } = await api.categorize();
        await reload(topN);
        if (categorized === 0) throw new Error("No category fitted the remaining people. Set theirs by hand, or add a category.");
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
