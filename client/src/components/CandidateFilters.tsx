import { matches } from "../filters";
import type { Filters } from "../filters";
import { SENIORITY_LABEL } from "../format";
import type { Hiring } from "../hooks/useHiring";

export function CandidateFilters({ hiring, filters, onFilters }: { hiring: Hiring; filters: Filters; onFilters: (filters: Filters) => void }) {
  const { candidates, lists } = hiring;
  const people = candidates.filter((c) => matches(c, { ...filters, categories: [] }));
  const toggle = (id: string) =>
    onFilters({ ...filters, categories: filters.categories.includes(id) ? filters.categories.filter((x) => x !== id) : [...filters.categories, id] });

  const option = (id: string, label: string) => (
    <li key={id}>
      <label>
        <input type="checkbox" checked={filters.categories.includes(id)} onChange={() => toggle(id)} />
        <span>{label}</span>
        <span className="count">{people.filter((p) => (p.categoryId ?? "none") === id).length}</span>
      </label>
    </li>
  );

  return (
    <div className="filters">
      <label htmlFor="search">Search</label>
      <input id="search" type="search" placeholder="Name, skill or location" value={filters.text} onChange={(e) => onFilters({ ...filters, text: e.target.value })} />

      <label htmlFor="status">Status</label>
      <select id="status" value={filters.status} onChange={(e) => onFilters({ ...filters, status: e.target.value as Filters["status"] })}>
        <option value="all">Active and inactive</option>
        <option value="active">Active</option>
        <option value="inactive">Inactive</option>
      </select>

      <label htmlFor="seniority">Seniority</label>
      <select id="seniority" value={filters.seniority} onChange={(e) => onFilters({ ...filters, seniority: e.target.value as Filters["seniority"] })}>
        <option value="">Any</option>
        {Object.entries(SENIORITY_LABEL).map(([value, label]) => (
          <option key={value} value={value}>
            {label}
          </option>
        ))}
      </select>

      <h2>
        Categories
        {filters.categories.length > 0 && (
          <button type="button" className="quiet" onClick={() => onFilters({ ...filters, categories: [] })}>
            Show all
          </button>
        )}
      </h2>
      <ul className="categories">
        {lists.categories.map((c) => option(c.id, c.name))}
        {option("none", "No category")}
      </ul>
    </div>
  );
}
