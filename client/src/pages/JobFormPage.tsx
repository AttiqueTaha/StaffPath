import { useEffect, useState } from "react";
import type { FormEvent, ReactNode } from "react";
import { api } from "../api/client";
import { ListSelect } from "../components/ListSelect";
import { Messages } from "../components/Messages";
import { errorText, PAY_PERIOD_LABEL, SENIORITY_LABEL, WORK_MODE_LABEL } from "../format";
import { EMPTY_JOB } from "../hooks/useHiring";
import type { Hiring } from "../hooks/useHiring";
import type { Job, JobDetails, PayPeriod } from "../types";

const CURRENCIES = Intl.supportedValuesOf("currency");

const options = (labels: Record<string, string>) =>
  Object.entries(labels).map(([value, label]) => (
    <option key={value} value={value}>
      {label}
    </option>
  ));

// Creates a job, or edits the one given. Rendered with a key, so it starts fresh for each job.
export function JobFormPage({ hiring, job, onDone }: { hiring: Hiring; job: Job | null; onDone: (jobId: string | null) => void }) {
  // Null until the budget has been read: saving without it would remove it.
  const [form, setForm] = useState<JobDetails | null>(job ? null : EMPTY_JOB);
  const [amount, setAmount] = useState("");
  const [currency, setCurrency] = useState("");
  const [period, setPeriod] = useState<PayPeriod>("month");
  const [managers, setManagers] = useState<{ id: string; name: string }[]>([]);
  const [problem, setProblem] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const { lists, busy } = hiring;

  useEffect(() => {
    let current = true;
    const fail = (e: unknown) => current && setProblem(errorText(e));
    api.listInterviewers().then((people) => current && setManagers(people), fail);
    if (job)
      api.getBudget(job.id).then((budget) => {
        if (!current) return;
        setForm({ ...EMPTY_JOB, ...Object.fromEntries(Object.entries(job).filter(([key]) => key in EMPTY_JOB)), budget });
        if (!budget) return;
        setAmount(String(budget.amount));
        setCurrency(budget.currency);
        setPeriod(budget.period);
      }, fail);
    return () => {
      current = false;
    };
    // The form is only filled in once. Later changes to the job must not overwrite what is being typed.
    // oxlint-disable-next-line react/exhaustive-deps
  }, []);

  if (!form)
    return (
      <main className="page">
        {problem ? <p className="notice error">{problem}</p> : <p className="status">Loading…</p>}
      </main>
    );

  const set = (change: Partial<JobDetails>) => setForm({ ...form, ...change });
  const text = (key: "location" | "hours", label: string, placeholder: string) => (
    <label>
      {label}
      <input value={form[key] ?? ""} maxLength={100} placeholder={placeholder} onChange={(e) => set({ [key]: e.target.value })} />
    </label>
  );

  async function save(e: FormEvent<HTMLFormElement>) {
    e.preventDefault();
    const asDraft = (e.nativeEvent as SubmitEvent).submitter?.getAttribute("value") === "draft";
    const details = { ...form!, budget: amount ? { amount: Number(amount), currency, period } : null };
    setSaving(true);
    const id = job ? ((await hiring.updateJob(job.id, details)) ? job.id : null) : await hiring.createJob(details, asDraft);
    setSaving(false);
    if (id) onDone(id);
  }

  const group = (title: string, children: ReactNode, hint?: string) => (
    <section>
      <h2>{title}</h2>
      {hint && <p className="muted">{hint}</p>}
      <div className="fields">{children}</div>
    </section>
  );

  const descriptionChanged = job !== null && form.description !== job.description;

  return (
    <main className="page">
      <header>
        <h1>{job ? `Edit ${job.title}` : "New job"}</h1>
      </header>
      <Messages hiring={hiring} />
      {problem && <p className="notice error">{problem}</p>}

      <form className="job-form" onSubmit={(e) => void save(e)}>
        <div className="fields">
          <label className="wide">
            Title
            <input value={form.title} maxLength={120} required placeholder="Senior Accountant" onChange={(e) => set({ title: e.target.value })} />
          </label>
          <label className="wide">
            Description
            <textarea rows={12} value={form.description} minLength={40} maxLength={20000} required placeholder="Paste the full job description, including required and preferred skills." onChange={(e) => set({ description: e.target.value })} />
            <small>The AI reads this to make the checklist, and employees see it when they refer someone. Leave out anything confidential, such as the budget.</small>
            {descriptionChanged && <small className="reason">The checklist stays as it is. To replace it, use “Read again from the description” on the job afterwards.</small>}
          </label>
        </div>

        {group("The role", (
          <>
            <label>
              Category
              <ListSelect items={lists.categories} value={form.categoryId} none="Any" onChange={(categoryId) => set({ categoryId })} />
              <small>Resumes uploaded to this job get it.</small>
            </label>
            <label>
              Seniority
              <select value={form.seniority ?? ""} onChange={(e) => set({ seniority: (e.target.value || null) as JobDetails["seniority"] })}>
                <option value="">Not set</option>
                {options(SENIORITY_LABEL)}
              </select>
            </label>
            <label>
              Department
              <ListSelect items={lists.departments} value={form.departmentId} none="Not set" onChange={(departmentId) => set({ departmentId })} />
            </label>
            <label>
              Job type
              <ListSelect items={lists.jobTypes} value={form.jobTypeId} none="Not set" onChange={(jobTypeId) => set({ jobTypeId })} />
            </label>
            {text("hours", "Hours", "40 a week")}
            {text("location", "Location", "Lahore")}
            <label>
              Workplace
              <select value={form.workMode} onChange={(e) => set({ workMode: e.target.value as JobDetails["workMode"] })}>
                {options(WORK_MODE_LABEL)}
              </select>
            </label>
          </>
        ), "Change the choices under Company lists.")}

        {group("Hiring", (
          <>
            <label>
              Openings
              <input type="number" min={1} max={999} required value={form.openings || ""} onChange={(e) => set({ openings: e.target.valueAsNumber || 0 })} />
            </label>
            <label>
              Closing date
              <input type="date" value={form.closingDate ?? ""} onChange={(e) => set({ closingDate: e.target.value || null })} />
              <small>The last day people can be added. Optional.</small>
            </label>
            <label>
              Hiring manager
              <ListSelect items={managers} value={form.hiringManagerId} none="Not decided" onChange={(hiringManagerId) => set({ hiringManagerId })} />
            </label>
          </>
        ))}

        {group("Maximum budget", (
          <>
            <label>
              Amount
              <input type="number" min="0.01" step="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} />
            </label>
            <label>
              Currency
              <input list="currencies" value={currency} required={amount !== ""} maxLength={3} pattern="[A-Za-z]{3}" title="Three letters, such as USD" placeholder="USD" onChange={(e) => setCurrency(e.target.value.toUpperCase())} />
              <datalist id="currencies">
                {CURRENCIES.map((c) => (
                  <option key={c} value={c} />
                ))}
              </datalist>
            </label>
            <label>
              Period
              <select value={period} onChange={(e) => setPeriod(e.target.value as PayPeriod)}>
                {options(PAY_PERIOD_LABEL)}
              </select>
            </label>
          </>
        ), "Optional. Only HR, HR managers and admins can see it. It is never sent to the AI, interviewers or people who refer someone.")}

        <div className="form-actions">
          <button type="submit" className="primary" value="save" disabled={saving || busy !== null}>
            {job ? "Save changes" : "Create and open"}
          </button>
          {!job && (
            <button type="submit" className="outline" value="draft" disabled={saving || busy !== null}>
              Save as draft
            </button>
          )}
          <button type="button" className="text-button" disabled={saving} onClick={() => onDone(job?.id ?? null)}>
            Cancel
          </button>
        </div>
      </form>
    </main>
  );
}
