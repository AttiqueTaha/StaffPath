import { STATUS_LABEL } from "../format";
import type { Requirement, Verdict } from "../types";

// One cell per requirement, must-haves first, in the same order on every row, so a column reads
// as one requirement across all candidates. Fill height carries the status as well as colour.
// onClick is a mouse shortcut only; the row's button is the accessible way to open a candidate.
export function MatchStrip({ requirements, verdicts, onClick }: { requirements: Requirement[]; verdicts: Verdict[]; onClick: () => void }) {
  const statusOf = (id: string) => verdicts.find((v) => v.requirementId === id)?.status ?? "missing";
  const total = (status: string) => requirements.filter((r) => statusOf(r.id) === status).length;

  return (
    <div
      className="strip"
      role="img"
      onClick={onClick}
      aria-label={`${total("met")} requirements met, ${total("partial")} partly met, ${total("missing")} not shown`}
    >
      {requirements.map((r, i) => (
        <span
          key={r.id}
          className={`cell ${statusOf(r.id)}${i > 0 && r.priority !== requirements[i - 1].priority ? " group-start" : ""}`}
          title={`${r.text}: ${STATUS_LABEL[statusOf(r.id)]}`}
        />
      ))}
    </div>
  );
}
