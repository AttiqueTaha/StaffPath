# StaffPath

Create a job, add the resumes you receive, and get the top candidates with the evidence behind every score.

![Ranked candidates for a job, with one candidate's evidence open](docs/images/workspace.png)

StaffPath follows people through a company, starting with hiring. It turns a job description into a checklist, ranks resumes against it with quoted evidence, and follows each person from shortlist to hire. An assistant answers questions such as "compare these two" or "what should I ask in the interview?"

Hiring is the first part of a complete HR system for small companies of any kind. The [roadmap](docs/ROADMAP.md) describes the rest: employees, time tracking, leave, payroll and finance. Each company runs its own copy with its own database.

Built with ASP.NET Core 10 in a Clean Architecture, React 19, SQLite and the Gemini API. There is no AI framework: retrieval, the agent loop and the tool calls are plain C#.

## Features

- **Job portal:** a list of jobs with search and filters. Create, edit, put on hold and close them. Each job has its own applicants, ranking and stages.
- **Who is ranked:** each job ranks its applicants, its referrals, people from chosen categories of your library, or any combination. It shows how many AI checks a ranking can use before you start it. Everyone's source is shown.
- **Confidential budget:** an optional maximum per job that only the hiring team can see. It is never sent to employees or the AI.
- **Company lists:** your own categories, departments and job types. Add, rename, merge or delete them at any time. Nothing is fixed in the code.
- **Ranking with evidence:** requirements are read from the job description, and every one marked as met is backed by a quote from the resume.
- **Hiring stages:** Shortlisted, Interview, Offer, Hired or Rejected with a reason, separately for each job.
- **Interviews and notes:** plan interviews, collect feedback and ratings, and see a history of every decision.
- **Sorting:** the AI suggests a category and a seniority for each resume. You can correct both, and filter candidates by several categories at once.
- **Search and filters:** on jobs, candidates, the people in a job, company lists and users.
- **Bulk actions:** change the stage, category, seniority or active status of many people, add them to a job at once, export them to Excel, or delete them.
- **Assistant:** search, compare people and prepare interview questions by typing or speaking.
- **Resume library:** reads scans, rejects identical files, and asks which to keep when a resume looks like an updated version.
- **Roles:** Admin, HR manager, HR and Employee, and one person can have several. Employees see only their own interviews and referrals, and choose an open job when they refer someone, or leave that to HR.
- **Dashboard:** progress per open job, upcoming interviews and feedback that is still missing.

![The list of jobs with its filters](docs/images/jobs.png)

## How it works

1. **Read.** Each PDF is converted to text, split into chunks and embedded. The AI extracts a short profile.
2. **Retrieve.** When many people are being ranked, embeddings pick out the most promising ones for the job.
3. **Check.** The AI judges each of those resumes one requirement at a time (met, partly met or not shown) and quotes its evidence.
4. **Score.** C# code checks that the quotes really appear in the resume, then calculates the score.

The AI never sets a score. Must-haves count three times as much as nice-to-haves and a partial match counts half, so you can trace every point. Changing a priority re-ranks everyone instantly with no AI calls.

## The assistant

![The assistant comparing two candidates](docs/images/assistant.png)

The assistant chooses between six tools. You can expand any answer to see which ones it used and what they returned.

| Tool | Answers |
|---|---|
| `search_candidates` | Who has this skill or experience? |
| `get_candidate_profile` | What has this person done? |
| `rank_candidates` | Who are the best matches for this job? |
| `compare_candidates` | How do these two or three people differ? |
| `get_candidate_gaps` | What is missing, and what should I ask about? |
| `get_hiring_status` | Who is at which stage, and when are the interviews? |

None of them can change a stage, or add or delete anyone. Those decisions stay with the user.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), [Node.js](https://nodejs.org) 24 or later, and a [Gemini API key](https://aistudio.google.com/apikey).

Store the key outside the repository:

```bash
dotnet user-secrets set "Chat:ApiKey" "<your-key>" --project src/TalentMatch.Api
```

On Windows, run `run.cmd`. It starts both servers and opens the app.

On any system, use two terminals:

```bash
cd src/TalentMatch.Api
dotnet run
```

```bash
cd client
npm install
npm run dev
```

Then open http://localhost:5173:

1. Create the admin account. Only the first visit offers this, and it asks for the setup code shown in the API window.
2. On **Company lists**, choose a starter list for each tab, or type your own.
3. On **Jobs**, choose **Use sample data**. It creates a job with eight made-up applicants and ranks them.
4. To try the other roles, choose **Add demo users** on the **Users** page. It adds one account per role. **Add demo referrals** then adds three made-up people referred by them.

Free Gemini keys have a per-minute limit. The app waits and retries when it reaches it, so the first run can take a minute or two.

Run the tests with `dotnet test`. They use a fake AI provider, so they need no key.

## Responsible use

- **Privacy:** resume text is sent to the AI provider, and so are page images when a resume is a scan. Those can include a photo. Use real resumes only with permission, and check the provider's data terms, especially on free plans.
- **Budgets:** the maximum budget has its own table and its own address in the API, so it can't be sent along with a job by accident. Job descriptions do go to the AI and are shown to employees, so keep confidential details out of them.
- **Bias:** names, email addresses and phone numbers are hidden from the AI during scoring. Schools, locations and other clues are not, so this reduces bias but doesn't remove it.
- **Access:** interview feedback and notes are never sent to the AI provider. Stages, reject reasons and ratings are, when you ask the assistant about progress.
- **Judgement:** the AI can misread a resume. Treat a ranking as a starting point, and have a person make the decision.

Before hosting it anywhere, use HTTPS, set `AllowedHosts` and `Client:Origin`, and read the known limits in the architecture guide. The database file isn't encrypted.

## More

- [Architecture](docs/ARCHITECTURE.md) explains the design and how to change the AI model.
- [Roadmap](docs/ROADMAP.md) describes the next modules: the interview process, employees, time tracking, leave, payroll and finance.
