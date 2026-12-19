import { useEffect, useState } from "react";
import { api } from "../api/client";
import { addedOn, errorText, SENIORITY_LABEL, sourceText, years } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Candidate, JobCandidate, Seniority, Stage, User } from "../types";
import { Evidence } from "./Evidence";
import { Icon } from "./Icon";
import { ListSelect } from "./ListSelect";
import { RecordTab } from "./RecordTab";
import { StageSelect } from "./StageSelect";

interface Props {
  candidate: Candidate;
  inJob: JobCandidate | null;
  hiring: Hiring;
  user: User;
  onMove: (jobId: string, ids: string[], stage: Stage) => void;
  onClose: () => void;
}

type Tab = "match" | "record" | "resume";

// Rendered with key={candidate.id}, so its state starts fresh for each person.
export function CandidatePanel({ candidate, inJob, hiring, user, onMove, onClose }: Props) {
  const [tab, setTab] = useState<Tab>("match");
  const [addedTo, setAddedTo] = useState<string | null>(null);
  const { profile } = candidate;
  const { job, lists } = hiring;
  const application = inJob?.application ?? null;
  const otherJobs = hiring.jobs.filter((j) => j.acceptsPeople && j.job.id !== job?.id);
  const checked = inJob !== null && inJob.score !== null;

  const tabs: [Tab, string][] = [["match", checked ? "Evidence" : "Profile"], ["record", "Activity"], ["resume", "Resume"]];

  return (
    <aside className="candidate-panel" aria-label={`Details for ${profile.name}`}>
      <button type="button" className="icon-button close" onClick={onClose} aria-label="Close details">
        <Icon name="close" />
      </button>

      <h2>{profile.name}</h2>
      <p className="headline">{profile.headline}</p>
      <p className="facts">{[years(profile.yearsExperience), profile.location].filter(Boolean).join(", ")}</p>
      {candidate.email && (
        <p className="facts">
          <a href={`mailto:${encodeURIComponent(candidate.email)}`}>{candidate.email}</a>
        </p>
      )}
      <p className="facts">
        {candidate.fileName}, {addedOn(candidate)}
        {candidate.referredBy && `, referred by ${candidate.referredBy}`}
      </p>
      {candidate.isScan && <p className="warning">This resume is a scan, so AI read its text and may have misread words. Check the original file.</p>}

      <div className="settings">
        <label>
          Category
          <ListSelect items={lists.categories} value={candidate.categoryId} none="None" onChange={(id) => void hiring.change(() => api.setCategory([candidate.id], id))} />
        </label>
        <label>
          Seniority
          <select value={candidate.seniority ?? ""} onChange={(e) => void hiring.change(() => api.setSeniority([candidate.id], (e.target.value || null) as Seniority | null))}>
            <option value="">Not set</option>
            {Object.entries(SENIORITY_LABEL).map(([value, label]) => (
              <option key={value} value={value}>
                {label}
              </option>
            ))}
          </select>
        </label>
        <label>
          Status
          <select value={String(candidate.isActive)} onChange={(e) => void hiring.change(() => api.setActive([candidate.id], e.target.value === "true"))}>
            <option value="true">Active</option>
            <option value="false">Inactive</option>
          </select>
        </label>
      </div>

      {job && (
        <p className="for-job">
          {job.title} <span className="muted">{sourceText(application)}</span>
        </p>
      )}
      {job && (
        <div className="score-line">
          {checked && <strong>{inJob.score}</strong>}
          <span>{checked ? `${inJob.mustHavesMet} of ${inJob.mustHavesTotal} must-haves met` : "Not checked or ranked"}</span>
          <StageSelect name={profile.name} stage={application?.stage ?? null} roles={user.roles} onChange={(s) => onMove(job.id, [candidate.id], s)} />
        </div>
      )}
      {application?.rejectReason && <p className="warning">Rejected: {application.rejectReason}</p>}

      {otherJobs.length > 0 && (
        <label className="other-job">
          {job ? "Better for another job?" : "Add to a job"}
          <select
            value=""
            disabled={hiring.busy !== null}
            onChange={(e) => {
              const target = otherJobs.find((j) => j.job.id === e.target.value)!.job;
              setAddedTo(null);
              void hiring.addToJob(target.id, [candidate.id]).then((ok) => ok && setAddedTo(target.title));
            }}
          >
            <option value="">Choose a job…</option>
            {otherJobs.map(({ job: j }) => (
              <option key={j.id} value={j.id}>
                {j.title}
              </option>
            ))}
          </select>
          <span role="status">{addedTo && `Added to ${addedTo}.`}</span>
        </label>
      )}

      <div className="tabs" role="group" aria-label="Candidate view">
        {tabs.map(([id, label]) => (
          <button key={id} type="button" aria-pressed={tab === id} onClick={() => setTab(id)}>
            {label}
          </button>
        ))}
      </div>

      {tab === "resume" && <ResumeText id={candidate.id} />}
      {tab === "record" && <RecordTab candidate={candidate} hiring={hiring} user={user} />}
      {tab === "match" && (
        <>
          <p>{profile.summary}</p>
          {profile.skills.length > 0 && <p className="skills">{profile.skills.join(", ")}</p>}
          {checked && job && (
            <>
              <Evidence requirements={job.requirements} verdicts={inJob.verdicts} />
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

function ResumeText({ id }: { id: string }) {
  const [text, setText] = useState<string | null>(null);

  useEffect(() => {
    let current = true;
    api
      .getResumeText(id)
      .then((t) => current && setText(t))
      .catch((e: unknown) => current && setText(errorText(e)));
    return () => {
      current = false;
    };
  }, [id]);

  return <pre className="resume-text">{text ?? "Loading…"}</pre>;
}
