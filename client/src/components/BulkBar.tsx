import { api } from "../api/client";
import { downloadCsv } from "../csv";
import { canManageHiring, canMove, date, nameOf, SENIORITY_LABEL, sourceText, STAGE_LABEL, STAGES } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { JobCandidate, Role, Seniority, Stage } from "../types";

interface Props {
  hiring: Hiring;
  roles: Role[];
  ids: string[];
  onDone: () => void;
  exportName: string;
  // On a job: the selected people as they are there. Left out in the library, which offers to add them to one.
  onJob?: { id: string; people: JobCandidate[]; move: (ids: string[], stage: Stage) => void };
}

// Appears when people are selected. The menus are selects that go back to their label after use.
export function BulkBar({ hiring, roles, ids, onDone, exportName, onJob }: Props) {
  if (ids.length === 0) return null;
  const { lists, jobs, candidates, busy } = hiring;
  const openJobs = jobs.filter((j) => j.acceptsPeople && j.job.id !== onJob?.id);

  const apply = async (work: () => Promise<unknown>) => {
    if (await hiring.change(work)) onDone();
  };

  function exportCsv() {
    const header = ["Name", "Email", "Job title", "Category", "Seniority", "Years", "Location", "Skills", "Status", "Added", "Referred by"];
    downloadCsv(exportName, [
      onJob ? [...header, "Source", "Stage", "Score", "Rejected because"] : header,
      ...ids.flatMap((id) => {
        const c = candidates.find((x) => x.id === id);
        if (!c) return [];
        const r = onJob?.people.find((x) => x.candidate.id === id);
        return [
          [
            c.profile.name, c.email, c.profile.headline, nameOf(lists.categories, c.categoryId),
            c.seniority && SENIORITY_LABEL[c.seniority],
            c.profile.yearsExperience, c.profile.location, c.profile.skills.join(", "), c.isActive ? "Active" : "Inactive",
            date(c.uploadedAt), c.referredBy, ...(r ? [sourceText(r.application), r.application && STAGE_LABEL[r.application.stage], r.score, r.application?.rejectReason ?? null] : []),
          ],
        ];
      }),
    ]);
  }

  return (
    <div className="bulk" role="group" aria-label="Actions for selected people">
      <strong>{ids.length} selected</strong>
      {onJob && (
        <select
          aria-label="Move selected to stage"
          value=""
          disabled={busy !== null}
          onChange={(e) => {
            onJob.move(ids, e.target.value as Stage);
            onDone();
          }}
        >
          <option value="">Move to…</option>
          {STAGES.map((s) => (
            <option key={s} value={s} disabled={onJob.people.some((p) => !canMove(roles, p.application?.stage ?? "new", s))}>
              {STAGE_LABEL[s]}
            </option>
          ))}
        </select>
      )}
      {openJobs.length > 0 && (
        <select
          aria-label="Add selected to a job"
          value=""
          disabled={busy !== null}
          onChange={(e) => void hiring.addToJob(e.target.value, ids).then((ok) => ok && onDone())}
        >
          <option value="">{onJob ? "Also add to…" : "Add to job…"}</option>
          {openJobs.map(({ job }) => (
            <option key={job.id} value={job.id}>
              {job.title}
            </option>
          ))}
        </select>
      )}
      <select aria-label="Set category of selected" value="" disabled={busy !== null} onChange={(e) => void apply(() => api.setCategory(ids, e.target.value === "none" ? null : e.target.value))}>
        <option value="">Set category…</option>
        {lists.categories.map((c) => (
          <option key={c.id} value={c.id}>
            {c.name}
          </option>
        ))}
        <option value="none">No category</option>
      </select>
      <select aria-label="Set seniority of selected" value="" disabled={busy !== null} onChange={(e) => void apply(() => api.setSeniority(ids, e.target.value as Seniority))}>
        <option value="">Set seniority…</option>
        {Object.entries(SENIORITY_LABEL).map(([value, label]) => (
          <option key={value} value={value}>
            {label}
          </option>
        ))}
      </select>
      {!onJob && lists.categories.length > 0 && (
        <button
          type="button"
          disabled={busy !== null}
          title="The AI reads each resume, without name and contact details, and suggests a category and seniority"
          onClick={() => {
            const set = candidates.filter((c) => ids.includes(c.id) && c.categoryId).length;
            if (set > 0 && !window.confirm(`Sort ${ids.length} with AI? This can replace the category and seniority they have now.`)) return;
            void hiring.sort(ids).then(onDone);
          }}
        >
          Sort with AI
        </button>
      )}
      {onJob && (
        <button type="button" disabled={busy !== null} title="Back to the library. Only for people at the New stage" onClick={() => void hiring.removeFromJob(onJob.id, ids).then(onDone)}>
          Take off this job
        </button>
      )}
      <button type="button" disabled={busy !== null} onClick={() => void apply(() => api.setActive(ids, true))}>
        Mark active
      </button>
      <button type="button" disabled={busy !== null} onClick={() => void apply(() => api.setActive(ids, false))}>
        Mark inactive
      </button>
      <button type="button" onClick={exportCsv}>
        Export to Excel
      </button>
      {canManageHiring(roles) && (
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
