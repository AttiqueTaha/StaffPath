import type { Hiring } from "../hooks/useHiring";
import { DuplicateNotice } from "./DuplicateNotice";
import { Icon } from "./Icon";

// Errors, warnings, open questions and progress, shown at the top of each recruiting page.
export function Messages({ hiring }: { hiring: Hiring }) {
  const missed = hiring.ranking?.couldNotCheck ?? [];
  return (
    <>
      {hiring.error && (
        <div className="notice error" role="alert">
          <span>{hiring.error}</span>
          <button type="button" className="icon-button" onClick={hiring.dismissError} aria-label="Dismiss">
            <Icon name="close" />
          </button>
        </div>
      )}
      {missed.length > 0 && <div className="notice">Couldn't check {missed.join(", ")}. They aren't ranked yet.</div>}
      <DuplicateNotice candidates={hiring.candidates} busy={hiring.busy !== null} onResolve={hiring.resolveDuplicate} />
      <div className="status" role="status">
        {hiring.busy && (
          <>
            <span className="progress" />
            {hiring.busy}
          </>
        )}
      </div>
    </>
  );
}
