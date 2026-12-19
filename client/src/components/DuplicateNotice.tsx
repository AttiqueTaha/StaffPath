import { addedOn } from "../format";
import type { Candidate, DuplicateChoice } from "../types";

interface Props {
  candidates: Candidate[];
  busy: boolean;
  onResolve: (added: Candidate, keep: DuplicateChoice) => void;
}

// Asks about one possible duplicate at a time.
export function DuplicateNotice({ candidates, busy, onResolve }: Props) {
  const pending = candidates.filter((c) => c.duplicateOf);
  const added = pending[0];
  const existing = candidates.find((c) => c.id === added?.duplicateOf);
  if (!existing) return null;

  return (
    <section className="duplicate" aria-label="Possible duplicate resume">
      <h2>Is this the same person?</h2>
      <dl>
        <dt>Newer</dt>
        <dd>
          <strong>{added.profile.name}</strong> {added.fileName}, {addedOn(added)}
        </dd>
        <dt>Older</dt>
        <dd>
          <strong>{existing.profile.name}</strong> {existing.fileName}, {addedOn(existing)}
        </dd>
      </dl>
      <div className="duplicate-actions">
        <button type="button" disabled={busy} onClick={() => onResolve(added, "new")}>
          Keep newer
        </button>
        <button type="button" disabled={busy} onClick={() => onResolve(added, "old")}>
          Keep older
        </button>
        <button type="button" disabled={busy} onClick={() => onResolve(added, "both")}>
          Different people, keep both
        </button>
        {pending.length > 1 && <span>{pending.length - 1} more to review</span>}
      </div>
      <p>Keeping one deletes the other resume. Stages, interviews and notes move to the one you keep.</p>
    </section>
  );
}
