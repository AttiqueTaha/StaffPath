import { STATUS_LABEL } from "../format";
import type { Priority, Requirement, Verdict } from "../types";

const TITLES: Record<Priority, string> = { must: "Must-haves", nice: "Nice-to-haves" };

export function Evidence({ requirements, verdicts }: { requirements: Requirement[]; verdicts: Verdict[] }) {
  return (["must", "nice"] as const).map((priority) => {
    const group = requirements.filter((r) => r.priority === priority);
    if (group.length === 0) return null;

    return (
      <section key={priority}>
        <h3>{TITLES[priority]}</h3>
        <ul className="evidence">
          {group.map((r) => {
            const verdict = verdicts.find((v) => v.requirementId === r.id);
            const status = verdict?.status ?? "missing";
            return (
              <li key={r.id}>
                <span className={`cell ${status}`} />
                <div>
                  <p className="requirement">
                    <strong>{r.text}</strong>
                    <span className={`status-label ${status}`}>{STATUS_LABEL[status]}</span>
                  </p>
                  {verdict?.note && <p className="note">{verdict.note}</p>}
                  {verdict?.evidence.map((quote) => <blockquote key={quote}>{quote}</blockquote>)}
                  {verdict && status === "partial" && !verdict.evidenceVerified && (
                    <p className="warning">The AI's quote wasn't found in the resume, so this was marked down. Check it yourself.</p>
                  )}
                </div>
              </li>
            );
          })}
        </ul>
      </section>
    );
  });
}
