// A filter over fixed choices, where the first option means no filter.
export function LabelSelect<T extends string>({ id, label, any, labels, value, onChange }: {
  id?: string;
  label?: string;
  any: string;
  labels: Record<T, string>;
  value: T | "";
  onChange: (value: T | "") => void;
}) {
  return (
    <select id={id} aria-label={label} value={value} onChange={(e) => onChange(e.target.value as T | "")}>
      <option value="">{any}</option>
      {Object.entries<string>(labels).map(([key, text]) => (
        <option key={key} value={key}>
          {text}
        </option>
      ))}
    </select>
  );
}
