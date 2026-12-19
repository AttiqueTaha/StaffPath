import type { Candidate, CandidateDetail, ChatResponse, DuplicateChoice, Job, Ranking, Requirement, SampleSet } from "../types";

const API_BASE = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5263";

// The API reports failures as RFC 7807 problem details ({ title, detail, status }) or as a bare
// string such as "Give the job a title.". Anything else, such as a framework 500, has no text
// worth showing, so it gets a generic message.
async function errorMessage(res: Response): Promise<string> {
  const text = await res.text();
  try {
    const body: unknown = JSON.parse(text);
    if (typeof body === "string") return body;
    if (body && typeof body === "object" && "detail" in body && typeof body.detail === "string") return body.detail;
  } catch {
    if (text && text.length < 300) return text;
  }
  return `Something went wrong on the server (error ${res.status}).`;
}

async function request<T>(method: string, path: string, body?: object | FormData): Promise<T> {
  const isForm = body instanceof FormData;
  let res: Response;
  try {
    res = await fetch(`${API_BASE}/api${path}`, {
      method,
      headers: body && !isForm ? { "Content-Type": "application/json" } : undefined,
      body: body && (isForm ? body : JSON.stringify(body)),
    });
  } catch {
    throw new Error("Can't reach the server. Check that the API is running.");
  }
  if (!res.ok) throw new Error(await errorMessage(res));
  return (res.status === 204 ? undefined : await res.json()) as T;
}

export const api = {
  listCandidates: () => request<Candidate[]>("GET", "/candidates"),
  getCandidate: (id: string) => request<CandidateDetail>("GET", `/candidates/${id}`),
  deleteCandidate: (id: string) => request<void>("DELETE", `/candidates/${id}`),
  resolveDuplicate: (id: string, keep: DuplicateChoice) => request<void>("POST", `/candidates/${id}/duplicate`, { keep }),
  uploadResume: (file: File) => {
    const form = new FormData();
    form.append("file", file);
    return request<Candidate>("POST", "/candidates", form);
  },

  getSamples: () => request<SampleSet>("GET", "/samples"),
  addSample: (name: string) => request<Candidate>("POST", `/samples/${encodeURIComponent(name)}`),

  listJobs: () => request<Job[]>("GET", "/jobs"),
  createJob: (title: string, description: string) => request<Job>("POST", "/jobs", { title, description }),
  deleteJob: (id: string) => request<void>("DELETE", `/jobs/${id}`),
  updateRequirements: (id: string, requirements: Requirement[]) =>
    request<Job>("PUT", `/jobs/${id}/requirements`, { requirements }),

  savedRanking: (jobId: string, topN: number) => request<Ranking>("GET", `/jobs/${jobId}/ranking?topN=${topN}`),
  rank: (jobId: string, topN: number) => request<Ranking>("POST", `/jobs/${jobId}/ranking`, { topN }),
  setShortlisted: (jobId: string, candidateId: string, on: boolean) =>
    request<void>(on ? "PUT" : "DELETE", `/jobs/${jobId}/shortlist/${candidateId}`),

  ask: (question: string, jobId: string | null, conversationId: string | null) =>
    request<ChatResponse>("POST", "/chat", { question, jobId, conversationId }),
};
