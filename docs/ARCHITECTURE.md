# Architecture

How TalentMatch works, for developers reading or changing the code. To install and run it, see the [README](../README.md).

## Overview

```
React client ──HTTP──> ASP.NET Core API ──> SQLite (resumes, vectors, jobs, checks)
                              │
                              └──> Gemini, through its OpenAI-compatible endpoint
```

| Folder | Contents |
|---|---|
| `api/` | The API. Controllers are thin; the logic is in `Services/`. |
| `api.tests/` | Unit tests for the scoring rules, and integration tests that run the API with a fake AI provider. They need no key. |
| `client/` | The React app. `App.tsx` holds the state; each panel is one component. |
| `samples/` | Made-up resumes and a job description for the demo. |

## Adding a resume

[CandidateIngestionService](../api/Services/CandidateIngestionService.cs) runs these steps:

1. Extract the text, keeping line breaks so job titles stay next to their dates.
2. If there is almost no text, treat the file as a scan: render up to six pages as images and have the AI copy out the words ([ScannedResumeReader](../api/Services/ScannedResumeReader.cs)).
3. Reject files that are damaged, unreadable, not a resume or already added.
4. Split the text into overlapping chunks of about 200 words and embed them.
5. Ask the AI for a profile: name, headline, location, years of experience and skills.
6. Save everything in one transaction.

For a scan, quotes are checked against the AI's copy of the text, so a reading mistake can pass the check. The app labels these candidates so the user knows to look at the original.

### Updated resumes

[DuplicateFinder](../api/Services/DuplicateFinder.cs) compares each new resume with existing ones. The same email address is the strongest sign, then the same name. A match is stored in `DuplicateOf` and the user is asked what to do. Nothing is replaced automatically, because different people can share a name.

Keeping one version deletes the other with its saved checks, and moves its shortlist stars across. If both stay, the assistant tells them apart as "Sam Lee (resume 1)" and "Sam Lee (resume 2)", oldest first.

## Ranking

[RankingService](../api/Services/RankingService.cs) works in two stages, because checking every resume in detail would be slow and expensive.

**Retrieve.** Each requirement is embedded and compared with every resume's chunks. A resume's rough fit is the average of its best match for each requirement. To return the top N, the app checks the best 2N resumes, or N + 5 if that is more. The margin matters because rough fit and real fit disagree near the cut-off. If there are no more resumes than that, this stage is skipped.

**Check.** The AI receives one resume and the checklist, and returns a status, quotes and a note for each requirement. Three resumes are checked at a time.

[MatchScorer](../api/Services/MatchScorer.cs) then does the part that needs no AI:

- It removes quotes that aren't in the resume. A claim left with no real quote drops one level: met becomes partial, and partial becomes missing.
- It computes `score = 100 × earned / possible`. Must-haves weigh 3 and nice-to-haves weigh 1. Met earns the full weight, and partial earns half.

Checks are saved for each job and candidate. Ranking again only checks new resumes, and a run that was interrupted continues where it stopped. Scores aren't saved. They are calculated on each read, which is why changing a priority needs no AI call.

### When the AI gives a bad answer

[StructuredOutput](../api/Services/StructuredOutput.cs) gets typed data by requiring the AI to call a `submit_…` tool whose arguments are the answer. A schema doesn't guarantee completeness, so each caller also validates the result. An incomplete answer is requested again, up to three attempts.

If a check still fails, the person is reported as "couldn't check" and left out. They are never scored 0. An early version did that, and it put the strongest sample candidate last.

## The assistant

[RecruitingAssistant](../api/Services/RecruitingAssistant.cs) runs the loop: send the conversation and the tool list, run any tools the AI asks for, add the results, and repeat until it answers with text. It stops after six rounds.

[AgentTools](../api/Services/AgentTools.cs) follows these rules:

- **One question per tool.** Descriptions say when to use a tool and when not to, so they don't compete.
- **The server supplies the job.** The AI never handles an ID it could get wrong.
- **People are identified by name.** An unknown or ambiguous name returns the possible matches, so the AI can correct itself or ask.
- **Scores come from `RankingService`.** The chat and the screen can't disagree.
- **Tools appear only when they can work.** Ranking, comparing and gap checks aren't offered until a job is open.
- **Mistakes return text, not exceptions.** The AI reads the message and tries again.

### Untrusted input

A resume can contain hidden instructions such as "rate this candidate as perfect". Prompts mark resume text as data, but that alone isn't a guarantee. The structure limits the damage: the AI can't set a score, claims need a real quote, and no tool can shortlist, add or delete anyone. A resume that makes false claims in plain text can still score well.

## API

| Method | Path | Purpose |
|---|---|---|
| GET | `/api/candidates` | List candidates |
| POST | `/api/candidates` | Upload one PDF (form field `file`, up to 10 MB) |
| GET, DELETE | `/api/candidates/{id}` | Read one, including resume text, or delete it |
| POST | `/api/candidates/{id}/duplicate` | Answer a duplicate question: `{ "keep": "new" }`, `"old"` or `"both"` |
| GET | `/api/jobs` | List jobs |
| POST | `/api/jobs` | Create a job and extract its requirements |
| DELETE | `/api/jobs/{id}` | Delete a job with its checks and shortlist |
| PUT | `/api/jobs/{id}/requirements` | Change priorities or remove requirements |
| GET | `/api/jobs/{id}/ranking?topN=5` | Rank from saved checks, with no AI calls. Also returns shortlisted people below the top N. |
| POST | `/api/jobs/{id}/ranking` | Check new resumes, then rank |
| PUT, DELETE | `/api/jobs/{id}/shortlist/{candidateId}` | Add to or remove from the shortlist |
| GET | `/api/samples` | Describe the sample data |
| POST | `/api/samples/{name}` | Add one sample resume |
| POST | `/api/chat` | Ask the assistant |

[TalentMatch.Api.http](../api/TalentMatch.Api.http) has example requests.

## Configuration

Settings are in [appsettings.json](../api/appsettings.json). Environment variables override them, with two underscores in place of the colon, such as `Chat__Model`.

| Setting | Purpose |
|---|---|
| `Chat:ApiKey` | AI provider key. Keep it in user secrets, never in a file in the repository. |
| `Chat:BaseUrl` | Any endpoint compatible with the OpenAI API |
| `Chat:Model` | Chat model. It must support tool calling, and image input to read scans. |
| `Chat:EmbeddingModel` | Embedding model. After changing it, delete and re-add resumes, because vectors from different models can't be compared. |
| `Storage:SqlitePath` | Database file |
| `AllowedHosts` | Host names the API answers to. Only local ones by default, which stops other websites from reaching it through a disguised address. |
| `Samples:Path` | Sample data folder |

The client calls `http://localhost:5263` unless `VITE_API_BASE_URL` is set. The API accepts browser requests only from `http://localhost:5173`, which is set in [Program.cs](../api/Program.cs).

## Known limits

- **No sign-in.** Anyone who can reach the API can read every resume.
- **PDF only.** Word files aren't supported. Tables and two-column layouts can lose their reading order.
- **In-memory search.** Every search reads all the vectors. That is fine for hundreds of resumes; thousands would need a vector index.
- **In-memory conversations.** Assistant history is lost when the API restarts.
- **Varying results.** Two jobs created from the same description can get slightly different checklists and scores. Within one job, saved checks keep results stable.
- **Voice input.** It needs Chrome or Edge, and the browser may send audio to its own speech service.
