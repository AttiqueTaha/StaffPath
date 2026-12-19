import { api } from "../api/client";
import { downloadCsv } from "../csv";
import { canManageHiring, canMove, date, STAGE_LABEL, STAGES } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Role, Stage } from "../types";

interface Props {
  hiring: Hiring;
  role: Role;
  ids: string[];
  onDone: () => void;
  exportName: string;
  // On a job: move to any stage. In the library: shortlist for a chosen job.
  move?: (ids: string[], stage: Stage) => void;
  stages?: Stage[];
  shortlistFor?: (jobId: string, ids: string[]) => void;
}

// Appears when people are selected. The menus are selects that go back to their label after use.
export function BulkBar({ hiring, role, ids, onDone, exportName, move, stages = [], shortlistFor }: Props) {
  if (ids.length === 0) return null;
  const { categories, jobs, candidates, busy } = hiring;

  const apply = async (work: () => Promise<unknown>) => {
    if (await hiring.change(work)) onDone();
  };

  function exportCsv() {
    const header = ["Name", "Email", "Job title", "Category", "Years", "Location", "Skills", "Status", "Added", "Referred by"];
    const onJob = move !== undefined;
    const results = hiring.ranking?.results ?? [];
    downloadCsv(exportName, [
      onJob ? [...header, "Stage", "Score", "Rejected because"] : header,
      ...ids.flatMap((id) => {
        const c = candidates.find((x) => x.id === id);
        if (!c) return [];
        const r = results.find((x) => x.candidate.id === id);
        return [
          [
            c.profile.name, c.email, c.profile.headline, categories.find((x) => x.id === c.categoryId)?.name ?? null,
            c.profile.yearsExperience, c.profile.location, c.profile.skills.join(", "), c.isActive ? "Active" : "Inactive",
            date(c.uploadedAt), c.referredBy, ...(onJob && r ? [STAGE_LABEL[r.stage], r.score, r.rejectReason] : []),
          ],
        ];
      }),
    ]);
  }

  return (
    <div className="bulk" role="group" aria-label="Actions for selected people">
      <strong>{ids.length} selected</strong>
      {move && (
        <select
          aria-label="Move selected to stage"
          value=""
          disabled={busy !== null}
          onChange={(e) => {
            move(ids, e.target.value as Stage);
            onDone();
          }}
        >
          <option value="">Move to…</option>
          {STAGES.map((s) => (
            <option key={s} value={s} disabled={stages.some((from) => !canMove(role, from, s))}>
              {STAGE_LABEL[s]}
            </option>
          ))}
        </select>
      )}
      {shortlistFor && jobs.length > 0 && (
        <select
          aria-label="Shortlist selected for a job"
          value=""
          disabled={busy !== null}
          onChange={(e) => {
            shortlistFor(e.target.value, ids);
            onDone();
          }}
        >
          <option value="">Shortlist for…</option>
          {jobs.map((j) => (
            <option key={j.id} value={j.id}>
              {j.title}
            </option>
          ))}
        </select>
      )}
      <select aria-label="Set category of selected" value="" disabled={busy !== null} onChange={(e) => void apply(() => api.setCategory(ids, e.target.value === "none" ? null : e.target.value))}>
        <option value="">Set category…</option>
        {categories.map((c) => (
          <option key={c.id} value={c.id}>
            {c.name}
          </option>
        ))}
        <option value="none">No category</option>
      </select>
      <button type="button" disabled={busy !== null} onClick={() => void apply(() => api.setActive(ids, true))}>
        Mark active
      </button>
      <button type="button" disabled={busy !== null} onClick={() => void apply(() => api.setActive(ids, false))}>
        Mark inactive
      </button>
      <button type="button" onClick={exportCsv}>
        Export to Excel
      </button>
      {canManageHiring(role) && (
        <button type="button" className="danger" disabled={busy !== null} onClick={() => void hiring.deleteCandidates(ids).then((ok) => ok && onDone())}>
          Delete
        </button>
      )}
      <button type="button" className="clear" onClick={onDone}>
        Clear
      </button>
    </div>
  );
}
