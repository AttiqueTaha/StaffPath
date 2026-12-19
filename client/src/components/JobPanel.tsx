import { useRef } from "react";
import { count, fileNote } from "../format";
import type { Candidate, Job, Requirement } from "../types";
import { Icon } from "./Icon";

interface Props {
  jobs: Job[];
  job: Job | null;
  draft: { title: string; description: string };
  candidates: Candidate[];
  busy: string | null;
  onDraft: (draft: { title: string; description: string }) => void;
  onOpenJob: (id: string | null) => void;
  onDeleteJob: (job: Job) => void;
  onFind: () => void;
  onRequirements: (requirements: Requirement[]) => void;
  onUpload: (files: File[]) => void;
  onLoadSamples: () => void;
  onSelectCandidate: (id: string) => void;
  onDeleteCandidate: (candidate: Candidate) => void;
}

export function JobPanel(p: Props) {
  const fileInput = useRef<HTMLInputElement>(null);
  const working = p.busy !== null;

  return (
    <aside className="job-panel">
      <div className="brand">
        <img src="/favicon.svg" alt="" width="30" height="30" />
        <span>TalentMatch</span>
      </div>

      {p.jobs.length > 0 && (
        <div className="job-picker">
          <label htmlFor="job-select">Job</label>
          <div>
            <select
              id="job-select"
              value={p.job?.id ?? ""}
              disabled={working}
              onChange={(e) => p.onOpenJob(e.target.value || null)}
            >
              {p.jobs.map((j) => (
                <option key={j.id} value={j.id}>
                  {j.title}
                </option>
              ))}
              <option value="">New job</option>
            </select>
            {p.job && (
              <button type="button" className="icon-button" disabled={working} onClick={() => p.onDeleteJob(p.job!)} aria-label="Delete this job" title="Delete this job">
                <Icon name="trash" />
              </button>
            )}
          </div>
        </div>
      )}

      {p.job ? (
        <section>
          <h2>Requirements</h2>
          <p className="hint">Change a priority and scores update right away.</p>
          <ul className="requirements">
            {p.job.requirements.map((r) => (
              <li key={r.id}>
                <span>{r.text}</span>
                <button
                  type="button"
                  className={`priority ${r.priority}`}
                  disabled={working}
                  aria-label={`${r.text}: ${r.priority === "must" ? "must-have, change to nice-to-have" : "nice-to-have, change to must-have"}`}
                  onClick={() =>
                    p.onRequirements(
                      p.job!.requirements.map((x) => (x.id === r.id ? { ...x, priority: x.priority === "must" ? "nice" : "must" } : x)),
                    )
                  }
                >
                  {r.priority === "must" ? "Must" : "Nice"}
                </button>
                <button
                  type="button"
                  className="icon-button"
                  disabled={working || p.job!.requirements.length === 1}
                  aria-label={`Remove requirement: ${r.text}`}
                  title="Remove requirement"
                  onClick={() => p.onRequirements(p.job!.requirements.filter((x) => x.id !== r.id))}
                >
                  <Icon name="close" />
                </button>
              </li>
            ))}
          </ul>
        </section>
      ) : (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            p.onFind();
          }}
        >
          <label htmlFor="job-title">Job title</label>
          <input
            id="job-title"
            value={p.draft.title}
            maxLength={120}
            required
            placeholder="Senior Backend Engineer"
            onChange={(e) => p.onDraft({ ...p.draft, title: e.target.value })}
          />
          <label htmlFor="job-description">Job description</label>
          <textarea
            id="job-description"
            rows={11}
            value={p.draft.description}
            maxLength={20000}
            minLength={40}
            required
            placeholder="Paste the full job description, including required and preferred skills."
            onChange={(e) => p.onDraft({ ...p.draft, description: e.target.value })}
          />
          <button type="submit" className="primary" disabled={working || p.candidates.length === 0}>
            Find top candidates
          </button>
          {p.candidates.length === 0 && <p className="hint">Add resumes below first.</p>}
        </form>
      )}

      <section>
        <h2>Resumes{p.candidates.length > 0 && <span className="count">{p.candidates.length}</span>}</h2>
        <div className="resume-actions">
          <button type="button" className="secondary" disabled={working} onClick={() => fileInput.current?.click()}>
            Upload PDFs
          </button>
          {p.candidates.length === 0 && (
            <button type="button" className="secondary" disabled={working} onClick={p.onLoadSamples}>
              Use sample data
            </button>
          )}
          <input
            ref={fileInput}
            type="file"
            accept="application/pdf,.pdf"
            multiple
            hidden
            aria-label="Upload resume PDFs"
            onChange={(e) => {
              const files = [...(e.target.files ?? [])];
              e.target.value = "";
              if (files.length > 0) p.onUpload(files);
            }}
          />
        </div>
        {p.candidates.length > 0 && (
          <ul className="resumes" aria-label={count(p.candidates.length, "resume")}>
            {p.candidates.map((c) => (
              <li key={c.id}>
                <button type="button" className="resume" onClick={() => p.onSelectCandidate(c.id)}>
                  <strong>{c.profile.name}</strong>
                  <span>{c.profile.headline}</span>
                  {fileNote(c, p.candidates) && <span>{fileNote(c, p.candidates)}</span>}
                </button>
                <button type="button" className="icon-button" disabled={working} onClick={() => p.onDeleteCandidate(c)} aria-label={`Delete ${c.profile.name}`} title="Delete resume">
                  <Icon name="trash" />
                </button>
              </li>
            ))}
          </ul>
        )}
      </section>
    </aside>
  );
}
