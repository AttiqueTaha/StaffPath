import { ANY_REFERRER, matches } from "../filters";
import type { Filters } from "../filters";
import { count, SENIORITY_LABEL } from "../format";
import type { Hiring } from "../hooks/useHiring";
import { LabelSelect } from "./LabelSelect";

const MIN_YEARS = [1, 2, 3, 5, 8, 10];

export function CandidateFilters({ hiring, filters, onFilters }: { hiring: Hiring; filters: Filters; onFilters: (filters: Filters) => void }) {
  const { candidates, lists } = hiring;
  const people = candidates.filter((c) => matches(c, { ...filters, categories: [] }));
  // Categories nobody has would only make the list longer.
  const used = lists.categories.filter((c) => filters.categories.includes(c.id) || candidates.some((p) => p.categoryId === c.id));
  const referrers = [...new Set([filters.referrer === ANY_REFERRER ? "" : filters.referrer, ...candidates.map((c) => c.referredBy ?? "")])].filter(Boolean).sort();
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
      <input id="search" type="search" placeholder="Name, skill, location or referrer" value={filters.text} onChange={(e) => onFilters({ ...filters, text: e.target.value })} />

      <label htmlFor="status">Status</label>
      <select id="status" value={filters.status} onChange={(e) => onFilters({ ...filters, status: e.target.value as Filters["status"] })}>
        <option value="all">Active and inactive</option>
        <option value="active">Active</option>
        <option value="inactive">Inactive</option>
      </select>

      <label htmlFor="seniority">Seniority</label>
      <LabelSelect id="seniority" any="Any" labels={SENIORITY_LABEL} value={filters.seniority} onChange={(seniority) => onFilters({ ...filters, seniority })} />

      <label htmlFor="experience">Experience</label>
      <select id="experience" value={filters.minYears} onChange={(e) => onFilters({ ...filters, minYears: Number(e.target.value) })}>
        <option value={0}>Any</option>
        {MIN_YEARS.map((n) => (
          <option key={n} value={n}>
            At least {count(n, "year")}
          </option>
        ))}
      </select>

      <label htmlFor="referrer">Referrals</label>
      <select id="referrer" value={filters.referrer} onChange={(e) => onFilters({ ...filters, referrer: e.target.value })}>
        <option value="">Everyone</option>
        <option value={ANY_REFERRER}>Referred by any employee</option>
        {referrers.map((name) => (
          <option key={name} value={name}>
            Referred by {name}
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
        {used.map((c) => option(c.id, c.name))}
        {(filters.categories.includes("none") || candidates.some((p) => !p.categoryId)) && option("none", "No category")}
      </ul>
    </div>
  );
}
