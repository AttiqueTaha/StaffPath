import { useEffect, useState } from "react";
import { api } from "../api/client";
import { Messages } from "../components/Messages";
import { count, date, dateTime, errorText, JOB_STATUS_LABEL, STAGE_LABEL, STAGES } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Dashboard, Interview } from "../types";

interface Props {
  hiring: Hiring;
  onOpenJob: (id: string) => void;
  onOpenCandidate: (id: string) => void;
}

export function DashboardPage({ hiring, onOpenJob, onOpenCandidate }: Props) {
  const [data, setData] = useState<Dashboard | null>(null);
  const [error, setError] = useState<string | null>(null);
  const { candidates, version } = hiring;
  const { categories } = hiring.lists;

  useEffect(() => {
    api.getDashboard().then(setData, (e: unknown) => setError(errorText(e)));
  }, [version]);

  const active = candidates.filter((c) => c.isActive);
  const groups = [...categories.map((c) => ({ name: c.name, n: active.filter((p) => p.categoryId === c.id).length })), { name: "No category", n: active.filter((p) => !p.categoryId).length }]
    .filter((g) => g.n > 0)
    .sort((a, b) => b.n - a.n);

  const list = (title: string, interviews: Interview[], empty: string) => (
    <section>
      <h2>{title}</h2>
      {interviews.length === 0 ? (
        <p className="muted">{empty}</p>
      ) : (
        <ul className="lines">
          {interviews.map((i) => (
            <li key={i.id}>
              <button type="button" className="person" onClick={() => onOpenCandidate(i.candidateId)}>
                <strong>{i.candidateName}</strong>
                <span>
                  {i.jobTitle}
                  {i.interviewerName && `, with ${i.interviewerName}`}
                </span>
              </button>
              <span>{dateTime(i.startsAt)}</span>
            </li>
          ))}
        </ul>
      )}
    </section>
  );

  return (
    <main className="page">
      <header>
        <div>
          <h1>Dashboard</h1>
          <p className="subtitle">
            {count(active.length, "active candidate")}, {candidates.length - active.length} inactive, {count(hiring.jobs.filter((j) => j.job.status === "open").length, "open job")}
          </p>
        </div>
      </header>
      <Messages hiring={hiring} />
      {error && <p className="notice error">{error}</p>}

      {data && (
        <>
          {data.waitingReferrals.length > 0 && (
            <section>
              <h2>Referrals waiting for a job</h2>
              <p className="muted">Employees referred them without choosing a job. Open someone and choose a job, or mark them inactive.</p>
              <ul className="lines">
                {data.waitingReferrals.map((r) => (
                  <li key={r.candidateId}>
                    <button type="button" className="person" onClick={() => onOpenCandidate(r.candidateId)}>
                      <strong>{r.name}</strong>
                      <span>Referred by {r.referredBy}</span>
                    </button>
                    <span>{date(r.addedAt)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}
          <section>
            <h2>Jobs</h2>
            {data.jobs.length === 0 ? (
              <p className="muted">
                No open jobs. <a href="#jobs/new">Create one.</a>
              </p>
            ) : (
              <div className="scroll">
                <table className="numbers">
                  <thead>
                    <tr>
                      <th scope="col">Job</th>
                      {STAGES.map((s) => (
                        <th key={s} scope="col">
                          {STAGE_LABEL[s]}
                        </th>
                      ))}
                    </tr>
                  </thead>
                  <tbody>
                    {data.jobs.map((j) => (
                      <tr key={j.jobId}>
                        <th scope="row">
                          <button type="button" className="text-button" onClick={() => onOpenJob(j.jobId)}>
                            {j.title}
                          </button>
                          {j.status !== "open" && <span className={`badge ${j.status}`}>{JOB_STATUS_LABEL[j.status]}</span>}
                        </th>
                        {STAGES.map((s) => (
                          <td key={s} className={j.stages[s] ? undefined : "muted"}>
                            {j.stages[s] ?? 0}
                          </td>
                        ))}
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </section>
          <div className="columns">
            {list("Upcoming interviews", data.upcoming, "No interviews planned. Open a candidate to plan one.")}
            {list("Waiting for feedback", data.awaitingFeedback, "All past interviews have feedback.")}
            <section>
              <h2>Active candidates by category</h2>
              {groups.length === 0 ? (
                <p className="muted">
                  No resumes yet. <a href="#candidates">Add some.</a>
                </p>
              ) : (
                <ul className="lines">
                  {groups.map((g) => (
                    <li key={g.name}>
                      <span>{g.name}</span>
                      <strong>{g.n}</strong>
                    </li>
                  ))}
                </ul>
              )}
            </section>
          </div>
        </>
      )}
    </main>
  );
}
