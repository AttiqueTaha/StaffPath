import type { ReactNode } from "react";

// A search box with any further filters beside it, above a list.
export function FilterBar({ label, placeholder, text, onText, active, onClear, children }: {
  label: string;
  placeholder: string;
  text: string;
  onText: (text: string) => void;
  active: boolean;
  onClear: () => void;
  children?: ReactNode;
}) {
  return (
    <div className="filter-bar" role="search">
      <input type="search" aria-label={label} placeholder={placeholder} value={text} onChange={(e) => onText(e.target.value)} />
      {children}
      {active && (
        <button type="button" className="text-button" onClick={onClear}>
          Clear filters
        </button>
      )}
    </div>
  );
}
