import { canMove, STAGE_LABEL, STAGES } from "../format";
import type { Role, Stage } from "../types";

// A null stage is someone from the library. Choosing any stage makes them an applicant.
export function StageSelect({ name, stage, roles, onChange }: { name: string; stage: Stage | null; roles: Role[]; onChange: (stage: Stage) => void }) {
  return (
    <select className={`stage ${stage ?? ""}`} aria-label={`Stage of ${name}`} value={stage ?? ""} onChange={(e) => onChange(e.target.value as Stage)}>
      {stage === null && (
        <option value="" disabled>
          Not applied
        </option>
      )}
      {STAGES.map((s) => (
        <option key={s} value={s} disabled={s !== stage && !canMove(roles, stage ?? "new", s)}>
          {STAGE_LABEL[s]}
        </option>
      ))}
    </select>
  );
}
