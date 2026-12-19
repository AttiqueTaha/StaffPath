import { api } from "../api/client";
import { canManageHiring } from "../format";
import type { Hiring } from "../hooks/useHiring";
import { matches } from "../filters";
import type { Filters } from "../filters";
import type { Category, Role } from "../types";
import { Icon } from "./Icon";

interface Props {
  hiring: Hiring;
  role: Role;
  filters: Filters;
  onFilters: (filters: Filters) => void;
}

export function CandidateFilters({ hiring, role, filters, onFilters }: Props) {
  const { candidates, categories } = hiring;
  const people = candidates.filter((c) => matches(c, { ...filters, category: "" }));

  const option = (value: string, label: string, n: number, category?: Category) => (
    <li key={value || "all"}>
      <button type="button" aria-pressed={filters.category === value} onClick={() => onFilters({ ...filters, category: value })}>
        <span>{label}</span>
        <span className="count">{n}</span>
      </button>
      {category && canManageHiring(role) && (
        <>
          <button
            type="button"
            className="icon-button"
            aria-label={`Rename category ${label}`}
            title="Rename"
            onClick={() => {
              const name = window.prompt("New name for this category:", label);
              if (name && name !== label) void hiring.change(() => api.renameCategory(category.id, name));
            }}
          >
            <Icon name="edit" />
          </button>
          <button
            type="button"
            className="icon-button"
            aria-label={`Delete category ${label}`}
            title="Delete"
            onClick={() => {
              if (!window.confirm(`Delete the category "${label}"? Its people are kept without a category, and jobs limited to it will include everyone.`)) return;
              if (filters.category === value) onFilters({ ...filters, category: "" });
              void hiring.change(() => api.deleteCategory(category.id));
            }}
          >
            <Icon name="close" />
          </button>
        </>
      )}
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

      <h2>Categories</h2>
      <ul className="categories">
        {option("", "All", people.length)}
        {categories.map((c) => option(c.id, c.name, people.filter((p) => p.categoryId === c.id).length, c))}
        {option("none", "No category", people.filter((p) => !p.categoryId).length)}
      </ul>
      {canManageHiring(role) && (
        <form
          className="add-category"
          onSubmit={(e) => {
            e.preventDefault();
            const form = e.currentTarget;
            const name = String(new FormData(form).get("name"));
            void hiring.change(() => api.addCategory(name)).then((ok) => ok && form.reset());
          }}
        >
          <input name="name" aria-label="New category" placeholder="New category" maxLength={40} required autoComplete="off" />
          <button type="submit" className="secondary">
            Add
          </button>
        </form>
      )}
    </div>
  );
}
