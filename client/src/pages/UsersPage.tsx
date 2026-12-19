import { useEffect, useState } from "react";
import type { FormEvent } from "react";
import { api } from "../api/client";
import { errorText, ROLE_LABEL } from "../format";
import type { Role, User } from "../types";

const ROLES = Object.keys(ROLE_LABEL) as Role[];
const ROLE_HELP: Record<Role, string> = {
  employee: "Gives feedback on interviews assigned to them, and refers people.",
  hr: "Uploads resumes, ranks, plans interviews, and shortlists or rejects.",
  hrManager: "Everything HR can do, plus offers, hires, categories and deleting.",
  admin: "Everything, plus user accounts.",
};

export function UsersPage({ me }: { me: User }) {
  const [users, setUsers] = useState<User[]>([]);
  const [demoAvailable, setDemoAvailable] = useState(false);
  const [demoPassword, setDemoPassword] = useState<string | null>(null);
  const [role, setRole] = useState<Role>("employee");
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

  async function create(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const form = e.currentTarget;
    const d = Object.fromEntries(new FormData(form)) as Record<string, string>;
    const ok = await run(() => api.createUser({ name: d.name, email: d.email, role, password: d.password }), `${d.name} can now sign in with the temporary password.`);
    if (ok) form.reset();
  }

  function resetPassword(u: User) {
    const password = window.prompt(`New temporary password for ${u.name} (at least 10 characters):`);
    if (password) void run(() => api.resetPassword(u.id, password), `${u.name} must sign in with the new password and then change it.`);
  }

  return (
    <main className="page">
      <header>
        <div>
          <h1>Users</h1>
          <p className="subtitle">Accounts are deactivated, not deleted, so past records keep their names.</p>
        </div>
      </header>

      {message && (
        <p className={`notice${message.isError ? " error" : " good"}`} role={message.isError ? "alert" : "status"}>
          {message.text}
        </p>
      )}

      <div className="scroll">
        <table className="people users">
          <thead>
            <tr>
              <th scope="col">Name</th>
              <th scope="col">Role</th>
              <th scope="col">Access</th>
              <th scope="col">Password</th>
            </tr>
          </thead>
          <tbody>
            {users.map((u) => (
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
                <td>
                  <select
                    aria-label={`Role of ${u.name}`}
                    value={u.role}
                    disabled={u.id === me.id}
                    onChange={(e) => void run(() => api.updateUser({ ...u, role: e.target.value as Role }), `${u.name}'s role is updated.`)}
                  >
                    {ROLES.map((r) => (
                      <option key={r} value={r}>
                        {ROLE_LABEL[r]}
                      </option>
                    ))}
                  </select>
                </td>
                <td>
                  {u.id === me.id ? (
                    "Active"
                  ) : (
                    <button type="button" className="text-button" onClick={() => void run(() => api.updateUser({ ...u, isActive: !u.isActive }), u.isActive ? `${u.name} is signed out and can't sign in.` : `${u.name} can sign in again.`)}>
                      {u.isActive ? "Deactivate" : "Activate"}
                    </button>
                  )}
                </td>
                <td>
                  {u.id !== me.id && (
                    <button type="button" className="text-button" onClick={() => resetPassword(u)}>
                      Reset
                    </button>
                  )}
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
            <label>
              Role
              <select value={role} onChange={(e) => setRole(e.target.value as Role)}>
                {ROLES.map((r) => (
                  <option key={r} value={r}>
                    {ROLE_LABEL[r]}
                  </option>
                ))}
              </select>
              <small>{ROLE_HELP[role]}</small>
            </label>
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
          </section>
        )}
      </div>
    </main>
  );
}
