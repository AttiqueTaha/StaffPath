import { useEffect, useState } from "react";
import type { ReactNode } from "react";
import { AssistantPanel } from "../components/AssistantPanel";
import { CandidateFilters } from "../components/CandidateFilters";
import { CandidatePanel } from "../components/CandidatePanel";
import { JobChecklist } from "../components/JobChecklist";
import { JobFiltersPanel } from "../components/JobFiltersPanel";
import { Messages } from "../components/Messages";
import { RejectDialog } from "../components/RejectDialog";
import { CURRENT_JOBS, NO_FILTERS } from "../filters";
import { canRecruit, ROLE_LABEL } from "../format";
import { useHiring } from "../hooks/useHiring";
import type { Stage, User } from "../types";
import { CandidatesPage } from "./CandidatesPage";
import { DashboardPage } from "./DashboardPage";
import { JobFormPage } from "./JobFormPage";
import { JobPage } from "./JobPage";
import { JobsPage } from "./JobsPage";
import { ListsPage } from "./ListsPage";
import { MyWorkPage } from "./MyWorkPage";
import { UsersPage } from "./UsersPage";

const PAGES = { dashboard: "Dashboard", jobs: "Jobs", candidates: "Candidates", lists: "Company lists", "my-work": "My work", users: "Users" };
type Page = keyof typeof PAGES;

function pagesFor(user: User): Page[] {
  return [
    ...(canRecruit(user.roles) ? (["dashboard", "jobs", "candidates", "lists"] as const) : []),
    "my-work",
    ...(user.roles.includes("admin") ? (["users"] as const) : []),
  ];
}

interface Place {
  page: Page;
  id?: string; // A job's id, or "new".
  action?: string; // "edit"
}

const go = (place: string) => (window.location.hash = place);

// The place is in the address (#jobs/1234/edit), so reload and the back button work.
function usePlace(allowed: Page[]): Place {
  const read = () => window.location.hash.slice(1);
  const [hash, setHash] = useState(read);
  useEffect(() => {
    const update = () => setHash(read());
    window.addEventListener("hashchange", update);
    return () => window.removeEventListener("hashchange", update);
  }, []);
  const [page, id, action] = hash.split("/");
  return allowed.includes(page as Page) ? { page: page as Page, id, action } : { page: allowed[0] };
}

interface Props {
  user: User;
  onUserChanged: (user: User) => void;
  onChangePassword: () => void;
  onSignOut: () => void;
}

export function Shell(props: Props) {
  const pages = pagesFor(props.user);
  const place = usePlace(pages);

  const sidebar = (extra?: ReactNode) => (
    <aside className="sidebar">
      <div className="brand">
        <img src="/favicon.svg" alt="" width="30" height="30" />
        <span>TalentMatch</span>
      </div>
      <nav aria-label="Main">
        {pages.map((p) => (
          <a key={p} href={`#${p}`} aria-current={p === place.page ? "page" : undefined}>
            {PAGES[p]}
          </a>
        ))}
      </nav>
      {extra}
      <div className="account">
        <strong>{props.user.name}</strong>
        <span>{props.user.roles.map((r) => ROLE_LABEL[r]).join(", ")}</span>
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
  return canRecruit(props.user.roles) ? (
    <Recruiting user={props.user} onUserChanged={props.onUserChanged} place={place} sidebar={sidebar} />
  ) : (
    <div className="app">
      {sidebar()}
      <MyWorkPage />
    </div>
  );
}

function Recruiting({ user, onUserChanged, place, sidebar }: { user: User; onUserChanged: (user: User) => void; place: Place; sidebar: (extra?: ReactNode) => ReactNode }) {
  const hiring = useHiring();
  const [openId, setOpenId] = useState<string | null>(null);
  const [assistantOpen, setAssistantOpen] = useState(false);
  const [filters, setFilters] = useState(NO_FILTERS);
  const [jobFilters, setJobFilters] = useState(CURRENT_JOBS);
  const [rejecting, setRejecting] = useState<{ jobId: string; ids: string[] } | null>(null);

  const { page } = place;
  const placeJob = page === "jobs" && place.id !== "new" ? place.id : undefined;
  const { openJob } = hiring;
  useEffect(() => {
    if (placeJob) openJob(placeJob);
    // openJob is new on every render but always does the same.
    // oxlint-disable-next-line react/exhaustive-deps
  }, [placeJob]);

  // The open job stays open on the other pages, for planning interviews and the assistant.
  const item = placeJob ? hiring.jobItem : null;
  const onJob = item?.job.id === placeJob && place.action !== "edit" ? item : null;
  const withPanel = onJob !== null || page === "candidates";

  // On Jobs, the top person is shown until someone else is chosen or the panel is closed.
  const [closedFor, setClosedFor] = useState<string | null>(null);
  const jobKey = hiring.job?.id ?? "";
  const first = onJob && closedFor !== jobKey ? hiring.ranking?.results.find((r) => r.rank === 1)?.candidate.id : undefined;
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
        onJob ? (
          <JobChecklist hiring={hiring} job={onJob.job} />
        ) : page === "jobs" && !place.id ? (
          <JobFiltersPanel lists={hiring.lists} filters={jobFilters} onFilters={setJobFilters} />
        ) : page === "candidates" ? (
          <CandidateFilters hiring={hiring} filters={filters} onFilters={setFilters} />
        ) : null,
      )}

      {page === "dashboard" && (
        <DashboardPage
          hiring={hiring}
          onOpenJob={(id) => go(`jobs/${id}`)}
          onOpenCandidate={(id) => {
            select(id);
            go("candidates");
          }}
        />
      )}
      {page === "jobs" && !place.id && <JobsPage hiring={hiring} filters={jobFilters} onOpen={(id) => go(`jobs/${id}`)} />}
      {page === "jobs" && place.id === "new" && <JobFormPage key="new" hiring={hiring} job={null} onDone={(id) => go(id ? `jobs/${id}` : "jobs")} />}
      {item && place.action === "edit" && <JobFormPage key={item.job.id} hiring={hiring} job={item.job} onDone={() => go(`jobs/${item.job.id}`)} />}
      {onJob && (
        <JobPage
          key={onJob.job.id}
          hiring={hiring}
          item={onJob}
          roles={user.roles}
          openId={open?.id ?? null}
          onSelect={select}
          onMove={moveTo}
          onOpenAssistant={() => setAssistantOpen(true)}
          onDeleted={() => go("jobs")}
        />
      )}
      {placeJob && !item && (
        <main className="page">
          <Messages hiring={hiring} />
          {!hiring.busy && (
            <div className="empty">
              <p>
                This job no longer exists. <a href="#jobs">Back to all jobs</a>
              </p>
            </div>
          )}
        </main>
      )}
      {page === "lists" && <ListsPage hiring={hiring} roles={user.roles} />}
      {page === "candidates" && (
        <CandidatesPage hiring={hiring} roles={user.roles} filters={filters} openId={open?.id ?? null} onSelect={select} onOpenAssistant={() => setAssistantOpen(true)} />
      )}
      {page === "my-work" && <MyWorkPage />}
      {page === "users" && <UsersPage me={user} onMeChanged={onUserChanged} onDataChanged={() => void hiring.change(async () => {})} />}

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
