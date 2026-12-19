import { useEffect, useRef, useState } from "react";
import "./App.css";
import { api } from "./api/client";
import { AssistantPanel } from "./components/AssistantPanel";
import { CandidatePanel } from "./components/CandidatePanel";
import { JobPanel } from "./components/JobPanel";
import { RankingPanel } from "./components/RankingPanel";
import { count, errorText } from "./format";
import type { Candidate, DuplicateChoice, Job, Ranking, Requirement } from "./types";

const EMPTY_DRAFT = { title: "", description: "" };
const PARALLEL_UPLOADS = 3;

export default function App() {
  const [jobs, setJobs] = useState<Job[]>([]);
  const [jobId, setJobId] = useState<string | null>(null);
  const [draft, setDraft] = useState(EMPTY_DRAFT);
  const [candidates, setCandidates] = useState<Candidate[]>([]);
  const [ranking, setRanking] = useState<Ranking | null>(null);
  const [topN, setTopN] = useState(5);
  const [selectedId, setSelectedId] = useState<string | null>(null);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const [busy, setBusy] = useState<string | null>("Loading…");
  const [error, setError] = useState<string | null>(null);

  const job = jobs.find((j) => j.id === jobId) ?? null;
  const selected = candidates.find((c) => c.id === selectedId) ?? null;

  // A background refresh can finish after the user has opened another job.
  const openJobId = useRef<string | null>(null);

  function openJob(id: string | null) {
    openJobId.current = id;
    setJobId(id);
    setRanking(null);
  }

  // Everything that blocks the screen goes through here: one at a time, with its error shown.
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

  function showRanking(result: Ranking) {
    if (openJobId.current !== result.jobId) return;
    setRanking(result);
    setSelectedId((id) => id ?? result.results[0]?.candidate.id ?? null);
  }

  useEffect(() => {
    const load = async () => {
      const [savedJobs, people] = await Promise.all([api.listJobs(), api.listCandidates()]);
      setJobs(savedJobs);
      setCandidates(people);
      if (savedJobs.length > 0) {
        openJob(savedJobs[0].id);
        showRanking(await api.savedRanking(savedJobs[0].id, 5));
      }
    };
    load()
      .catch((e: unknown) => setError(errorText(e)))
      .finally(() => setBusy(null));
  }, []);

  const selectJob = (id: string | null) => {
    setSelectedId(null);
    openJob(id);
    if (id) void run("Loading…", async () => showRanking(await api.savedRanking(id, topN)));
  };

  const findCandidates = () =>
    run("Reading the job description…", async () => {
      const created = await api.createJob(draft.title, draft.description);
      setJobs((j) => [created, ...j]);
      setSelectedId(null);
      openJob(created.id);
      setDraft(EMPTY_DRAFT);
      setBusy(`Checking ${count(candidates.length, "resume")} against the job…`);
      showRanking(await api.rank(created.id, topN));
    });

  // Only resumes without a saved check cost an AI request, so this is instant when all have one.
  const rank = (n: number) => {
    setTopN(n);
    if (jobId && candidates.length > 0) void run("Checking resumes…", async () => showRanking(await api.rank(jobId, n)));
  };

  const updateRequirements = (requirements: Requirement[]) =>
    run("Updating scores…", async () => {
      const updated = await api.updateRequirements(jobId!, requirements);
      setJobs((j) => j.map((x) => (x.id === updated.id ? updated : x)));
      showRanking(await api.savedRanking(updated.id, topN));
    });

  const deleteJob = (target: Job) => {
    if (!window.confirm(`Delete "${target.title}", its ranking and its shortlist?`)) return;
    void run("Deleting…", async () => {
      await api.deleteJob(target.id);
      const rest = jobs.filter((j) => j.id !== target.id);
      setJobs(rest);
      setSelectedId(null);
      openJob(rest[0]?.id ?? null);
      if (rest[0]) showRanking(await api.savedRanking(rest[0].id, topN));
    });
  };

  const deleteCandidate = (target: Candidate) => {
    if (!window.confirm(`Delete ${target.profile.name}'s resume and results?`)) return;
    void run("Deleting…", async () => {
      await api.deleteCandidate(target.id);
      setCandidates((c) => c.filter((x) => x.id !== target.id));
      setSelectedId((id) => (id === target.id ? null : id));
      if (jobId) showRanking(await api.savedRanking(jobId, topN));
    });
  };

  const resolveDuplicate = (added: Candidate, keep: DuplicateChoice) =>
    run("Saving…", async () => {
      await api.resolveDuplicate(added.id, keep);
      const people = await api.listCandidates();
      setCandidates(people);
      setSelectedId((id) => (people.some((c) => c.id === id) ? id : null));
      if (!jobId || !ranking) return;
      showRanking(await api.savedRanking(jobId, topN));
      if (keep !== "new" || ranking.results.length === 0) return;

      // The kept resume replaced one that had been checked, so check it too.
      setBusy("Checking the newer resume…");
      showRanking(await api.rank(jobId, topN));
    });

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
            setCandidates((c) => [added, ...c]);
          } catch (e) {
            problems.push(errorText(e));
          }
          done++;
          progress();
        }
      }),
    );
    if (problems.length > 0) throw new Error([...new Set(problems)].join(" "));
  }

  const upload = (files: File[]) => run("Reading resumes…", () => addResumes(files.map((f) => () => api.uploadResume(f))));

  const loadSamples = () =>
    run("Loading sample data…", async () => {
      const samples = await api.getSamples();
      if (!job && !draft.title && !draft.description)
        setDraft({ title: samples.jobTitle, description: samples.jobDescription });
      await addResumes(samples.resumes.map((name) => () => api.addSample(name)));
    });

  async function setShortlisted(id: string, on: boolean) {
    const target = jobId!;
    const apply = (value: boolean) =>
      setRanking((r) =>
        r && r.jobId === target
          ? { ...r, results: r.results.map((x) => (x.candidate.id === id ? { ...x, shortlisted: value } : x)) }
          : r,
      );
    apply(on);
    try {
      await api.setShortlisted(target, id, on);
    } catch (e) {
      apply(!on);
      setError(errorText(e));
    }
  }

  // The assistant may have checked more resumes while answering.
  function refreshAfterAnswer() {
    if (jobId) api.savedRanking(jobId, topN).then(showRanking, () => {});
  }

  const select = (id: string) => {
    setSelectedId(id);
    setAssistantOpen(false);
  };

  return (
    <div className={`app${selected ? " has-selection" : ""}`}>
      <JobPanel
        jobs={jobs}
        job={job}
        draft={draft}
        candidates={candidates}
        busy={busy}
        onDraft={setDraft}
        onOpenJob={selectJob}
        onDeleteJob={deleteJob}
        onFind={findCandidates}
        onRequirements={updateRequirements}
        onUpload={upload}
        onLoadSamples={loadSamples}
        onSelectCandidate={select}
        onDeleteCandidate={deleteCandidate}
      />
      <RankingPanel
        job={job}
        ranking={ranking}
        candidates={candidates}
        topN={topN}
        selectedId={selectedId}
        busy={busy}
        error={error}
        onDismissError={() => setError(null)}
        onTopN={rank}
        onUpdate={() => rank(topN)}
        onSelect={select}
        onResolveDuplicate={resolveDuplicate}
        onShortlist={setShortlisted}
        onOpenAssistant={() => setAssistantOpen(true)}
      />
      {selected && (
        <CandidatePanel
          key={selected.id}
          candidate={selected}
          ranked={ranking?.results.find((r) => r.candidate.id === selected.id) ?? null}
          job={job}
          onClose={() => setSelectedId(null)}
          onShortlist={setShortlisted}
        />
      )}
      <AssistantPanel
        key={jobId ?? "no-job"}
        job={job}
        top={ranking?.results ?? []}
        open={assistantOpen}
        onClose={() => setAssistantOpen(false)}
        onSelect={select}
        onAnswered={refreshAfterAnswer}
      />
    </div>
  );
}
