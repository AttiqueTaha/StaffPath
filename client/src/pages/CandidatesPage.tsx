import { useRef, useState } from "react";
import { BulkBar } from "../components/BulkBar";
import { Icon } from "../components/Icon";
import { Messages } from "../components/Messages";
import { matches } from "../filters";
import type { Filters } from "../filters";
import { count, date, fileNote, years } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Role, Stage } from "../types";

interface Props {
  hiring: Hiring;
  role: Role;
  filters: Filters;
  openId: string | null;
  onSelect: (id: string) => void;
  onMove: (jobId: string, ids: string[], stage: Stage) => void;
  onOpenAssistant: () => void;
}

export function CandidatesPage({ hiring, role, filters, openId, onSelect, onMove, onOpenAssistant }: Props) {
  const [selected, setSelected] = useState<string[]>([]);
  const fileInput = useRef<HTMLInputElement>(null);
  const { candidates, categories, busy } = hiring;

  const shown = candidates.filter((c) => matches(c, filters));
  // Only what is visible can be changed, so a filter never hides someone about to be deleted.
  const ids = selected.filter((id) => shown.some((c) => c.id === id));
  const uncategorized = candidates.filter((c) => !c.categoryId).length;
  const toggle = (id: string) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  return (
    <main className="page">
      <header>
        <div>
          <h1>Candidates</h1>
          <p className="subtitle">{shown.length === candidates.length ? count(candidates.length, "resume") : `${shown.length} of ${count(candidates.length, "resume")}`}</p>
        </div>
        <div className="header-actions">
          {candidates.length === 0 && (
            <button type="button" className="outline" disabled={busy !== null} onClick={hiring.loadSamples}>
              Use sample data
            </button>
          )}
          <button type="button" className="primary" disabled={busy !== null} onClick={() => fileInput.current?.click()}>
            Upload PDFs
          </button>
          <button type="button" className="ask" disabled={candidates.length === 0} onClick={onOpenAssistant}>
            <Icon name="chat" />
            Ask assistant
          </button>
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
              if (files.length > 0) void hiring.upload(files);
            }}
          />
        </div>
      </header>

      <Messages hiring={hiring} />

      {uncategorized > 0 && categories.length > 0 && !busy && (
        <div className="notice">
          <span>{count(uncategorized, "resume")} without a category.</span>
          <button type="button" className="text-button" onClick={hiring.categorize}>
            Suggest categories
          </button>
        </div>
      )}

      {shown.length === 0 && !busy && (
        <div className="empty">
          <p>{candidates.length === 0 ? "Upload PDF resumes to get started, or load the sample data." : "Nobody matches these filters."}</p>
        </div>
      )}

      {shown.length > 0 && (
        <>
          <BulkBar hiring={hiring} role={role} ids={ids} onDone={() => setSelected([])} shortlistFor={(jobId, people) => onMove(jobId, people, "shortlisted")} exportName="Candidates" />
          <table className="people">
            <thead>
              <tr>
                <th scope="col">
                  <label className="check">
                    <input type="checkbox" aria-label="Select all shown" checked={ids.length === shown.length} onChange={(e) => setSelected(e.target.checked ? shown.map((c) => c.id) : [])} />
                  </label>
                </th>
                <th scope="col">Name</th>
                <th scope="col">Category</th>
                <th scope="col">Experience</th>
                <th scope="col">Status</th>
                <th scope="col">Added</th>
              </tr>
            </thead>
            <tbody>
              {shown.map((c) => (
                <tr key={c.id} className={c.id === openId ? "selected" : undefined}>
                  <td>
                    <label className="check">
                      <input type="checkbox" aria-label={`Select ${c.profile.name}`} checked={selected.includes(c.id)} onChange={() => toggle(c.id)} />
                    </label>
                  </td>
                  <td>
                    <button type="button" className="person" onClick={() => onSelect(c.id)} aria-current={c.id === openId}>
                      <strong>{c.profile.name}</strong>
                      <span>{c.profile.headline}</span>
                      {fileNote(c, candidates) && <span>{fileNote(c, candidates)}</span>}
                    </button>
                  </td>
                  <td>{categories.find((x) => x.id === c.categoryId)?.name ?? <span className="muted">None</span>}</td>
                  <td>{years(c.profile.yearsExperience)}</td>
                  <td>{c.isActive ? "Active" : <span className="badge">Inactive</span>}</td>
                  <td>{date(c.uploadedAt)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </main>
  );
}
