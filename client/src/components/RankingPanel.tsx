import { useState } from "react";
import { count, fileNote, years } from "../format";
import type { Candidate, DuplicateChoice, Job, Ranking } from "../types";
import { DuplicateNotice } from "./DuplicateNotice";
import { Icon } from "./Icon";
import { MatchStrip } from "./MatchStrip";

const TOP_N_CHOICES = [3, 5, 10, 20];

interface Props {
  job: Job | null;
  ranking: Ranking | null;
  candidates: Candidate[];
  topN: number;
  selectedId: string | null;
  busy: string | null;
  error: string | null;
  onDismissError: () => void;
  onTopN: (n: number) => void;
  onUpdate: () => void;
  onSelect: (id: string) => void;
  onResolveDuplicate: (added: Candidate, keep: DuplicateChoice) => void;
  onShortlist: (id: string, on: boolean) => void;
  onOpenAssistant: () => void;
}

export function RankingPanel(p: Props) {
  const [shortlistOnly, setShortlistOnly] = useState(false);

  // The API also returns shortlisted people ranked below the top N.
  const checked = p.ranking?.results ?? [];
  const results = checked.filter((r) => r.rank <= p.topN);
  const shortlisted = checked.filter((r) => r.shortlisted);
  const filtering = shortlistOnly && shortlisted.length > 0;
  const shown = filtering ? shortlisted : results;
  const unchecked = p.ranking ? p.candidates.length - p.ranking.checkedCandidates : 0;

  return (
    <main className="ranking-panel">
      <header>
        <div>
          <h1>{p.job ? p.job.title : "Find the right people for a job"}</h1>
          {p.job && p.ranking && results.length > 0 && (
            <p className="subtitle">
              {filtering ? `${count(shown.length, "shortlisted candidate")}` : `Top ${results.length} of ${count(p.candidates.length, "resume")}`}
              {unchecked > 0 && `, ${unchecked} not checked in detail`}
            </p>
          )}
        </div>
        <div className="header-actions">
          <label htmlFor="top-n">Show top</label>
          <select id="top-n" value={p.topN} disabled={p.busy !== null} onChange={(e) => p.onTopN(Number(e.target.value))}>
            {TOP_N_CHOICES.map((n) => (
              <option key={n}>{n}</option>
            ))}
          </select>
          <button type="button" className="ask" disabled={p.candidates.length === 0} onClick={p.onOpenAssistant}>
            <Icon name="chat" />
            Ask assistant
          </button>
        </div>
      </header>

      {p.error && (
        <div className="notice error" role="alert">
          <span>{p.error}</span>
          <button type="button" className="icon-button" onClick={p.onDismissError} aria-label="Dismiss">
            <Icon name="close" />
          </button>
        </div>
      )}
      {p.ranking && p.ranking.couldNotCheck.length > 0 && (
        <div className="notice">
          <span>Couldn't check {p.ranking.couldNotCheck.join(", ")}. They aren't ranked yet.</span>
        </div>
      )}
      <DuplicateNotice candidates={p.candidates} busy={p.busy !== null} onResolve={p.onResolveDuplicate} />
      <div className="status" role="status">
        {p.busy && (
          <>
            <span className="progress" />
            {p.busy}
          </>
        )}
      </div>

      {results.length > 0 && p.job ? (
        <>
          <div className="list-tools">
            <p className="legend" aria-hidden="true">
              <span className="cell met" /> Met
              <span className="cell partial" /> Partly met
              <span className="cell missing" /> Not shown
            </p>
            <div>
              {unchecked > 0 && !p.busy && (
                <button type="button" className="text-button" onClick={p.onUpdate}>
                  Update ranking
                </button>
              )}
              {shortlisted.length > 0 && (
                <button type="button" className="text-button" aria-pressed={filtering} onClick={() => setShortlistOnly(!filtering)}>
                  {filtering ? "Show everyone" : `Shortlist (${shortlisted.length})`}
                </button>
              )}
            </div>
          </div>

          <ol className="results">
            {shown.map((r) => (
              <li key={r.candidate.id} className={r.candidate.id === p.selectedId ? "selected" : undefined}>
                <span className="rank">{r.rank}</span>
                <button type="button" className="person" onClick={() => p.onSelect(r.candidate.id)} aria-current={r.candidate.id === p.selectedId}>
                  <strong>{r.candidate.profile.name}</strong>
                  <span>
                    {r.candidate.profile.headline}, {years(r.candidate.profile.yearsExperience).toLowerCase()}
                  </span>
                  {fileNote(r.candidate, p.candidates) && <span>{fileNote(r.candidate, p.candidates)}</span>}
                </button>
                <div className="score">
                  <strong>{r.score}</strong>
                  <span>
                    {r.mustHavesMet} of {r.mustHavesTotal} must-haves
                  </span>
                </div>
                <button
                  type="button"
                  className={`star${r.shortlisted ? " on" : ""}`}
                  aria-pressed={r.shortlisted}
                  aria-label={`Shortlist ${r.candidate.profile.name}`}
                  title={r.shortlisted ? "Remove from shortlist" : "Add to shortlist"}
                  onClick={() => p.onShortlist(r.candidate.id, !r.shortlisted)}
                >
                  <Icon name="star" filled={r.shortlisted} />
                </button>
                <MatchStrip requirements={p.job!.requirements} verdicts={r.verdicts} onClick={() => p.onSelect(r.candidate.id)} />
              </li>
            ))}
          </ol>
        </>
      ) : (
        !p.busy && <Empty job={p.job} candidateCount={p.candidates.length} onUpdate={p.onUpdate} />
      )}
    </main>
  );
}

function Empty({ job, candidateCount, onUpdate }: { job: Job | null; candidateCount: number; onUpdate: () => void }) {
  if (job)
    return (
      <div className="empty">
        <p>{candidateCount === 0 ? "Add resumes to see who fits this job." : "No resumes have been checked for this job yet."}</p>
        {candidateCount > 0 && (
          <button type="button" className="primary" onClick={onUpdate}>
            Find top candidates
          </button>
        )}
      </div>
    );

  return (
    <ol className="steps">
      <li>
        <strong>Add resumes</strong>
        <span>Upload PDFs, or use the sample data to try it out.</span>
      </li>
      <li>
        <strong>Paste a job description</strong>
        <span>It becomes a checklist of must-haves and nice-to-haves.</span>
      </li>
      <li>
        <strong>Review the ranking</strong>
        <span>Every score is backed by quotes from the resume.</span>
      </li>
    </ol>
  );
}
