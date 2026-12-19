import { useEffect, useState } from "react";
import { api } from "../api/client";
import { FilterBar } from "../components/FilterBar";
import { Messages } from "../components/Messages";
import { hasWords } from "../filters";
import { canManageHiring, count } from "../format";
import type { Hiring } from "../hooks/useHiring";
import type { ListItem, ListKind, Role } from "../types";

const KINDS: Record<ListKind, { title: string; one: string; about: string }> = {
  categories: { title: "Categories", one: "category", about: "The kind of work someone does, such as Nurse or Accountant. The AI sorts new resumes into these, so clear and separate names work best." },
  departments: { title: "Departments", one: "department", about: "Where a job sits in the company, such as Finance or Sales. A person's own title, such as Finance Manager, isn't a department." },
  jobTypes: { title: "Job types", one: "job type", about: "The terms people are employed on, such as Full-time. Reasons for leaving, such as Resigned, aren't job types." },
};

export function ListsPage({ hiring, roles }: { hiring: Hiring; roles: Role[] }) {
  const [kind, setKind] = useState<ListKind>("categories");
  const [text, setText] = useState("");
  const [starters, setStarters] = useState<Record<string, string[]>>({});
  const { lists, jobs, candidates, busy } = hiring;
  const { one, about } = KINDS[kind];
  const items = lists[kind];
  const shown = items.filter((x) => hasWords(x.name, text));
  const canEdit = canManageHiring(roles);

  useEffect(() => {
    let current = true;
    api.getStarters(kind).then((s) => current && setStarters(s), () => {});
    return () => {
      current = false;
    };
  }, [kind]);

  const onJobs = (id: string) => jobs.filter(({ job }) => id === (kind === "categories" ? job.categoryId : kind === "departments" ? job.departmentId : job.jobTypeId)).length;
  const onPeople = (id: string) => candidates.filter((c) => c.categoryId === id).length;

  function remove(item: ListItem) {
    const used = [onJobs(item.id) && count(onJobs(item.id), "job"), kind === "categories" && onPeople(item.id) && count(onPeople(item.id), "candidate")].filter(Boolean).join(" and ");
    if (used && !window.confirm(`Delete "${item.name}"? ${used} will be left without a ${one}. To move them to another one, use Merge instead.`)) return;
    void hiring.change(() => api.deleteListItem(kind, item.id));
  }

  return (
    <main className="page">
      <header>
        <div>
          <h1>Company lists</h1>
          <p className="subtitle">The choices your company uses across the app.</p>
        </div>
      </header>
      <Messages hiring={hiring} />

      <div className="stage-tabs" role="group" aria-label="List">
        {(Object.keys(KINDS) as ListKind[]).map((k) => (
          <button key={k} type="button" aria-pressed={kind === k} onClick={() => {
              setKind(k);
              setText("");
            }}>
            {KINDS[k].title}
            <span>{lists[k].length}</span>
          </button>
        ))}
      </div>
      <p className="muted about">{about}</p>

      {canEdit && (
        <form
          className="add-item"
          onSubmit={(e) => {
            e.preventDefault();
            const form = e.currentTarget;
            void hiring.change(() => api.addListItem(kind, String(new FormData(form).get("name")))).then((ok) => ok && form.reset());
          }}
        >
          <input name="name" aria-label={`New ${one}`} placeholder={`New ${one}`} maxLength={40} required autoComplete="off" />
          <button type="submit" className="primary">
            Add
          </button>
        </form>
      )}

      {items.length === 0 && !busy && (
        <div className="starters">
          <p>This list is empty.{canEdit && " Add your own above, or start with one of these and change it:"}</p>
          {canEdit &&
            Object.entries(starters).map(([name, names]) => (
              <button key={name} type="button" className="outline" onClick={() => void hiring.change(() => api.addStarter(kind, name))}>
                <strong>{name}</strong>
                <span>{names.join(", ")}</span>
              </button>
            ))}
        </div>
      )}

      {(items.length > 5 || text !== "") && (
        <FilterBar label={`Search ${KINDS[kind].title.toLowerCase()}`} placeholder={`Search ${KINDS[kind].title.toLowerCase()}`} text={text} onText={setText} active={text !== ""} onClear={() => setText("")} />
      )}
      {items.length > 0 && shown.length === 0 && <p className="muted">Nothing matches “{text}”.</p>}

      {shown.length > 0 && (
        <table className="people lists">
          <thead>
            <tr>
              <th scope="col">Name</th>
              {kind === "categories" && <th scope="col" className="number">Candidates</th>}
              <th scope="col" className="number">Jobs</th>
              {canEdit && <th scope="col">Change</th>}
            </tr>
          </thead>
          <tbody>
            {shown.map((item) => (
              <tr key={item.id}>
                <td>{item.name}</td>
                {kind === "categories" && <td className="number">{onPeople(item.id)}</td>}
                <td className="number">{onJobs(item.id)}</td>
                {canEdit && (
                  <td>
                    <button
                      type="button"
                      className="text-button"
                      aria-label={`Rename ${item.name}`}
                      onClick={() => {
                        const name = window.prompt("New name:", item.name);
                        if (name && name !== item.name) void hiring.change(() => api.renameListItem(kind, item.id, name));
                      }}
                    >
                      Rename
                    </button>
                    {items.length > 1 && (
                      <select
                        aria-label={`Merge ${item.name} into another`}
                        value=""
                        onChange={(e) => {
                          const into = items.find((x) => x.id === e.target.value)!;
                          if (window.confirm(`Merge "${item.name}" into "${into.name}"? Everything that uses "${item.name}" moves there, and "${item.name}" is deleted.`))
                            void hiring.change(() => api.mergeListItem(kind, item.id, into.id));
                        }}
                      >
                        <option value="">Merge into…</option>
                        {items.filter((x) => x.id !== item.id).map((x) => (
                          <option key={x.id} value={x.id}>
                            {x.name}
                          </option>
                        ))}
                      </select>
                    )}
                    <button type="button" className="text-button" aria-label={`Delete ${item.name}`} onClick={() => remove(item)}>
                      Delete
                    </button>
                  </td>
                )}
              </tr>
            ))}
          </tbody>
        </table>
      )}
    </main>
  );
}
