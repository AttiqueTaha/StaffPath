import { useEffect, useState } from "react";
import { api } from "../api/client";
import { addedOn, errorText, STATUS_LABEL, years } from "../format";
import type { Candidate, Job, Priority, RankedCandidate } from "../types";
import { Icon } from "./Icon";

interface Props {
  candidate: Candidate;
  ranked: RankedCandidate | null;
  job: Job | null;
  onClose: () => void;
  onShortlist: (id: string, on: boolean) => void;
}

// Rendered with key={candidate.id}, so its state starts fresh for each person.
export function CandidatePanel({ candidate, ranked, job, onClose, onShortlist }: Props) {
  const [showResume, setShowResume] = useState(false);
  const { profile } = candidate;

  return (
    <aside className="candidate-panel" aria-label={`Details for ${profile.name}`}>
      <button type="button" className="icon-button close" onClick={onClose} aria-label="Close details">
        <Icon name="close" />
      </button>

      <h2>{profile.name}</h2>
      <p className="headline">{profile.headline}</p>
      <p className="facts">{[years(profile.yearsExperience), profile.location].filter(Boolean).join(", ")}</p>
      <p className="facts">
        {candidate.fileName}, {addedOn(candidate)}
      </p>
      {candidate.isScan && (
        <p className="warning">This resume is a scan, so AI read its text and may have misread words. Check the original file.</p>
      )}

      {ranked && (
        <div className="score-line">
          <strong>{ranked.score}</strong>
          <span>
            out of 100
            <br />
            {ranked.mustHavesMet} of {ranked.mustHavesTotal} must-haves met
          </span>
          <button type="button" className={`shortlist${ranked.shortlisted ? " on" : ""}`} aria-pressed={ranked.shortlisted} onClick={() => onShortlist(candidate.id, !ranked.shortlisted)}>
            <Icon name="star" filled={ranked.shortlisted} />
            {ranked.shortlisted ? "Shortlisted" : "Shortlist"}
          </button>
        </div>
      )}

      <div className="tabs" role="group" aria-label="Candidate view">
        <button type="button" aria-pressed={!showResume} onClick={() => setShowResume(false)}>
          {ranked ? "Evidence" : "Profile"}
        </button>
        <button type="button" aria-pressed={showResume} onClick={() => setShowResume(true)}>
          Resume text
        </button>
      </div>

      {showResume ? (
        <ResumeText id={candidate.id} />
      ) : (
        <>
          <p>{profile.summary}</p>
          {profile.skills.length > 0 && <p className="skills">{profile.skills.join(", ")}</p>}
          {ranked && job && (
            <>
              <Evidence title="Must-haves" priority="must" job={job} ranked={ranked} />
              <Evidence title="Nice-to-haves" priority="nice" job={job} ranked={ranked} />
              <p className="fine-print">
                Must-haves count three times as much as nice-to-haves, and partly met counts half. Names and contact
                details are hidden from the AI during scoring.
              </p>
            </>
          )}
        </>
      )}
    </aside>
  );
}

function Evidence({ title, priority, job, ranked }: { title: string; priority: Priority; job: Job; ranked: RankedCandidate }) {
  const requirements = job.requirements.filter((r) => r.priority === priority);
  if (requirements.length === 0) return null;

  return (
    <section>
      <h3>{title}</h3>
      <ul className="evidence">
        {requirements.map((r) => {
          const verdict = ranked.verdicts.find((v) => v.requirementId === r.id);
          const status = verdict?.status ?? "missing";
          return (
            <li key={r.id}>
              <span className={`cell ${status}`} />
              <div>
                <p className="requirement">
                  <strong>{r.text}</strong>
                  <span className={`status-label ${status}`}>{STATUS_LABEL[status]}</span>
                </p>
                {verdict?.note && <p className="note">{verdict.note}</p>}
                {verdict?.evidence.map((quote) => <blockquote key={quote}>{quote}</blockquote>)}
                {verdict && status === "partial" && !verdict.evidenceVerified && (
                  <p className="warning">The AI's quote wasn't found in the resume, so this was marked down. Check it yourself.</p>
                )}
              </div>
            </li>
          );
        })}
      </ul>
    </section>
  );
}

function ResumeText({ id }: { id: string }) {
  const [text, setText] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    api
      .getCandidate(id)
      .then((c) => current && setText(c.resumeText))
      .catch((e: unknown) => current && setText(errorText(e)));
    return () => {
      current = false;
    };
  }, [id]);

  return <pre className="resume-text">{text ?? "Loading…"}</pre>;
}
