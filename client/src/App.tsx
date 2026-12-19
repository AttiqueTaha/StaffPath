import { useEffect, useState } from "react";
import "./App.css";
import { auth, setSignedOutHandler } from "./api/client";
import { errorText } from "./format";
import { ChangePassword, SignIn } from "./pages/SignIn";
import { Shell } from "./pages/Shell";
import type { User } from "./types";

// Decides which of the three signed-out screens, or the app itself, to show.
export default function App() {
  const [user, setUser] = useState<User | null>(null);
  const [needsSetup, setNeedsSetup] = useState(false);
  const [ready, setReady] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [changingPassword, setChangingPassword] = useState(false);

  useEffect(() => {
    setSignedOutHandler(() => setUser(null));
    auth
      .resume()
      .then(async (session) => {
        if (session) setUser(session.user);
        else setNeedsSetup(await auth.needsSetup());
      })
      .catch((e: unknown) => setProblem(errorText(e)))
      .finally(() => setReady(true));
  }, []);

  if (!ready) return null;
  if (problem)
    return (
      <p className="notice error page-problem" role="alert">
        {problem}
      </p>
    );
  if (!user)
    return (
      <SignIn
        needsSetup={needsSetup}
        onSignedIn={(session) => {
          setNeedsSetup(false);
          setUser(session.user);
        }}
      />
    );
  if (user.mustChangePassword || changingPassword)
    return (
      <ChangePassword
        required={user.mustChangePassword}
        onCancel={() => setChangingPassword(false)}
        onChanged={(session) => {
          setChangingPassword(false);
          setUser(session.user);
        }}
      />
    );

  return (
    <Shell
      key={user.id}
      user={user}
      onUserChanged={setUser}
      onChangePassword={() => setChangingPassword(true)}
      onSignOut={() => void auth.logout().finally(() => setUser(null))}
    />
  );
}
