import { canMove, STAGE_LABEL, STAGES } from "../format";
import type { Role, Stage } from "../types";

export function StageSelect({ name, stage, role, onChange }: { name: string; stage: Stage; role: Role; onChange: (stage: Stage) => void }) {
  return (
    <select className={`stage ${stage}`} aria-label={`Stage of ${name}`} value={stage} onChange={(e) => onChange(e.target.value as Stage)}>
      {STAGES.map((s) => (
        <option key={s} value={s} disabled={s !== stage && !canMove(role, stage, s)}>
          {STAGE_LABEL[s]}
        </option>
      ))}
    </select>
  );
}
