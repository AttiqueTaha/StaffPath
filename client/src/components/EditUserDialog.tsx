import { useEffect, useRef, useState } from "react";
import type { User } from "../types";
import { RoleChoice } from "./RoleChoice";

// onSave resolves to a message if it failed, and the dialog stays open to show it.
export function EditUserDialog({ user, isMe, onSave, onClose }: { user: User; isMe: boolean; onSave: (user: User) => Promise<string | null>; onClose: () => void }) {
  const dialog = useRef<HTMLDialogElement>(null);
  const [name, setName] = useState(user.name);
  const [email, setEmail] = useState(user.email);
  const [roles, setRoles] = useState(user.roles);
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    dialog.current?.showModal();
  }, []);

  return (
    <dialog ref={dialog} onClose={onClose} aria-labelledby="edit-user-title">
      <form
        className="stacked"
        onSubmit={(e) => {
          e.preventDefault();
          if (roles.length === 0) setProblem("Choose at least one role.");
          else void onSave({ ...user, name, email, roles }).then(setProblem);
        }}
      >
        <h2 id="edit-user-title">Edit {user.name}</h2>
        {problem && (
          <p className="notice error" role="alert">
            {problem}
          </p>
        )}
        <label>
          Name
          <input value={name} maxLength={100} required onChange={(e) => setName(e.target.value)} />
        </label>
        <label>
          Email
          <input type="email" value={email} required onChange={(e) => setEmail(e.target.value)} />
          <small>They sign in with this.</small>
        </label>
        {isMe ? <p className="muted">Another admin has to change your own roles.</p> : <RoleChoice value={roles} onChange={setRoles} />}
        <div className="dialog-actions">
          <button type="button" className="outline" onClick={onClose}>
            Cancel
          </button>
          <button type="submit" className="primary">
            Save
          </button>
        </div>
      </form>
    </dialog>
  );
}
