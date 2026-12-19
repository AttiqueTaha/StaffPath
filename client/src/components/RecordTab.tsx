import { useEffect, useState } from "react";
import { api } from "../api/client";
import { canManageHiring, date, dateTime } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { Candidate, HiringRecord, Interview, User } from "../types";
import { FeedbackForm } from "./FeedbackForm";
import { Icon } from "./Icon";

// Interviews, notes and stage changes for one person, across all jobs.
export function RecordTab({ candidate, hiring, user }: { candidate: Candidate; hiring: Hiring; user: User }) {
  const [record, setRecord] = useState<HiringRecord | null>(null);
  const [interviewers, setInterviewers] = useState<{ id: string; name: string }[]>([]);
  const [editing, setEditing] = useState<string | null>(null);
  const { job, version } = hiring;

  useEffect(() => {
    let current = true;
    Promise.all([api.getRecord(candidate.id), api.listInterviewers()]).then(
      ([r, people]) => {
        if (!current) return;
        setRecord(r);
        setInterviewers(people);
      },
      () => {},
    );
    return () => {
      current = false;
    };
  }, [candidate.id, version]);

  if (!record) return <p className="muted">Loading…</p>;

  const interview = (i: Interview) => (
    <li key={i.id}>
      <p className="requirement">
        <strong>{dateTime(i.startsAt)}</strong>
        <button
          type="button"
          className="icon-button"
          aria-label={`Delete interview on ${dateTime(i.startsAt)}`}
          title="Delete interview"
          onClick={() => {
            if (window.confirm("Delete this interview and its feedback?")) void hiring.change(() => api.deleteInterview(i.id));
          }}
        >
          <Icon name="trash" />
        </button>
      </p>
      <p className="note">
        {i.jobTitle}
        {i.interviewerName && `, with ${i.interviewerName}`}
        {i.rating && `, rated ${i.rating} of 5`}
      </p>
      {editing === i.id ? (
        <FeedbackForm
          feedback={i.feedback}
          rating={i.rating}
          onSave={(feedback, rating) => void hiring.change(() => api.updateInterview(i.id, { ...i, feedback, rating })).then((ok) => ok && setEditing(null))}
        />
      ) : (
        <>
          {i.feedback && <p className="feedback">{i.feedback}</p>}
          <button type="button" className="text-button" onClick={() => setEditing(i.id)}>
            {i.feedback ? "Edit feedback" : "Add feedback"}
          </button>
        </>
      )}
    </li>
  );

  return (
    <div className="record">
      <h3>Interviews</h3>
      {record.interviews.length > 0 && <ul className="entries">{record.interviews.map(interview)}</ul>}
      {job ? (
        <form
          className="stacked plan"
          onSubmit={(e) => {
            e.preventDefault();
            const form = e.currentTarget;
            const d = Object.fromEntries(new FormData(form)) as Record<string, string>;
            void hiring
              .change(() => api.addInterview(job.id, { candidateId: candidate.id, startsAt: d.startsAt, interviewerId: d.interviewer || null, feedback: "", rating: null }))
              .then((ok) => ok && form.reset());
          }}
        >
          <label>
            Date and time
            <input name="startsAt" type="datetime-local" required />
          </label>
          <label>
            Interviewer
            <select name="interviewer">
              <option value="">Not decided</option>
              {interviewers.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.name}
                </option>
              ))}
            </select>
          </label>
          <button type="submit" className="outline">
            Plan interview for {job.title}
          </button>
        </form>
      ) : (
        <p className="muted">Open a job to plan an interview.</p>
      )}

      <h3>Notes and history</h3>
      <form
        className="stacked"
        onSubmit={(e) => {
          e.preventDefault();
          const form = e.currentTarget;
          void hiring.change(() => api.addNote(candidate.id, String(new FormData(form).get("text")))).then((ok) => ok && form.reset());
        }}
      >
        <textarea name="text" rows={2} aria-label="New note" placeholder="Add a note for the hiring team" maxLength={4000} required />
        <button type="submit" className="outline">
          Add note
        </button>
      </form>
      <ul className="entries">
        {record.timeline.map((t) => (
          <li key={t.id}>
            <p className={t.isNote ? "feedback" : undefined}>{t.text}</p>
            <p className="note">
              {[t.jobTitle, t.authorName, date(t.at)].filter(Boolean).join(", ")}
              {t.isNote && (canManageHiring(user.roles) || t.authorId === user.id) && (
                <button type="button" className="text-button" onClick={() => void hiring.change(() => api.deleteNote(t.id))}>
                  Delete
                </button>
              )}
            </p>
          </li>
        ))}
      </ul>
    </div>
  );
}
