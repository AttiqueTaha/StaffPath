import type * as T from "../types";

const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5263";

// The JWT lives only in this variable, never in storage, so a script injected into the page
// can't find one left behind. After a reload, the httpOnly refresh cookie gets a new one.
let accessToken: string | null = null;
let refreshing: Promise<T.Session> | null = null;
let onSignedOut = () => {};

export const setSignedOutHandler = (handler: () => void) => (onSignedOut = handler);

// The API reports failures as RFC 7807 problem details ({ title, detail, status }) or as a bare
// string. Anything else, such as a framework 500, has no text worth showing.
async function errorMessage(res: Response): Promise<string> {
  const text = await res.text();
  try {
    const body: unknown = JSON.parse(text);
    if (typeof body === "string") return body;
    if (body && typeof body === "object" && "detail" in body && typeof body.detail === "string") return body.detail;
  } catch {
    if (text && text.length < 300) return text;
  }
  if (res.status === 403) return "Your role doesn't allow this.";
  return `Something went wrong on the server (error ${res.status}).`;
}

async function send(method: string, path: string, body?: object): Promise<Response> {
  const isForm = body instanceof FormData;
  const headers: Record<string, string> = {};
  if (body && !isForm) headers["Content-Type"] = "application/json";
  if (accessToken) headers.Authorization = `Bearer ${accessToken}`;
  try {
    return await fetch(`${API_BASE}/api${path}`, {
      method,
      headers,
      credentials: path.startsWith("/auth/") ? "include" : "omit",
      body: body && (isForm ? body : JSON.stringify(body)),
    });
  } catch {
    throw new Error("Can't reach the server. Check that the API is running.");
  }
}

async function read<R>(res: Response): Promise<R> {
  if (!res.ok) throw new Error(await errorMessage(res));
  return (res.status === 204 ? undefined : await res.json()) as R;
}

async function startSession(path: string, body?: object): Promise<T.Session> {
  const session = await read<T.Session>(await send("POST", path, body));
  accessToken = session.accessToken;
  return session;
}

// Requests that fail together share one refresh.
function refresh(): Promise<T.Session> {
  refreshing ??= startSession("/auth/refresh").finally(() => (refreshing = null));
  return refreshing;
}

async function request<R>(method: string, path: string, body?: object): Promise<R> {
  let res = await send(method, path, body);
  if (res.status === 401) {
    try {
      await refresh();
    } catch (e) {
      accessToken = null;
      onSignedOut();
      throw e;
    }
    res = await send(method, path, body);
  }
  return read<R>(res);
}

function pdf(file: File, fields: Record<string, string> = {}): FormData {
  const form = new FormData();
  for (const [name, value] of Object.entries(fields)) form.append(name, value);
  form.append("file", file);
  return form;
}

export const auth = {
  needsSetup: async () => (await read<{ needsSetup: boolean }>(await send("GET", "/auth/status"))).needsSetup,
  setup: (code: string, name: string, email: string, password: string) => startSession("/auth/setup", { code, name, email, password }),
  login: (email: string, password: string) => startSession("/auth/login", { email, password }),
  // Null when nobody is signed in.
  resume: () => refresh().catch(() => null),
  changePassword: async (currentPassword: string, newPassword: string) => {
    const session = await request<T.Session>("POST", "/auth/password", { currentPassword, newPassword });
    accessToken = session.accessToken;
    return session;
  },
  logout: async () => {
    await send("POST", "/auth/logout");
    accessToken = null;
  },
};

export const api = {
  listCandidates: () => request<T.Candidate[]>("GET", "/candidates"),
  getResumeText: async (id: string) => (await request<{ resumeText: string }>("GET", `/candidates/${id}`)).resumeText,
  uploadResume: (file: File) => request<T.Candidate>("POST", "/candidates", pdf(file)),
  deleteCandidates: (ids: string[]) => request<void>("POST", "/candidates/delete", { ids }),
  setCategory: (ids: string[], categoryId: string | null) => request<void>("PUT", "/candidates/category", { ids, categoryId }),
  setActive: (ids: string[], active: boolean) => request<void>("PUT", "/candidates/active", { ids, active }),
  setSeniority: (ids: string[], seniority: T.Seniority | null) => request<void>("PUT", "/candidates/seniority", { ids, seniority }),
  // At most four people at a time.
  categorize: (ids: string[]) => request<{ categorized: number }>("POST", "/candidates/categorize", { ids }),
  resolveDuplicate: (id: string, keep: T.DuplicateChoice) => request<void>("POST", `/candidates/${id}/duplicate`, { keep }),

  getRecord: (id: string) => request<T.HiringRecord>("GET", `/candidates/${id}/record`),
  addNote: (id: string, text: string) => request<void>("POST", `/candidates/${id}/notes`, { text }),
  deleteNote: (id: string) => request<void>("DELETE", `/notes/${id}`),
  listInterviewers: () => request<{ id: string; name: string }[]>("GET", "/interviewers"),
  addInterview: (jobId: string, details: T.InterviewDetails) => request<void>("POST", `/jobs/${jobId}/interviews`, details),
  updateInterview: (id: string, details: T.InterviewDetails) => request<void>("PUT", `/interviews/${id}`, details),
  deleteInterview: (id: string) => request<void>("DELETE", `/interviews/${id}`),
  getDashboard: () => request<T.Dashboard>("GET", "/dashboard"),

  getLists: () => request<T.Lists>("GET", "/lists"),
  getStarters: (kind: T.ListKind) => request<Record<string, string[]>>("GET", `/lists/${kind}/starters`),
  addStarter: (kind: T.ListKind, name: string) => request<void>("POST", `/lists/${kind}/starters`, { name }),
  addListItem: (kind: T.ListKind, name: string) => request<T.ListItem>("POST", `/lists/${kind}`, { name }),
  renameListItem: (kind: T.ListKind, id: string, name: string) => request<void>("PUT", `/lists/${kind}/${id}`, { name }),
  mergeListItem: (kind: T.ListKind, id: string, intoId: string) => request<void>("POST", `/lists/${kind}/${id}/merge`, { intoId }),
  deleteListItem: (kind: T.ListKind, id: string) => request<void>("DELETE", `/lists/${kind}/${id}`),

  getSamples: () => request<T.SampleSet>("GET", "/samples"),
  addSample: (name: string, jobId: string) => request<T.Candidate>("POST", `/samples/${encodeURIComponent(name)}?jobId=${jobId}`),

  listJobs: () => request<T.JobListItem[]>("GET", "/jobs"),
  createJob: (details: T.JobDetails, asDraft: boolean) => request<T.Job>("POST", "/jobs", { details, asDraft }),
  updateJob: (id: string, details: T.JobDetails) => request<T.Job>("PUT", `/jobs/${id}`, details),
  setJobStatus: (id: string, status: T.JobStatus) => request<void>("PUT", `/jobs/${id}/status`, { status }),
  getBudget: async (id: string) => (await request<T.JobBudget | undefined>("GET", `/jobs/${id}/budget`)) ?? null,
  getJobHistory: (id: string) => request<T.JobEvent[]>("GET", `/jobs/${id}/history`),
  setRankedGroups: (id: string, groups: T.CandidateGroup[], libraryCategoryIds?: string[]) =>
    request<void>("PUT", `/jobs/${id}/ranked-groups`, { groups, libraryCategoryIds }),
  uploadToJob: (id: string, file: File) => request<T.Candidate>("POST", `/jobs/${id}/resumes`, pdf(file)),
  addApplicants: (id: string, ids: string[]) => request<{ added: number }>("POST", `/jobs/${id}/applicants`, { ids }),
  removeApplicants: (id: string, ids: string[]) => request<{ removed: number }>("POST", `/jobs/${id}/applicants/remove`, { ids }),
  rebuildRequirements: (id: string) => request<T.Job>("POST", `/jobs/${id}/requirements/rebuild`),
  deleteJob: (id: string) => request<void>("DELETE", `/jobs/${id}`),
  updateRequirements: (id: string, requirements: T.Requirement[]) =>
    request<T.Job>("PUT", `/jobs/${id}/requirements`, { requirements }),
  savedRanking: (jobId: string, topN: number) => request<T.Ranking>("GET", `/jobs/${jobId}/ranking?topN=${topN}`),
  rank: (jobId: string, topN: number) => request<T.Ranking>("POST", `/jobs/${jobId}/ranking`, { topN }),
  setStage: (jobId: string, ids: string[], stage: T.Stage, reason: string | null) =>
    request<void>("PUT", `/jobs/${jobId}/stage`, { ids, stage, reason }),

  ask: (question: string, jobId: string | null, conversationId: string | null) =>
    request<T.ChatResponse>("POST", "/chat", { question, jobId, conversationId }),

  listMyInterviews: () => request<T.Interview[]>("GET", "/my/interviews"),
  getMyInterview: (id: string) => request<T.MyInterview>("GET", `/my/interviews/${id}`),
  giveFeedback: (id: string, feedback: string, rating: number) =>
    request<void>("PUT", `/my/interviews/${id}/feedback`, { feedback, rating }),
  listMyReferrals: () => request<T.Referral[]>("GET", "/my/referrals"),
  listOpenJobs: () => request<T.OpenJob[]>("GET", "/my/jobs"),
  // Without a job, HR decides.
  refer: (jobId: string | null, file: File) => request<void>("POST", "/my/referrals", pdf(file, jobId ? { jobId } : {})),

  listUsers: () => request<{ users: T.User[]; demoAvailable: boolean }>("GET", "/users"),
  createUser: (user: { name: string; email: string; roles: T.Role[]; password: string }) => request<T.User>("POST", "/users", user),
  updateUser: (u: T.User) => request<void>("PUT", `/users/${u.id}`, { name: u.name, email: u.email, roles: u.roles, isActive: u.isActive }),
  deleteUser: (id: string) => request<void>("DELETE", `/users/${id}`),
  resetPassword: (id: string, password: string) => request<void>("PUT", `/users/${id}/password`, { password }),
  createDemoReferrals: () => request<{ added: number }>("POST", "/users/demo/referrals"),
  createDemoUsers: () => request<{ password: string; users: T.User[] }>("POST", "/users/demo"),
};
