import { useState } from "react";
import type { FormEvent, ReactNode } from "react";
import { auth } from "../api/client";
import { errorText } from "../format";
import type { Session } from "../types";

function Card({ title, intro, action, onSubmit, children }: {
  title: string;
  intro: string;
  action: string;
  onSubmit: (data: Record<string, string>) => Promise<void>;
  children: ReactNode;
}) {
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const data = Object.fromEntries(new FormData(e.currentTarget)) as Record<string, string>;
    setBusy(true);
    setError(null);
    try {
      await onSubmit(data);
    } catch (err) {
      setError(errorText(err));
      setBusy(false);
    }
  }

  return (
    <div className="sign-in">
      <main>
        <div className="brand">
          <img src="/favicon.svg" alt="" width="30" height="30" />
          <span>TalentMatch</span>
        </div>
        <h1>{title}</h1>
        <p>{intro}</p>
        <form onSubmit={submit}>
          {children}
          {error && (
            <p className="notice error" role="alert">
              {error}
            </p>
          )}
          <button type="submit" className="primary" disabled={busy}>
            {action}
          </button>
        </form>
      </main>
    </div>
  );
}

const NewPassword = ({ name, label }: { name: string; label: string }) => (
  <label>
    {label}
    <input name={name} type="password" autoComplete="new-password" minLength={10} maxLength={200} required />
    <small>At least 10 characters.</small>
  </label>
);

export function SignIn({ needsSetup, onSignedIn }: { needsSetup: boolean; onSignedIn: (session: Session) => void }) {
  if (needsSetup)
    return (
      <Card
        title="Create the admin account"
        intro="This is the first visit. The admin can then add accounts for everyone else."
        action="Create account"
        onSubmit={async (d) => onSignedIn(await auth.setup(d.code, d.name, d.email, d.password))}
      >
        <label>
          Setup code
          <input name="code" autoComplete="off" required />
          <small>Shown in the API window. It proves that you run this installation.</small>
        </label>
        <label>
          Your name
          <input name="name" autoComplete="name" maxLength={100} required />
        </label>
        <label>
          Email
          <input name="email" type="email" autoComplete="username" required />
        </label>
        <NewPassword name="password" label="Password" />
      </Card>
    );

  return (
    <Card
      title="Sign in"
      intro="Ask your admin if you don't have an account or forgot your password."
      action="Sign in"
      onSubmit={async (d) => onSignedIn(await auth.login(d.email, d.password))}
    >
      <label>
        Email
        <input name="email" type="email" autoComplete="username" required />
      </label>
      <label>
        Password
        <input name="password" type="password" autoComplete="current-password" required />
      </label>
    </Card>
  );
}

export function ChangePassword({ required, onChanged, onCancel }: {
  required: boolean;
  onChanged: (session: Session) => void;
  onCancel: () => void;
}) {
  return (
    <Card
      title="Choose a new password"
      intro={required ? "Your current password is temporary. Choose your own to continue." : "Your other devices will be signed out."}
      action="Save password"
      onSubmit={async (d) => onChanged(await auth.changePassword(d.current, d.next))}
    >
      <label>
        {required ? "Temporary password" : "Current password"}
        <input name="current" type="password" autoComplete="current-password" required />
      </label>
      <NewPassword name="next" label="New password" />
      {!required && (
        <button type="button" className="text-button" onClick={onCancel}>
          Cancel
        </button>
      )}
    </Card>
  );
}
