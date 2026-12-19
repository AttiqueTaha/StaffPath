import type { ListItem } from "../types";

// A choice from one of the company's own lists, or none.
export function ListSelect({ id, label, items, value, none, disabled, onChange }: {
  id?: string;
  label?: string;
  items: ListItem[];
  value: string | null;
  none: string;
  disabled?: boolean;
  onChange: (id: string | null) => void;
}) {
  return (
    <select id={id} aria-label={label} value={value ?? ""} disabled={disabled} onChange={(e) => onChange(e.target.value || null)}>
      <option value="">{none}</option>
      {items.map((x) => (
        <option key={x.id} value={x.id}>
          {x.name}
        </option>
      ))}
    </select>
  );
}
