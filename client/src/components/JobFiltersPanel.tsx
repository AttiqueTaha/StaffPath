import type { JobFilters } from "../filters";
import { JOB_STATUS_LABEL } from "../format";
import type { JobStatus, Lists } from "../types";
import { ListSelect } from "./ListSelect";

export function JobFiltersPanel({ lists, filters, onFilters }: { lists: Lists; filters: JobFilters; onFilters: (f: JobFilters) => void }) {
  return (
    <div className="filters">
      <label htmlFor="job-search">Search</label>
      <input id="job-search" type="search" placeholder="Title, location or manager" value={filters.text} onChange={(e) => onFilters({ ...filters, text: e.target.value })} />

      <label htmlFor="job-status">Status</label>
      <select id="job-status" value={filters.status} onChange={(e) => onFilters({ ...filters, status: e.target.value as JobFilters["status"] })}>
        <option value="current">All except closed</option>
        {(Object.keys(JOB_STATUS_LABEL) as JobStatus[]).map((s) => (
          <option key={s} value={s}>
            {JOB_STATUS_LABEL[s]}
          </option>
        ))}
        <option value="all">All</option>
      </select>

      <label htmlFor="job-category">Category</label>
      <ListSelect id="job-category" items={lists.categories} value={filters.category} none="All categories" onChange={(id) => onFilters({ ...filters, category: id ?? "" })} />

      <label htmlFor="job-department">Department</label>
      <ListSelect id="job-department" items={lists.departments} value={filters.department} none="All departments" onChange={(id) => onFilters({ ...filters, department: id ?? "" })} />

      <label htmlFor="job-type">Job type</label>
      <ListSelect id="job-type" items={lists.jobTypes} value={filters.jobType} none="All job types" onChange={(id) => onFilters({ ...filters, jobType: id ?? "" })} />
    </div>
  );
}
