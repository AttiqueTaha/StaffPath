import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { AssistantPanel } from "../components/AssistantPanel";
import { CandidateFilters } from "../components/CandidateFilters";
import { CandidatePanel } from "../components/CandidatePanel";
import { JobPanel } from "../components/JobPanel";
import { RejectDialog } from "../components/RejectDialog";
import { NO_FILTERS } from "../filters";
import { canRecruit, ROLE_LABEL } from "../format";
import { useHiring } from "../hooks/useHiring";
import type { Stage, User } from "../types";
import { CandidatesPage } from "./CandidatesPage";
import { DashboardPage } from "./DashboardPage";
import { JobsPage } from "./JobsPage";
import { MyWorkPage } from "./MyWorkPage";
import { UsersPage } from "./UsersPage";

const PAGES = { dashboard: "Dashboard", jobs: "Jobs", candidates: "Candidates", "my-work": "My work", users: "Users" };
type Page = keyof typeof PAGES;

function pagesFor(user: User): Page[] {
  if (!canRecruit(user.role)) return ["my-work"];
  return user.role === "admin" ? ["dashboard", "jobs", "candidates", "my-work", "users"] : ["dashboard", "jobs", "candidates", "my-work"];
}

// The page is in the address (#jobs), so reload and the back button work.
function usePage(allowed: Page[]): Page {
  const read = () => window.location.hash.slice(1) as Page;
  const [page, setPage] = useState(read);
  useEffect(() => {
    const update = () => setPage(read());
    window.addEventListener("hashchange", update);
    return () => window.removeEventListener("hashchange", update);
  }, []);
  return allowed.includes(page) ? page : allowed[0];
}

interface Props {
  user: User;
  onChangePassword: () => void;
  onSignOut: () => void;
}

export function Shell(props: Props) {
  const pages = pagesFor(props.user);
  const page = usePage(pages);

  const sidebar = (extra?: ReactNode) => (
    <aside className="sidebar">
      <div className="brand">
        <img src="/favicon.svg" alt="" width="30" height="30" />
        <span>TalentMatch</span>
      </div>
      <nav aria-label="Main">
        {pages.map((p) => (
          <a key={p} href={`#${p}`} aria-current={p === page ? "page" : undefined}>
            {PAGES[p]}
          </a>
        ))}
      </nav>
      {extra}
      <div className="account">
        <strong>{props.user.name}</strong>
        <span>{ROLE_LABEL[props.user.role]}</span>
        <button type="button" onClick={props.onChangePassword}>
          Change password
        </button>
        <button type="button" onClick={props.onSignOut}>
          Sign out
        </button>
      </div>
    </aside>
  );

  // Employees never load recruiting data: the API would refuse it.
  return canRecruit(props.user.role) ? (
    <Recruiting user={props.user} page={page} sidebar={sidebar} />
  ) : (
    <div className="app">
      {sidebar()}
      <MyWorkPage />
    </div>
  );
}

function Recruiting({ user, page, sidebar }: { user: User; page: Page; sidebar: (extra?: ReactNode) => ReactNode }) {
  const hiring = useHiring();
  const [openId, setOpenId] = useState<string | null>(null);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const [filters, setFilters] = useState(NO_FILTERS);
  const [rejecting, setRejecting] = useState<{ jobId: string; ids: string[] } | null>(null);

  const withPanel = page === "jobs" || page === "candidates";

  // On Jobs, the top person is shown until someone else is chosen or the panel is closed.
  const [closedFor, setClosedFor] = useState<string | null>(null);
  const jobKey = hiring.job?.id ?? "";
  const first = page === "jobs" && closedFor !== jobKey ? hiring.ranking?.results.find((r) => r.rank === 1)?.candidate.id : undefined;
  const open = withPanel ? hiring.candidates.find((c) => c.id === (openId ?? first)) : undefined;

  const select = (id: string) => {
    setOpenId(id);
    setAssistantOpen(false);
  };
  const moveTo = (jobId: string, ids: string[], stage: Stage) => {
    if (stage === "rejected") setRejecting({ jobId, ids });
    else void hiring.setStage(jobId, ids, stage);
  };

  return (
    <div className={`app${open ? " has-selection" : ""}`}>
      {sidebar(
        page === "jobs" ? (
          <JobPanel hiring={hiring} role={user.role} onOpenJob={() => setOpenId(null)} />
        ) : page === "candidates" ? (
          <CandidateFilters hiring={hiring} role={user.role} filters={filters} onFilters={setFilters} />
        ) : null,
      )}

      {page === "dashboard" && (
        <DashboardPage
          hiring={hiring}
          onOpenJob={(id) => {
            hiring.openJob(id);
            window.location.hash = "jobs";
          }}
          onOpenCandidate={(id) => {
            select(id);
            window.location.hash = "candidates";
          }}
        />
      )}
      {page === "jobs" && (
        <JobsPage key={`jobs-${jobKey}`} hiring={hiring} role={user.role} openId={open?.id ?? null} onSelect={select} onMove={moveTo} onOpenAssistant={() => setAssistantOpen(true)} />
      )}
      {page === "candidates" && (
        <CandidatesPage hiring={hiring} role={user.role} filters={filters} openId={open?.id ?? null} onSelect={select} onMove={moveTo} onOpenAssistant={() => setAssistantOpen(true)} />
      )}
      {page === "my-work" && <MyWorkPage />}
      {page === "users" && <UsersPage me={user} />}

      {open && (
        <CandidatePanel
          key={`candidate-${open.id}`}
          candidate={open}
          inJob={hiring.ranking?.results.find((r) => r.candidate.id === open.id) ?? null}
          hiring={hiring}
          user={user}
          onMove={moveTo}
          onClose={() => {
            setOpenId(null);
            setClosedFor(jobKey);
          }}
        />
      )}
      <AssistantPanel
        key={`assistant-${jobKey}`}
        job={hiring.job}
        top={(hiring.ranking?.results ?? []).filter((r) => r.rank !== null)}
        open={assistantOpen && withPanel}
        onClose={() => setAssistantOpen(false)}
        onSelect={select}
        onAnswered={hiring.refreshRanking}
      />
      {rejecting && (
        <RejectDialog
          people={rejecting.ids.length}
          onCancel={() => setRejecting(null)}
          onReject={(reason) => {
            setRejecting(null);
            void hiring.setStage(rejecting.jobId, rejecting.ids, "rejected", reason);
          }}
        />
      )}
    </div>
  );
}
