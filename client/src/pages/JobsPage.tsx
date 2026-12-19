import { useState } from "react";
import { BulkBar } from "../components/BulkBar";
import { Icon } from "../components/Icon";
import { MatchStrip } from "../components/MatchStrip";
import { Messages } from "../components/Messages";
import { StageSelect } from "../components/StageSelect";
import { count, fileNote, STAGE_LABEL, STAGES, years } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Role, Stage } from "../types";

const TOP_N_CHOICES = [3, 5, 10, 20];

interface Props {
  hiring: Hiring;
  role: Role;
  openId: string | null;
  onSelect: (id: string) => void;
  onMove: (jobId: string, ids: string[], stage: Stage) => void;
  onOpenAssistant: () => void;
}

export function JobsPage({ hiring, role, openId, onSelect, onMove, onOpenAssistant }: Props) {
  // "new" stands for the ranking itself. The other tabs show one stage each.
  const [tab, setTab] = useState<Stage>("new");
  const [selected, setSelected] = useState<string[]>([]);
  const { job, ranking, candidates, busy, topN } = hiring;

  const all = ranking?.results ?? [];
  const inTab = (stage: Stage) => (stage === "new" ? all.filter((r) => r.rank !== null && r.rank <= topN) : all.filter((r) => r.stage === stage));
  const shown = inTab(tab);
  const selectedHere = selected.filter((id) => shown.some((r) => r.candidate.id === id));
  const unchecked = ranking ? ranking.totalCandidates - ranking.checkedCandidates : 0;

  const toggle = (id: string) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  return (
    <main className="page">
      <header>
        <div>
          <h1>{job ? job.title : "Find the right people for a job"}</h1>
          {job && ranking && (
            <p className="subtitle">
              {count(ranking.totalCandidates, "candidate")} in the running{unchecked > 0 && `, ${unchecked} not checked in detail`}
            </p>
          )}
        </div>
        <div className="header-actions">
          <label htmlFor="top-n">Show top</label>
          <select id="top-n" value={topN} disabled={busy !== null} onChange={(e) => hiring.rank(Number(e.target.value))}>
            {TOP_N_CHOICES.map((n) => (
              <option key={n}>{n}</option>
            ))}
          </select>
          <button type="button" className="ask" disabled={candidates.length === 0} onClick={onOpenAssistant}>
            <Icon name="chat" />
            Ask assistant
          </button>
        </div>
      </header>

      <Messages hiring={hiring} />

      {!job && !busy && <Steps hasResumes={candidates.length > 0} />}

      {job && ranking && (
        <>
          <div className="stage-tabs" role="group" aria-label="Hiring stage">
            {STAGES.map((s) => (
              <button
                key={s}
                type="button"
                aria-pressed={tab === s}
                onClick={() => {
                  setTab(s);
                  setSelected([]);
                }}
              >
                {s === "new" ? "Ranking" : STAGE_LABEL[s]}
                {s !== "new" && <span>{inTab(s).length}</span>}
              </button>
            ))}
          </div>

          {shown.length === 0 ? (
            !busy && (
              <div className="empty">
                <p>{tab === "new" ? emptyRanking(candidates.length, ranking.totalCandidates) : `Nobody is at the ${STAGE_LABEL[tab].toLowerCase()} stage.`}</p>
                {tab === "new" && unchecked > 0 && (
                  <button type="button" className="primary" onClick={() => hiring.rank(topN)}>
                    Find top candidates
                  </button>
                )}
              </div>
            )
          ) : (
            <>
              <div className="list-tools">
                <label className="check">
                  <input
                    type="checkbox"
                    checked={selectedHere.length === shown.length}
                    onChange={(e) => setSelected(e.target.checked ? shown.map((r) => r.candidate.id) : [])}
                  />
                  Select all
                </label>
                <p className="legend" aria-hidden="true">
                  <span className="cell met" /> Met
                  <span className="cell partial" /> Partly met
                  <span className="cell missing" /> Not shown
                </p>
                {unchecked > 0 && !busy && (
                  <button type="button" className="text-button" onClick={() => hiring.rank(topN)}>
                    Update ranking
                  </button>
                )}
              </div>

              <BulkBar
                hiring={hiring}
                role={role}
                ids={selectedHere}
                onDone={() => setSelected([])}
                move={(ids, stage) => onMove(job.id, ids, stage)}
                stages={shown.filter((r) => selectedHere.includes(r.candidate.id)).map((r) => r.stage)}
                exportName={`${job.title} - ${tab === "new" ? "ranking" : STAGE_LABEL[tab]}`}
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
                      {fileNote(r.candidate, candidates) && <span>{fileNote(r.candidate, candidates)}</span>}
                      {r.rejectReason && <span className="reason">Rejected: {r.rejectReason}</span>}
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
                    <StageSelect name={r.candidate.profile.name} stage={r.stage} role={role} onChange={(s) => onMove(job.id, [r.candidate.id], s)} />
                  </li>
                ))}
              </ol>
            </>
          )}
        </>
      )}
    </main>
  );
}

function emptyRanking(people: number, competing: number) {
  if (people === 0) return "Add resumes on the Candidates page to see who fits this job.";
  if (competing === 0) return "Nobody is in the running. Check the job's category, and whether people are active.";
  return "No resumes have been checked for this job yet.";
}

function Steps({ hasResumes }: { hasResumes: boolean }) {
  return (
    <ol className="steps">
      <li>
        <strong>Add resumes</strong>
        <span>{hasResumes ? "Done. You can add more on the Candidates page." : <a href="#candidates">Go to Candidates to upload PDFs or load sample data.</a>}</span>
      </li>
      <li>
        <strong>Paste a job description</strong>
        <span>It becomes a checklist of must-haves and nice-to-haves.</span>
      </li>
      <li>
        <strong>Move people through the stages</strong>
        <span>Shortlist, interview and decide, with evidence for every score.</span>
      </li>
    </ol>
  );
}
