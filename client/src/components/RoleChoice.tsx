import { ROLE_LABEL } from "../format";
import type { Role } from "../types";

const ROLES = Object.keys(ROLE_LABEL) as Role[];
const ROLE_HELP: Record<Role, string> = {
  employee: "Gives feedback on interviews assigned to them, and refers people.",
  hr: "Uploads resumes, ranks, plans interviews, and shortlists or rejects.",
  hrManager: "Everything HR can do, plus offers, hires, company lists and deleting.",
  admin: "Everything, plus user accounts.",
};

// Someone can have several.
export function RoleChoice({ value, onChange }: { value: Role[]; onChange: (roles: Role[]) => void }) {
  return (
    <div>
      <fieldset className="roles">
        <legend>Roles</legend>
        {ROLES.map((r) => (
          <label key={r} className="check">
            <input type="checkbox" checked={value.includes(r)} onChange={() => onChange(value.includes(r) ? value.filter((x) => x !== r) : [...value, r])} />
            {ROLE_LABEL[r]}
          </label>
        ))}
      </fieldset>
      {ROLES.filter((r) => value.includes(r)).map((r) => (
        <small key={r}>
          {ROLE_LABEL[r]}: {ROLE_HELP[r]}
        </small>
      ))}
    </div>
  );
}
