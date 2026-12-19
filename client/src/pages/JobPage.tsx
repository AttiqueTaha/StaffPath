import { useState } from "react";
import { BulkBar } from "../components/BulkBar";
import { FilterBar } from "../components/FilterBar";
import { Icon } from "../components/Icon";
import { JobDetailsTab } from "../components/JobDetailsTab";
import { LabelSelect } from "../components/LabelSelect";
import { ListSelect } from "../components/ListSelect";
import { MatchStrip } from "../components/MatchStrip";
import { Messages } from "../components/Messages";
import { StageSelect } from "../components/StageSelect";
import { UploadButton } from "../components/UploadButton";
import { ALL_APPLICANTS, matchesApplicant } from "../filters";
import { canManageHiring, count, fileNote, GROUP_LABEL, JOB_STATUS_LABEL, SENIORITY_LABEL, SOURCE_LABEL, sourceText, STAGE_LABEL, STAGES, years } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { JobCandidate, JobListItem, JobStatus, Role, Stage } from "../types";

const TOP_N_CHOICES = [3, 5, 10, 20];

type Tab = "ranking" | "applicants" | Stage | "details";
const TABS: Tab[] = ["ranking", "applicants", ...STAGES.slice(1), "details"];
const tabLabel = (t: Tab) => (t === "ranking" ? "Ranking" : t === "applicants" ? "Applicants" : t === "details" ? "Details" : STAGE_LABEL[t]);

const NEXT: Record<JobStatus, [JobStatus, string][]> = {
  draft: [["open", "Open job"], ["closed", "Close"]],
  open: [["onHold", "Put on hold"], ["closed", "Close"]],
  onHold: [["open", "Reopen"], ["closed", "Close"]],
  closed: [["open", "Reopen"]],
};

interface Props {
  hiring: Hiring;
  item: JobListItem;
  roles: Role[];
  openId: string | null;
  onSelect: (id: string) => void;
  onMove: (jobId: string, ids: string[], stage: Stage) => void;
  onOpenAssistant: () => void;
  onDeleted: () => void;
}

export function JobPage({ hiring, item, roles, openId, onSelect, onMove, onOpenAssistant, onDeleted }: Props) {
  const [tab, setTab] = useState<Tab>("ranking");
  const [selected, setSelected] = useState<string[]>([]);
  const [filters, setFilters] = useState(ALL_APPLICANTS);
  const { job, acceptsPeople } = item;
  const { ranking, candidates, busy, topN } = hiring;

  const all = ranking?.results ?? [];
  const inTab = (t: Tab): JobCandidate[] =>
    t === "ranking" ? all.filter((r) => r.rank !== null && r.rank <= topN)
    : t === "applicants" ? all.filter((r) => r.application)
    : all.filter((r) => r.application?.stage === t);
  // A search in the ranking covers everyone who is ranked, not only the top few.
  const filtering = Object.values(filters).some((v) => v !== "");
  const people = filtering && tab === "ranking" ? all.filter((r) => r.rank !== null) : inTab(tab);
  const shown = filtering ? people.filter((r) => matchesApplicant(r, filters)) : people;
  const categories = hiring.lists.categories.filter((c) => c.id === filters.category || all.some((r) => r.candidate.categoryId === c.id));
  const chosen = shown.filter((r) => selected.includes(r.candidate.id));
  const unchecked = ranking ? ranking.totalCandidates - ranking.checkedCandidates : 0;
  // The most new AI checks one ranking can make. Mirrors RankingService: a few more than shown, and
  // people who were checked before cost nothing.
  const newChecks = Math.min(unchecked, Math.max(topN * 2, topN + 5));
  const toggle = (id: string) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  const emptyText =
    tab === "ranking"
      ? ranking?.totalCandidates === 0
        ? `Nobody to rank yet. This job ranks: ${job.rankedGroups.map((g) => GROUP_LABEL[g]).join(", ")}.`
        : "No resumes have been checked for this job yet."
      : tab === "applicants"
        ? "Nobody has applied yet. Upload resumes, or add people from the Candidates page."
        : `Nobody is at the ${tabLabel(tab).toLowerCase()} stage.`;

  return (
    <main className="page">
      <header>
        <div>
          <h1>{job.title}</h1>
          <p className="subtitle">
            <span className={`badge ${job.status}`}>{JOB_STATUS_LABEL[job.status]}</span>{" "}
            {ranking && `${count(ranking.totalCandidates, "person", "people")} to rank${unchecked > 0 ? `, ${unchecked} not checked in detail` : ""}`}
            {job.status === "open" && !acceptsPeople && ". The closing date has passed."}
          </p>
        </div>
        <div className="header-actions">
          <UploadButton label="Upload resumes" multiple disabled={busy !== null || !acceptsPeople} onFiles={(files) => void hiring.upload(files, job.id)} />
          <button type="button" className="ask" disabled={candidates.length === 0} onClick={onOpenAssistant}>
            <Icon name="chat" />
            Ask assistant
          </button>
        </div>
      </header>
      <div className="job-actions">
        <a href={`#jobs/${job.id}/edit`}>Edit</a>
        {NEXT[job.status].map(([status, label]) => (
          <button key={label} type="button" className="text-button" disabled={busy !== null} onClick={() => void hiring.setJobStatus(job.id, status)}>
            {label}
          </button>
        ))}
        {canManageHiring(roles) && (
          <button type="button" className="text-button" disabled={busy !== null} onClick={() => void hiring.deleteJob(job).then((ok) => ok && onDeleted())}>
            Delete
          </button>
        )}
      </div>

      <Messages hiring={hiring} />

      <div className="stage-tabs" role="group" aria-label="Job view">
        {TABS.map((t) => (
          <button
            key={t}
            type="button"
            aria-pressed={tab === t}
            onClick={() => {
              setTab(t);
              setSelected([]);
            }}
          >
            {tabLabel(t)}
            {t !== "ranking" && t !== "details" && <span>{inTab(t).length}</span>}
          </button>
        ))}
      </div>

      {tab === "details" && <JobDetailsTab hiring={hiring} item={item} />}

      {tab !== "details" && people.length > 0 && (
        <FilterBar
          label="Search these people"
          placeholder="Name, skill, location or referrer"
          text={filters.text}
          onText={(text) => setFilters({ ...filters, text })}
          active={filtering}
          onClear={() => setFilters(ALL_APPLICANTS)}
        >
          <LabelSelect label="Source" any="Any source" labels={{ ...SOURCE_LABEL, notApplied: "Hasn't applied" }} value={filters.source} onChange={(source) => setFilters({ ...filters, source })} />
          <ListSelect label="Category" items={categories} value={filters.category} none="Any category" onChange={(id) => setFilters({ ...filters, category: id ?? "" })} />
          <LabelSelect label="Seniority" any="Any seniority" labels={SENIORITY_LABEL} value={filters.seniority} onChange={(seniority) => setFilters({ ...filters, seniority })} />
        </FilterBar>
      )}

      {tab !== "details" && ranking && shown.length === 0 && !busy && (
        <div className="empty">
          <p>{people.length > 0 ? "Nobody here matches these filters." : emptyText}</p>
          {people.length === 0 && tab === "ranking" && unchecked > 0 && (
            <>
              <button type="button" className="primary" onClick={() => hiring.rank(topN)}>
                Find top candidates
              </button>
              <small>Uses up to {count(newChecks, "AI check")}</small>
            </>
          )}
        </div>
      )}

      {tab !== "details" && shown.length > 0 && (
        <>
          <div className="list-tools">
            <label className="check">
              <input type="checkbox" checked={chosen.length === shown.length} onChange={(e) => setSelected(e.target.checked ? shown.map((r) => r.candidate.id) : [])} />
              {filtering ? `Select all ${shown.length} shown` : "Select all"}
            </label>
            <p className="legend" aria-hidden="true">
              <span className="cell met" /> Met
              <span className="cell partial" /> Partly met
              <span className="cell missing" /> Not shown
            </p>
            {tab === "ranking" && (
              <span className="show-top">
                <label htmlFor="top-n">Show top</label>
                <select id="top-n" value={topN} disabled={busy !== null} onChange={(e) => hiring.rank(Number(e.target.value))}>
                  {TOP_N_CHOICES.map((n) => (
                    <option key={n}>{n}</option>
                  ))}
                </select>
                {unchecked > 0 && !busy && (
                  <button type="button" className="text-button" onClick={() => hiring.rank(topN)}>
                    Update ranking (up to {count(newChecks, "AI check")})
                  </button>
                )}
              </span>
            )}
          </div>

          <BulkBar
            hiring={hiring}
            roles={roles}
            ids={chosen.map((r) => r.candidate.id)}
            onDone={() => setSelected([])}
            onJob={{ id: job.id, people: chosen, move: (ids, stage) => onMove(job.id, ids, stage) }}
            exportName={`${job.title} - ${tabLabel(tab)}`}
          />

          <ol className="results">
            {shown.map((r) => (
              <li key={r.candidate.id} className={r.candidate.id === openId ? "selected" : undefined}>
                <label className="check">
                  <input type="checkbox" checked={selected.includes(r.candidate.id)} onChange={() => toggle(r.candidate.id)} aria-label={`Select ${r.candidate.profile.name}`} />
                </label>
                <span className="rank">{r.rank ?? ""}</span>
                <button type="button" className="person" onClick={() => onSelect(r.candidate.id)} aria-current={r.candidate.id === openId}>
                  <strong>{r.candidate.profile.name}</strong>
                  <span>
                    {r.candidate.profile.headline}, {years(r.candidate.profile.yearsExperience).toLowerCase()}
                    {!r.candidate.isActive && " (inactive)"}
                  </span>
                  <span className="source">{sourceText(r.application)}</span>
                  {fileNote(r.candidate, candidates) && <span>{fileNote(r.candidate, candidates)}</span>}
                  {r.application?.rejectReason && <span className="reason">Rejected: {r.application.rejectReason}</span>}
                </button>
                <div className="score">
                  {r.score === null ? (
                    <span>Not checked</span>
                  ) : (
                    <>
                      <strong>{r.score}</strong>
                      <span>
                        {r.mustHavesMet} of {r.mustHavesTotal} must-haves
                      </span>
                    </>
                  )}
                </div>
                {r.score !== null && <MatchStrip requirements={job.requirements} verdicts={r.verdicts} onClick={() => onSelect(r.candidate.id)} />}
                <StageSelect name={r.candidate.profile.name} stage={r.application?.stage ?? null} roles={roles} onChange={(s) => onMove(job.id, [r.candidate.id], s)} />
              </li>
            ))}
          </ol>
        </>
      )}
    </main>
  );
}
