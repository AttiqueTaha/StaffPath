import { useEffect, useState } from "react";
import { api } from "../api/client";
import { date, dateTime, money, nameOf, SENIORITY_LABEL, WORK_MODE_LABEL } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { JobBudget, JobEvent, JobListItem } from "../types";

export function JobDetailsTab({ hiring, item }: { hiring: Hiring; item: JobListItem }) {
  const [budget, setBudget] = useState<JobBudget | null>(null);
  const [history, setHistory] = useState<JobEvent[]>([]);
  const { job, hiringManager } = item;
  const { lists, version } = hiring;

  useEffect(() => {
    let current = true;
    Promise.all([api.getBudget(job.id), api.getJobHistory(job.id)]).then(
      ([b, h]) => {
        if (!current) return;
        setBudget(b);
        setHistory(h);
      },
      () => {},
    );
    return () => {
      current = false;
    };
  }, [job.id, version]);

  const facts: [string, string | null][] = [
    ["Category", nameOf(lists.categories, job.categoryId) ?? "Any"],
    ["Seniority", job.seniority && SENIORITY_LABEL[job.seniority]],
    ["Department", nameOf(lists.departments, job.departmentId)],
    ["Job type", nameOf(lists.jobTypes, job.jobTypeId)],
    ["Hours", job.hours],
    ["Location", [job.location, WORK_MODE_LABEL[job.workMode]].filter(Boolean).join(", ")],
    ["Openings", String(job.openings)],
    ["Closing date", job.closingDate && date(job.closingDate)],
    ["Hiring manager", hiringManager],
    ["Maximum budget", budget && `${money(budget)} (hiring team only)`],
  ];

  return (
    <div className="columns job-details">
      <section>
        <h2>Details</h2>
        <dl>
          {facts.map(([label, value]) => (
            <div key={label}>
              <dt>{label}</dt>
              <dd>{value || <span className="muted">Not set</span>}</dd>
            </div>
          ))}
        </dl>
        <h2>History</h2>
        <ul className="lines">
          {history.map((e) => (
            <li key={e.at + e.text}>
              <span>
                {e.text}
                {e.userName && <span className="muted"> by {e.userName}</span>}
              </span>
              <span className="muted">{dateTime(e.at)}</span>
            </li>
          ))}
          {history.length === 0 && <li className="muted">No changes recorded yet.</li>}
        </ul>
      </section>
      <section>
        <h2>Description</h2>
        <p className="description">{job.description}</p>
      </section>
    </div>
  );
}
