import { useEffect, useRef, useState } from "react";
import { api } from "../api/client";
import { Evidence } from "../components/Evidence";
import { FeedbackForm } from "../components/FeedbackForm";
import { date, dateTime, errorText, STAGE_LABEL, years } from "../format";
import type { Interview, MyInterview, Referral } from "../types";

export function MyWorkPage() {
  const [interviews, setInterviews] = useState<Interview[]>([]);
  const [referrals, setReferrals] = useState<Referral[]>([]);
  const [open, setOpen] = useState<MyInterview | null>(null);
  const [message, setMessage] = useState<{ text: string; isError: boolean } | null>(null);
  const [busy, setBusy] = useState(false);
  const fileInput = useRef<HTMLInputElement>(null);

  const fail = (e: unknown) => setMessage({ text: errorText(e), isError: true });

  const load = () =>
    Promise.all([api.listMyInterviews(), api.listMyReferrals()]).then(([i, r]) => {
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
            <p className="muted">Know someone good? Ask them first, then upload their resume as a PDF. You can follow which stage they reach.</p>
            <button type="button" className="primary" disabled={busy} onClick={() => fileInput.current?.click()}>
              {busy ? "Uploading…" : "Refer someone"}
            </button>
            <input
              ref={fileInput}
              type="file"
              accept="application/pdf,.pdf"
              hidden
              aria-label="Upload a referral's resume"
              onChange={(e) => {
                const file = e.target.files?.[0];
                e.target.value = "";
                if (file) void run(() => api.refer(file), "Thank you. The hiring team can now see this resume.");
              }}
            />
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
