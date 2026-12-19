import { canManageHiring } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Role } from "../types";
import { Icon } from "./Icon";

export function JobPanel({ hiring, role, onOpenJob }: { hiring: Hiring; role: Role; onOpenJob: () => void }) {
  const { jobs, job, draft, setDraft, categories, candidates, busy } = hiring;
  const working = busy !== null;

  const categorySelect = (value: string | null, onChange: (id: string | null) => void) => (
    <select id="job-category" value={value ?? ""} disabled={working} onChange={(e) => onChange(e.target.value || null)}>
      <option value="">All categories</option>
      {categories.map((c) => (
        <option key={c.id} value={c.id}>
          {c.name}
        </option>
      ))}
    </select>
  );

  return (
    <>
      {jobs.length > 0 && (
        <div className="job-picker">
          <label htmlFor="job-select">Job</label>
          <div>
            <select
              id="job-select"
              value={job?.id ?? ""}
              disabled={working}
              onChange={(e) => {
                onOpenJob();
                hiring.openJob(e.target.value || null);
              }}
            >
              {jobs.map((j) => (
                <option key={j.id} value={j.id}>
                  {j.title}
                </option>
              ))}
              <option value="">New job</option>
            </select>
            {job && canManageHiring(role) && (
              <button type="button" className="icon-button" disabled={working} onClick={() => hiring.deleteJob(job)} aria-label="Delete this job" title="Delete this job">
                <Icon name="trash" />
              </button>
            )}
          </div>
        </div>
      )}

      {job ? (
        <>
          <div>
            <label htmlFor="job-category">Candidates from</label>
            {categorySelect(job.categoryId, (id) => void hiring.setJobCategory(id))}
          </div>
          <section>
            <h2>Requirements</h2>
            <p className="hint">Change a priority and scores update right away.</p>
            <ul className="requirements">
              {job.requirements.map((r) => (
                <li key={r.id}>
                  <span>{r.text}</span>
                  <button
                    type="button"
                    className={`priority ${r.priority}`}
                    disabled={working}
                    aria-label={`${r.text}: ${r.priority === "must" ? "must-have, change to nice-to-have" : "nice-to-have, change to must-have"}`}
                    onClick={() =>
                      void hiring.updateRequirements(job.requirements.map((x) => (x.id === r.id ? { ...x, priority: x.priority === "must" ? "nice" : "must" } : x)))
                    }
                  >
                    {r.priority === "must" ? "Must" : "Nice"}
                  </button>
                  <button
                    type="button"
                    className="icon-button"
                    disabled={working || job.requirements.length === 1}
                    aria-label={`Remove requirement: ${r.text}`}
                    title="Remove requirement"
                    onClick={() => void hiring.updateRequirements(job.requirements.filter((x) => x.id !== r.id))}
                  >
                    <Icon name="close" />
                  </button>
                </li>
              ))}
            </ul>
          </section>
        </>
      ) : (
        <form
          onSubmit={(e) => {
            e.preventDefault();
            void hiring.createJob();
          }}
        >
          <label htmlFor="job-title">Job title</label>
          <input id="job-title" value={draft.title} maxLength={120} required placeholder="Senior Backend Engineer" onChange={(e) => setDraft({ ...draft, title: e.target.value })} />
          <label htmlFor="job-description">Job description</label>
          <textarea
            id="job-description"
            rows={10}
            value={draft.description}
            maxLength={20000}
            minLength={40}
            required
            placeholder="Paste the full job description, including required and preferred skills."
            onChange={(e) => setDraft({ ...draft, description: e.target.value })}
          />
          <label htmlFor="job-category">Candidates from</label>
          {categorySelect(draft.categoryId, (categoryId) => setDraft({ ...draft, categoryId }))}
          <button type="submit" className="primary" disabled={working || candidates.length === 0}>
            Find top candidates
          </button>
          {candidates.length === 0 && !working && <p className="hint">Add resumes on the Candidates page first.</p>}
        </form>
      )}
    </>
  );
}
