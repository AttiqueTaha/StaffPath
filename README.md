# TalentMatch

Paste a job description, add resumes, and get the top candidates with the evidence behind every score.

![Ranked candidates for a job, with one candidate's evidence open](docs/images/workspace.png)

TalentMatch is a hiring app. It turns a job description into a checklist, ranks resumes against it with quoted evidence, and follows each person from shortlist to hire. An assistant answers questions such as "compare these two" or "what should I ask in the interview?"

Built with ASP.NET Core 10 in a Clean Architecture, React 19, SQLite and the Gemini API. There is no AI framework: retrieval, the agent loop and the tool calls are plain C#.

## Features

- **Ranking with evidence:** requirements are read from the job description, and every one marked as met is backed by a quote from the resume.
- **Hiring stages:** Shortlisted, Interview, Offer, Hired or Rejected with a reason, separately for each job.
- **Interviews and notes:** plan interviews, collect feedback and ratings, and see a history of every decision.
- **Categories:** the AI sorts resumes into categories such as .NET or Data & AI. You can edit the list and limit a job to one category.
- **Bulk actions:** change the stage, category or active status of many people at once, export them to Excel, or delete them.
- **Assistant:** search, compare people and prepare interview questions by typing or speaking.
- **Resume library:** reads scans, rejects identical files, and asks which to keep when a resume looks like an updated version.
- **Roles:** Admin, HR manager, HR and Employee. Employees see only their own interviews and the people they referred.
- **Dashboard:** progress per job, upcoming interviews and feedback that is still missing.

## How it works

1. **Read.** Each PDF is converted to text, split into chunks and embedded. The AI extracts a short profile.
2. **Retrieve.** When there are many resumes, embeddings pick out the most promising ones for the job.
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

1. Create the admin account. Only the first visit offers this.
2. On **Candidates**, choose **Use sample data** to load eight made-up resumes.
3. On **Jobs**, choose **Find top candidates**. The sample job description is already filled in.
4. To try the other roles, choose **Add demo users** on the **Users** page. It adds one account per role.

Free Gemini keys have a per-minute limit. The app waits and retries when it reaches it, so the first run can take a minute or two.

Run the tests with `dotnet test`. They use a fake AI provider, so they need no key.

## Responsible use

- **Privacy:** resume text is sent to the AI provider, and so are page images when a resume is a scan. Those can include a photo. Use real resumes only with permission, and check the provider's data terms, especially on free plans.
- **Bias:** names, email addresses and phone numbers are hidden from the AI during scoring. Schools, locations and other clues are not, so this reduces bias but doesn't remove it.
- **Access:** interview feedback and notes are never sent to the AI provider. Stages, reject reasons and ratings are, when you ask the assistant about progress.
- **Judgement:** the AI can misread a resume. Treat a ranking as a starting point, and have a person make the decision.

Before hosting it anywhere, use HTTPS, set `AllowedHosts` and `Client:Origin`, and read the known limits in the architecture guide. The database file isn't encrypted.

## More

- [Architecture](docs/ARCHITECTURE.md) explains the design and how to change the AI model.
- [Roadmap](docs/ROADMAP.md) describes the next modules: job portal, employees, leave, payroll and finance.
