import { useEffect, useState } from "react";
import { api } from "../api/client";
import { Evidence } from "../components/Evidence";
import { FeedbackForm } from "../components/FeedbackForm";
import { UploadButton } from "../components/UploadButton";
import { date, dateTime, errorText, STAGE_LABEL, WORK_MODE_LABEL, years } from "../format";
import type { Interview, MyInterview, OpenJob, Referral } from "../types";

export function MyWorkPage() {
  const [interviews, setInterviews] = useState<Interview[]>([]);
  const [referrals, setReferrals] = useState<Referral[]>([]);
  const [open, setOpen] = useState<MyInterview | null>(null);
  const [message, setMessage] = useState<{ text: string; isError: boolean } | null>(null);
  const [busy, setBusy] = useState(false);
  const [jobs, setJobs] = useState<OpenJob[]>([]);
  const [jobId, setJobId] = useState("");
  const job = jobs.find((j) => j.id === jobId);

  const fail = (e: unknown) => setMessage({ text: errorText(e), isError: true });

  const load = () =>
    Promise.all([api.listMyInterviews(), api.listMyReferrals(), api.listOpenJobs()]).then(([i, r, j]) => {
      setJobs(j);
      setInterviews(i);
      setReferrals(r);
    });
  useEffect(() => {
    load().catch(fail);
  }, []);

  async function run(work: () => Promise<void>, done?: string) {
    setBusy(true);
    setMessage(null);
    try {
      await work();
      await load();
      if (done) setMessage({ text: done, isError: false });
    } catch (e) {
      fail(e);
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="page">
      <header>
        <div>
          <h1>{open ? open.candidate.profile.name : "My work"}</h1>
          {open && (
            <p className="subtitle">
              {open.candidate.profile.headline}, {years(open.candidate.profile.yearsExperience).toLowerCase()}. {open.interview.jobTitle}, {dateTime(open.interview.startsAt)}
            </p>
          )}
        </div>
        {open && (
          <button type="button" className="outline" onClick={() => setOpen(null)}>
            Back to my work
          </button>
        )}
      </header>

      {message && (
        <p className={`notice${message.isError ? " error" : " good"}`} role={message.isError ? "alert" : "status"}>
          {message.text}
        </p>
      )}

      {open ? (
        <div className="interview-view">
          <div>
            <h2>Your feedback</h2>
            <FeedbackForm
              key={open.interview.id}
              feedback={open.interview.feedback}
              rating={open.interview.rating}
              busy={busy}
              onSave={(feedback, rating) =>
                void run(async () => {
                  await api.giveFeedback(open.interview.id, feedback, rating);
                  setOpen(null);
                }, "Feedback saved.")
              }
            />
            {open.verdicts.length > 0 && <Evidence requirements={open.requirements} verdicts={open.verdicts} />}
          </div>
          <div>
            <h2>Resume</h2>
            <pre className="resume-text">{open.resumeText}</pre>
          </div>
        </div>
      ) : (
        <div className="columns">
          <section>
            <h2>My interviews</h2>
            {interviews.length === 0 ? (
              <p className="muted">When HR asks you to interview someone, it appears here.</p>
            ) : (
              <ul className="lines">
                {interviews.map((i) => (
                  <li key={i.id}>
                    <button type="button" className="person" onClick={() => void api.getMyInterview(i.id).then(setOpen, fail)}>
                      <strong>{i.candidateName}</strong>
                      <span>
                        {i.jobTitle}, {dateTime(i.startsAt)}
                      </span>
                    </button>
                    <span>{i.rating ? `Rated ${i.rating} of 5` : "Feedback needed"}</span>
                  </li>
                ))}
              </ul>
            )}
          </section>
          <section>
            <h2>People I referred</h2>
            <p className="muted">Know someone good? Ask them first, then choose a job and upload their resume as a PDF. You can follow which stage they reach.</p>
            {jobs.length === 0 ? (
              <p>There are no open jobs right now.</p>
            ) : (
              <div className="stacked">
                <label>
                  For which job?
                  <select value={job?.id ?? ""} disabled={busy} onChange={(e) => setJobId(e.target.value)}>
                    <option value="">Choose a job</option>
                    {jobs.map((j) => (
                      <option key={j.id} value={j.id}>
                        {j.title}
                      </option>
                    ))}
                  </select>
                </label>
                {job && (
                  <details>
                    <summary>{[job.department, job.jobType, job.location, WORK_MODE_LABEL[job.workMode]].filter(Boolean).join(", ")}. Read the description</summary>
                    <p className="description">{job.description}</p>
                  </details>
                )}
                <UploadButton
                  label={busy ? "Uploading…" : "Upload their resume"}
                  disabled={busy || !job}
                  onFiles={([file]) => void run(() => api.refer(job!.id, file), "Thank you. The hiring team can now see this resume.")}
                />
              </div>
            )}
            <ul className="lines">
              {referrals.map((r) => (
                <li key={r.fileName + r.addedAt}>
                  <div className="person">
                    <strong>{r.candidateName}</strong>
                    <span>Referred {date(r.addedAt)}</span>
                  </div>
                  <span>{r.stages.length === 0 ? "Received" : r.stages.map((s) => `${s.jobTitle}: ${STAGE_LABEL[s.stage]}`).join(", ")}</span>
                </li>
              ))}
            </ul>
          </section>
        </div>
      )}
    </main>
  );
}
