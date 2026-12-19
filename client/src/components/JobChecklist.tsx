import { count, GROUP_LABEL } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { CandidateGroup, Job } from "../types";
import { Icon } from "./Icon";

const GROUPS = Object.keys(GROUP_LABEL) as CandidateGroup[];

// Beside an open job: who is ranked, and what they are checked against.
export function JobChecklist({ hiring, job }: { hiring: Hiring; job: Job }) {
  const working = hiring.busy !== null;
  const inJob = new Set(hiring.ranking?.results.filter((r) => r.application).map((r) => r.candidate.id));
  const available = hiring.candidates.filter((c) => c.isActive && !inJob.has(c.id));
  const inCategory = (id: string) => available.filter((c) => c.categoryId === id).length;
  const chosen = job.rankedCategoryIds;
  const choices = hiring.lists.categories.filter((c) => chosen.includes(c.id) || inCategory(c.id) > 0);
  const groupHint: Record<CandidateGroup, string> = {
    applicants: "Resumes uploaded to this job, or added to it",
    referrals: "People referred by employees",
    library: `Active people who haven't applied: ${count(chosen.reduce((n, id) => n + inCategory(id), 0), "person", "people")} in the chosen categories`,
  };

  return (
    <>
      <a className="back" href="#jobs">
        All jobs
      </a>
      <fieldset className="groups" disabled={working}>
        <legend>Who is ranked</legend>
        {GROUPS.map((g) => {
          const on = job.rankedGroups.includes(g);
          return (
            <label key={g}>
              <input
                type="checkbox"
                checked={on}
                disabled={on && job.rankedGroups.length === 1}
                onChange={() => void hiring.setRankedGroups(on ? job.rankedGroups.filter((x) => x !== g) : [...job.rankedGroups, g])}
              />
              <span>
                {GROUP_LABEL[g]}
                <small>{groupHint[g]}</small>
              </span>
            </label>
          );
        })}
        {job.rankedGroups.includes("library") && (
          <div className="library-categories" role="group" aria-label="Library categories">
            {chosen.length === 0 && <p className="hint">Choose at least one category.</p>}
            {choices.map((c) => {
              const on = chosen.includes(c.id);
              return (
                <label key={c.id}>
                  <input
                    type="checkbox"
                    checked={on}
                    disabled={on && chosen.length === 1}
                    onChange={() => void hiring.setRankedGroups(job.rankedGroups, on ? chosen.filter((x) => x !== c.id) : [...chosen, c.id])}
                  />
                  <span>{c.name}</span>
                  <span className="count">{inCategory(c.id)}</span>
                </label>
              );
            })}
          </div>
        )}
      </fieldset>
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
        <button type="button" className="quiet" disabled={working} onClick={hiring.rebuildRequirements}>
          Read again from the description
        </button>
      </section>
    </>
  );
}
