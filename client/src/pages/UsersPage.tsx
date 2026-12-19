import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { api } from "../api/client";
import { EditUserDialog } from "../components/EditUserDialog";
import { FilterBar } from "../components/FilterBar";
import { LabelSelect } from "../components/LabelSelect";
import { RoleChoice } from "../components/RoleChoice";
import { ALL_USERS, matchesUser } from "../filters";
import { count, errorText, ROLE_LABEL } from "../format";
import type { Role, User } from "../types";

export function UsersPage({ me, onMeChanged, onDataChanged }: { me: User; onMeChanged: (me: User) => void; onDataChanged: () => void }) {
  const [users, setUsers] = useState<User[]>([]);
  const [demoAvailable, setDemoAvailable] = useState(false);
  const [demoPassword, setDemoPassword] = useState<string | null>(null);
  const [roles, setRoles] = useState<Role[]>(["employee"]);
  const [filters, setFilters] = useState(ALL_USERS);
  const [referring, setReferring] = useState(false);
  const [editing, setEditing] = useState<User | null>(null);
  const [message, setMessage] = useState<{ text: string; isError: boolean } | null>(null);

  const load = () =>
    api.listUsers().then((result) => {
      setUsers(result.users);
      setDemoAvailable(result.demoAvailable);
    });
  useEffect(() => {
    load().catch((e: unknown) => setMessage({ text: errorText(e), isError: true }));
  }, []);

  async function run(work: () => Promise<unknown>, done: string): Promise<boolean> {
    setMessage(null);
    try {
      await work();
      setMessage({ text: done, isError: false });
      return true;
    } catch (e) {
      setMessage({ text: errorText(e), isError: true });
      return false;
    } finally {
      await load().catch(() => {});
    }
  }

  async function save(u: User): Promise<string | null> {
    try {
      await api.updateUser(u);
    } catch (e) {
      return errorText(e);
    }
    setEditing(null);
    setMessage({ text: `${u.name}'s account is updated.`, isError: false });
    if (u.id === me.id) onMeChanged(u);
    await load().catch(() => {});
    return null;
  }

  async function addReferrals() {
    setReferring(true);
    setMessage(null);
    try {
      const { added } = await api.createDemoReferrals();
      setMessage({ text: added > 0 ? `${count(added, "demo referral")} added. See Candidates, the job and the Dashboard.` : "The demo referrals are already there.", isError: false });
      onDataChanged();
    } catch (e) {
      setMessage({ text: errorText(e), isError: true });
    } finally {
      setReferring(false);
    }
  }

  async function create(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = e.currentTarget;
    const d = Object.fromEntries(new FormData(form)) as Record<string, string>;
    const ok = await run(() => api.createUser({ name: d.name, email: d.email, roles, password: d.password }), `${d.name} can now sign in with the temporary password.`);
    if (ok) form.reset();
  }

  function resetPassword(u: User) {
    const password = window.prompt(`New temporary password for ${u.name} (at least 10 characters):`);
    if (password) void run(() => api.resetPassword(u.id, password), `${u.name} must sign in with the new password and then change it.`);
  }

  const shown = users.filter((u) => matchesUser(u, filters));

  return (
    <main className="page">
      <header>
        <div>
          <h1>Users</h1>
          <p className="subtitle">Deactivate people who leave, so past records keep their names. Unused accounts can be deleted.</p>
        </div>
      </header>

      {message && (
        <p className={`notice${message.isError ? " error" : " good"}`} role={message.isError ? "alert" : "status"}>
          {message.text}
        </p>
      )}

      <FilterBar
        label="Search users"
        placeholder="Name or email"
        text={filters.text}
        onText={(text) => setFilters({ ...filters, text })}
        active={filters.text !== "" || filters.role !== "" || filters.status !== "all"}
        onClear={() => setFilters(ALL_USERS)}
      >
        <LabelSelect label="Role" any="Any role" labels={ROLE_LABEL} value={filters.role} onChange={(role) => setFilters({ ...filters, role })} />
        <LabelSelect
          label="Status"
          any="Any status"
          labels={{ active: "Active", inactive: "Deactivated" }}
          value={filters.status === "all" ? "" : filters.status}
          onChange={(status) => setFilters({ ...filters, status: status || "all" })}
        />
      </FilterBar>
      {users.length > 0 && shown.length === 0 && <p className="muted">No user matches these filters.</p>}

      <div className="scroll">
        <table className="people users">
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col">Roles</th>
              <th scope="col">Status</th>
              <th scope="col">Change</th>
            </tr>
          </thead>
          <tbody>
            {shown.map((u) => (
              <tr key={u.id}>
                <td>
                  <div className="person">
                    <strong>
                      {u.name}
                      {u.id === me.id && " (you)"}
                    </strong>
                    <span>{u.email}</span>
                  </div>
                </td>
                <td>{u.roles.map((r) => ROLE_LABEL[r]).join(", ")}</td>
                <td>{u.isActive ? "Active" : <span className="badge">Deactivated</span>}</td>
                <td>
                  <div className="row-actions">
                    <button type="button" className="text-button" aria-label={`Edit ${u.name}`} onClick={() => setEditing(u)}>
                      Edit
                    </button>
                    {u.id !== me.id && (
                      <>
                        <button type="button" className="text-button" aria-label={`Reset the password of ${u.name}`} onClick={() => resetPassword(u)}>
                          Reset password
                        </button>
                        <button
                          type="button"
                          className="text-button"
                          aria-label={`${u.isActive ? "Deactivate" : "Activate"} ${u.name}`}
                          onClick={() => void run(() => api.updateUser({ ...u, isActive: !u.isActive }), u.isActive ? `${u.name} is signed out and can't sign in.` : `${u.name} can sign in again.`)}
                        >
                          {u.isActive ? "Deactivate" : "Activate"}
                        </button>
                        <button
                          type="button"
                          className="text-button"
                          aria-label={`Delete ${u.name}`}
                          onClick={() => {
                            if (window.confirm(`Delete the account of ${u.name}? This can't be undone.`)) void run(() => api.deleteUser(u.id), `${u.name}'s account is deleted.`);
                          }}
                        >
                          Delete
                        </button>
                      </>
                    )}
                  </div>
                </td>
              </tr>
            ))}
          </tbody>
        </table>
      </div>

      <div className="columns">
        <section>
          <h2>Add someone</h2>
          <form className="stacked" onSubmit={create}>
            <label>
              Name
              <input name="name" maxLength={100} required autoComplete="off" />
            </label>
            <label>
              Email
              <input name="email" type="email" required autoComplete="off" />
            </label>
            <RoleChoice value={roles} onChange={setRoles} />
            <label>
              Temporary password
              <input name="password" minLength={10} maxLength={200} required autoComplete="off" />
              <small>At least 10 characters. They choose their own at first sign-in.</small>
            </label>
            <button type="submit" className="primary">
              Add user
            </button>
          </form>
        </section>
        {demoAvailable && (
          <section>
            <h2>Demo users</h2>
            <p className="muted">Adds one account per role so you can try each view. Only available in development.</p>
            <button
              type="button"
              className="outline"
              onClick={() => void run(async () => setDemoPassword((await api.createDemoUsers()).password), "Demo users are ready.")}
            >
              Add demo users
            </button>
            {demoPassword && (
              <p>
                They all use this password, shown only now: <code>{demoPassword}</code>
              </p>
            )}
            <h2>Demo referrals</h2>
            <p className="muted">
              Adds three made-up people, referred by two demo users: two for your newest open job, and one without a job. Uses 3 AI requests. To remove them, filter Candidates by Referrals and delete them.
            </p>
            <button type="button" className="outline" disabled={referring} onClick={() => void addReferrals()}>
              {referring ? "Reading resumes…" : "Add demo referrals"}
            </button>
          </section>
        )}
      </div>
      {editing && <EditUserDialog user={editing} isMe={editing.id === me.id} onSave={save} onClose={() => setEditing(null)} />}
    </main>
  );
}
