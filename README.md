# TalentMatch

Paste a job description, add resumes, and get the top candidates with the evidence behind every score.

![Ranked candidates for a job, with one candidate's evidence open](docs/images/workspace.png)

TalentMatch turns a job description into a checklist of must-haves and nice-to-haves, checks each resume against it, and quotes the resume for every requirement it marks as met. An assistant answers follow-up questions such as "compare these two" or "what should I ask in the interview?"

Built with ASP.NET Core 10, React 19, SQLite and the Gemini API. There is no AI framework: retrieval, the agent loop and the tool calls are plain C#.

## Features

- **Job checklist:** requirements are read from the job description and marked must-have or nice-to-have. You can change a priority or remove a requirement.
- **Top-N ranking:** show the best 3, 5, 10 or 20 candidates, each scored out of 100.
- **Evidence:** see the status, a short explanation and resume quotes for every requirement.
- **Assistant:** search, compare people and prepare interview questions by typing or speaking. It can read answers aloud.
- **Shortlist:** star candidates separately for each job.
- **Resume library:** upload several PDFs at once, including scans, and reuse them for any number of jobs.
- **Duplicates:** an identical resume is rejected. If a new one looks like an updated version, you choose which to keep.

## How it works

1. **Read.** Each PDF is converted to text, split into chunks and embedded. The AI extracts a short profile.
2. **Retrieve.** When there are many resumes, embeddings pick out the most promising ones for the job.
3. **Check.** The AI judges each of those resumes one requirement at a time (met, partly met or not shown) and quotes its evidence.
4. **Score.** C# code checks that the quotes really appear in the resume, then calculates the score.

The AI never sets a score. Must-haves count three times as much as nice-to-haves and a partial match counts half, so you can trace every point. Changing a priority re-ranks everyone instantly with no AI calls.

## The assistant

![The assistant comparing two candidates](docs/images/assistant.png)

The assistant chooses between five tools. You can expand any answer to see which ones it used and what they returned.

| Tool | Answers |
|---|---|
| `search_candidates` | Who has this skill or experience? |
| `get_candidate_profile` | What has this person done? |
| `rank_candidates` | Who are the best matches for this job? |
| `compare_candidates` | How do these two or three people differ? |
| `get_candidate_gaps` | What is missing, and what should I ask about? |

None of them can shortlist, add or delete anyone. Those decisions stay with the user.

## Run it

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), [Node.js](https://nodejs.org) 24 or later, and a [Gemini API key](https://aistudio.google.com/apikey).

Store the key outside the repository:

```bash
dotnet user-secrets set "Chat:ApiKey" "<your-key>" --project api
```

On Windows, run `run.cmd`. It starts both servers and opens the app.

On any system, use two terminals:

```bash
cd api
dotnet run
```

```bash
cd client
npm install
npm run dev
```

Then open http://localhost:5173 and choose **Use sample data**. It loads eight made-up resumes and a job description. Select **Find top candidates** to rank them.

Free Gemini keys have a per-minute limit. The app waits and retries when it reaches it, so the first run can take a minute or two.

Run the tests with `dotnet test`. They use a fake AI provider, so they need no key.

## Responsible use

- **Privacy:** resume text is sent to the AI provider, and so are page images when a resume is a scan. Those can include a photo. Use real resumes only with permission, and check the provider's data terms, especially on free plans.
- **Bias:** names, email addresses and phone numbers are hidden from the AI during scoring. Schools, locations and other clues are not, so this reduces bias but doesn't remove it.
- **Judgement:** the AI can misread a resume. Treat a ranking as a starting point, and have a person make the decision.

This is a demo for one user on their own machine. It has no sign-in, so don't put it on the public internet as it is.

## More

[Architecture](docs/ARCHITECTURE.md) explains the design, the API and how to change the AI model.
