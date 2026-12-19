import { useEffect, useRef, useState } from "react";

const REASONS = ["Skills don't match the role", "Not enough experience", "Position filled", "Salary expectations", "Withdrew their application", "Other"];

export function RejectDialog({ people, onReject, onCancel }: { people: number; onReject: (reason: string) => void; onCancel: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [reason, setReason] = useState(REASONS[0]);
  const [other, setOther] = useState("");

  useEffect(() => {
    dialog.current?.showModal();
  }, []);

  return (
    <dialog ref={dialog} onClose={onCancel} aria-labelledby="reject-title">
      <form
        className="stacked"
        onSubmit={(e) => {
          e.preventDefault();
          onReject(reason === "Other" ? other : reason);
        }}
      >
        <h2 id="reject-title">Reject {people === 1 ? "this person" : `${people} people`}?</h2>
        <p className="muted">They leave the ranking for this job only. You can move them back later.</p>
        <label>
          Reason
          <select value={reason} onChange={(e) => setReason(e.target.value)}>
            {REASONS.map((r) => (
              <option key={r}>{r}</option>
            ))}
          </select>
        </label>
        {reason === "Other" && (
          <label>
            Your reason
            <input value={other} maxLength={500} required onChange={(e) => setOther(e.target.value)} />
            <small>Keep it about the job, never about age, gender, health or background.</small>
          </label>
        )}
        <div className="dialog-actions">
          <button type="button" className="outline" onClick={onCancel}>
            Cancel
          </button>
          <button type="submit" className="primary">
            Reject
          </button>
        </div>
      </form>
    </dialog>
  );
}
