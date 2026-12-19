import { useState } from "react";
import { BulkBar } from "../components/BulkBar";
import { Icon } from "../components/Icon";
import { Messages } from "../components/Messages";
import { UploadButton } from "../components/UploadButton";
import { matches } from "../filters";
import type { Filters } from "../filters";
import { count, date, fileNote, nameOf, SENIORITY_LABEL, years } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Role } from "../types";

interface Props {
  hiring: Hiring;
  roles: Role[];
  filters: Filters;
  openId: string | null;
  onSelect: (id: string) => void;
  onOpenAssistant: () => void;
}

export function CandidatesPage({ hiring, roles, filters, openId, onSelect, onOpenAssistant }: Props) {
  const [selected, setSelected] = useState<string[]>([]);
  const { candidates, lists, busy } = hiring;

  const shown = candidates.filter((c) => matches(c, filters));
  // Only what is visible can be changed, so a filter never hides someone about to be deleted.
  const ids = selected.filter((id) => shown.some((c) => c.id === id));
  const uncategorized = candidates.filter((c) => !c.categoryId).map((c) => c.id);
  const toggle = (id: string) => setSelected((s) => (s.includes(id) ? s.filter((x) => x !== id) : [...s, id]));

  return (
    <main className="page">
      <header>
        <div>
          <h1>Candidates</h1>
          <p className="subtitle">{shown.length === candidates.length ? count(candidates.length, "resume") : `${shown.length} of ${count(candidates.length, "resume")}`}</p>
        </div>
        <div className="header-actions">
          <UploadButton label="Upload to library" multiple disabled={busy !== null} onFiles={(files) => void hiring.upload(files, null)} />
          <button type="button" className="ask" disabled={candidates.length === 0} onClick={onOpenAssistant}>
            <Icon name="chat" />
            Ask assistant
          </button>
        </div>
      </header>

      <Messages hiring={hiring} />

      {uncategorized.length > 0 && lists.categories.length > 0 && !busy && (
        <div className="notice">
          <span>{count(uncategorized.length, "resume")} without a category.</span>
          <button type="button" className="text-button" onClick={() => void hiring.sort(uncategorized)}>
            Suggest categories
          </button>
        </div>
      )}

      {shown.length === 0 && !busy && (
        <div className="empty">
          <p>{candidates.length === 0 ? "No resumes yet. Upload them to a job, or to the library for later." : "Nobody matches these filters."}</p>
        </div>
      )}

      {shown.length > 0 && (
        <>
          <BulkBar hiring={hiring} roles={roles} ids={ids} onDone={() => setSelected([])} exportName="Candidates" />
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
                <th scope="col">Seniority</th>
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
                      {c.referredBy && <span className="referred">Referred by {c.referredBy}</span>}
                      {fileNote(c, candidates) && <span>{fileNote(c, candidates)}</span>}
                    </button>
                  </td>
                  <td>{nameOf(lists.categories, c.categoryId) ?? <span className="muted">None</span>}</td>
                  <td>{c.seniority ? SENIORITY_LABEL[c.seniority] : ""}</td>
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
