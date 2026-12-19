import { Messages } from "../components/Messages";
import { matchesJob } from "../filters";
import type { JobFilters } from "../filters";
import { count, date, JOB_STATUS_LABEL, nameOf, STAGES } from "../format";
import type { Hiring } from "../hooks/useHiring";

export function JobsPage({ hiring, filters, onOpen }: { hiring: Hiring; filters: JobFilters; onOpen: (path: string) => void }) {
  const { jobs, lists, busy } = hiring;
  const shown = jobs.filter((j) => matchesJob(j, filters));

  return (
    <main className="page">
      <header>
        <div>
          <h1>Jobs</h1>
          <p className="subtitle">{shown.length === jobs.length ? count(jobs.length, "job") : `${shown.length} of ${count(jobs.length, "job")}`}</p>
        </div>
        <div className="header-actions">
          {jobs.length === 0 && hiring.candidates.length === 0 && (
            <button type="button" className="outline" disabled={busy !== null} onClick={() => void hiring.loadSamples().then((id) => id && onOpen(id))}>
              Use sample data
            </button>
          )}
          <a className="primary" href="#jobs/new">
            New job
          </a>
        </div>
      </header>

      <Messages hiring={hiring} />

      {jobs.length === 0 && !busy && (
        <ol className="steps">
          <li>
            <strong>Create a job</strong>
            <span>Its description becomes a checklist of must-haves and nice-to-haves.</span>
          </li>
          <li>
            <strong>Upload the resumes you received for it</strong>
            <span>They are checked against the list, with a quote for every match.</span>
          </li>
          <li>
            <strong>Move people through the stages</strong>
            <span>Shortlist, interview and decide.</span>
          </li>
        </ol>
      )}
      {jobs.length > 0 && shown.length === 0 && (
        <div className="empty">
          <p>No job matches these filters.</p>
        </div>
      )}

      {shown.length > 0 && (
        <div className="scroll">
          <table className="people jobs">
            <thead>
              <tr>
                <th scope="col">Job</th>
                <th scope="col">Status</th>
                <th scope="col">Category</th>
                <th scope="col">Hiring manager</th>
                <th scope="col">Closes</th>
                <th scope="col" className="number">New</th>
                <th scope="col" className="number">In process</th>
                <th scope="col" className="number">Hired</th>
              </tr>
            </thead>
            <tbody>
              {shown.map(({ job, acceptsPeople, hiringManager, stages }) => {
                const total = STAGES.slice(1, 4).reduce((sum, s) => sum + (stages[s] ?? 0), 0);
                return (
                  <tr key={job.id}>
                    <td>
                      <a className="person" href={`#jobs/${job.id}`}>
                        <strong>{job.title}</strong>
                        <span>{[nameOf(lists.departments, job.departmentId), nameOf(lists.jobTypes, job.jobTypeId), job.location].filter(Boolean).join(", ")}</span>
                      </a>
                    </td>
                    <td>
                      <span className={`badge ${job.status}`}>{JOB_STATUS_LABEL[job.status]}</span>
                    </td>
                    <td>{nameOf(lists.categories, job.categoryId) ?? <span className="muted">Any</span>}</td>
                    <td>{hiringManager}</td>
                    <td>
                      {job.closingDate && date(job.closingDate)}
                      {job.status === "open" && !acceptsPeople && <span className="reason"> Passed</span>}
                    </td>
                    <td className="number">{stages.new ?? 0}</td>
                    <td className="number">{total}</td>
                    <td className="number">
                      {stages.hired ?? 0} of {job.openings}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      )}
    </main>
  );
}
