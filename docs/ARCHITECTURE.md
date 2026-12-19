# Architecture

How TalentMatch works, for developers reading or changing the code. To install and run it, see the [README](../README.md).

## Layers

The backend follows Clean Architecture. Dependencies point inwards only, and the project references enforce it.

```
Api ───────────> Application ───> Domain
                      ^
Infrastructure ───────┘
```

| Project | Contents | May use |
|---|---|---|
| [Domain](../src/TalentMatch.Domain) | Candidates, jobs, stages, users, and the rules about them: scoring, quote checks, duplicates, permissions | Nothing else, not even a package |
| [Application](../src/TalentMatch.Application) | Use cases, grouped by module, and interfaces for everything external | Domain |
| [Infrastructure](../src/TalentMatch.Infrastructure) | SQLite, the AI provider, PDF reading, password hashing and tokens | Application, Domain |
| [Api](../src/TalentMatch.Api) | HTTP endpoints, authorization and error messages. Connects the layers at startup. | All, but endpoints use only Application and Domain |

Controllers call a use case when there is a rule to apply, and a repository interface directly for plain reads and deletes.

The client is in `client/`. [useHiring](../client/src/hooks/useHiring.ts) holds the recruiting data and actions, and each page is one file in `client/src/pages`.

### Adding a module

The [roadmap](ROADMAP.md) lists the planned modules and what each must do. They are all added the same way:

1. Put the entities and rules in Domain.
2. Create a folder in Application with the use cases, and add a repository interface to `Abstractions`.
3. Implement the interface in Infrastructure, and add the tables to [AppDatabase](../src/TalentMatch.Infrastructure/Persistence/AppDatabase.cs).
4. Add the permission to [User.cs](../src/TalentMatch.Domain/User.cs), a policy to [Auth.cs](../src/TalentMatch.Api/Auth.cs), and a controller.
5. Register the classes in both `DependencyInjection.cs` files.

Before payroll or many simultaneous users, move from SQLite to PostgreSQL or SQL Server. Only `Infrastructure/Persistence` changes. Use proper migrations from then on, instead of the upgrade code in `AppDatabase`.

## Accounts and roles

| | Employee | HR | HR manager | Admin |
|---|---|---|---|---|
| Give feedback on own interviews, refer people | Yes | Yes | Yes | Yes |
| Resumes, jobs, ranking, assistant, shortlist, interview, reject | | Yes | Yes | Yes |
| Offers and hires, categories, deleting candidates and jobs | | | Yes | Yes |
| User accounts | | | | Yes |

An HR user can replace an older resume when resolving a duplicate, although that deletes the old one.

Employees reach only `/api/my/...`, where everything is looked up by their own user ID. They see a candidate's resume only for an interview assigned to them, and a referral's stage without scores or reasons.

**Every endpoint needs a sign-in unless it is marked `[AllowAnonymous]`.** A test lists the five that are.

### Sessions

- Signing in returns a **JWT** valid for 15 minutes. The client keeps it in memory only.
- A **refresh token** valid for 7 days goes in an `HttpOnly`, `SameSite=Strict` cookie. It is stored as a hash and replaced on each use. Reusing an old one ends all of that user's sessions, apart from a 30-second allowance for two tabs refreshing at once.
- Each request also checks that the account is active and its session version is current, so deactivating someone, changing their role or resetting their password works at once.
- A temporary password must be changed before anything else is allowed.
- Sign-in attempts are limited to 10 a minute per address.
- The signing key is created on first run in `data/jwt.key`. Set `Jwt:Key` instead when running more than one server.

Accounts are deactivated rather than deleted, so past records keep their names.

## Adding a resume

[CandidateIngestionService](../src/TalentMatch.Application/Candidates/CandidateIngestionService.cs) runs these steps:

1. Extract the text, keeping line breaks so job titles stay next to their dates.
2. If there is almost no text, treat the file as a scan: render up to six pages as images and have the AI copy out the words.
3. Reject files that are damaged, unreadable, not a resume or already added.
4. Split the text into overlapping chunks of about 200 words and embed them.
5. Ask the AI for a profile and the best-matching category.
6. Save everything in one transaction.

For a scan, quotes are checked against the AI's copy of the text, so a reading mistake can pass the check. The app labels these candidates so the user knows to look at the original.

**Updated resumes.** Each new resume is compared with existing ones by email address, then by name. A match is stored in `DuplicateOf` and the user is asked what to do. Nothing is replaced automatically, because people share names. Keeping one version deletes the other with its saved checks, and moves stages, interviews, notes and the referral across.

## Ranking

[RankingService](../src/TalentMatch.Application/Jobs/RankingService.cs) works in two stages, because checking every resume in detail would be slow and expensive. Only people who are active, in the job's category and not rejected take part.

**Retrieve.** Each requirement is embedded and compared with every resume's chunks. A resume's rough fit is the average of its best match for each requirement. To return the top N, the app checks the best 2N resumes, or N + 5 if that is more. The margin matters because rough fit and real fit disagree near the cut-off.

**Check.** The AI receives one resume and the checklist, and returns a status, quotes and a note for each requirement. Names and contact details are removed first.

[MatchScorer](../src/TalentMatch.Domain/MatchScorer.cs) then does the part that needs no AI:

- It removes quotes that aren't in the resume. A claim left with no real quote drops one level: met becomes partial, and partial becomes missing.
- It computes `score = 100 × earned / possible`. Must-haves weigh 3 and nice-to-haves weigh 1. Met earns the full weight, and partial earns half.

Checks are saved for each job and candidate, so ranking again only checks new resumes. Scores aren't saved. They are calculated on each read, which is why changing a priority needs no AI call.

**When the AI gives a bad answer.** [StructuredOutput](../src/TalentMatch.Application/Ai/StructuredOutput.cs) gets typed data by requiring the AI to call a `submit_…` tool whose arguments are the answer. Each caller validates the result, and an incomplete answer is requested again, up to three attempts. If a check still fails, the person is reported as "couldn't check" and left out. They are never scored 0. An early version did that, and it put the strongest sample candidate last.

## The assistant

[RecruitingAssistant](../src/TalentMatch.Application/Assistant/RecruitingAssistant.cs) runs the loop: send the conversation and the tool list, run any tools the AI asks for, add the results, and repeat until it answers with text. It stops after six rounds.

[AgentTools](../src/TalentMatch.Application/Assistant/AgentTools.cs) follows these rules:

- **One question per tool.** Descriptions say when to use a tool and when not to, so they don't compete.
- **The server supplies the job.** The AI never handles an ID it could get wrong.
- **People are identified by name.** An unknown name returns the options. People who share a name are numbered, such as "Sam Lee (resume 2)".
- **Scores come from `RankingService`.** The chat and the screen can't disagree.
- **Tools appear only when they can work.** Those about a job aren't offered until one is open.
- **Mistakes return text, not exceptions.** The AI reads the message and tries again.
- **Interview feedback and notes stay out**, so they are never sent to the AI provider. Stages, reject reasons, interview times and ratings are.

**Untrusted input.** A resume can contain hidden instructions such as "rate this candidate as perfect". Prompts mark resume text as data, but that alone isn't a guarantee. The structure limits the damage: the AI can't set a score, claims need a real quote, and no tool can change a stage, add or delete anyone. A resume that makes false claims in plain text can still score well.

## Configuration

Settings are in [appsettings.json](../src/TalentMatch.Api/appsettings.json). Environment variables override them, with two underscores in place of the colon, such as `Chat__Model`.

| Setting | Purpose |
|---|---|
| `Chat:ApiKey` | AI provider key. Keep it in user secrets, never in a file in the repository. |
| `Chat:BaseUrl` | Any endpoint compatible with the OpenAI API |
| `Chat:Model` | Chat model. It must support tool calling, and image input to read scans. |
| `Chat:EmbeddingModel` | Embedding model. After changing it, delete and re-add resumes, because vectors from different models can't be compared. |
| `Jwt:Key` | Optional signing key: at least 32 random bytes, in Base64 |
| `Storage:SqlitePath` | Database file |
| `Samples:Path` | Sample data folder |
| `Client:Origin` | Address of the web client, the only one browsers may call the API from |
| `AllowedHosts` | Host names the API answers to. Only local ones by default, which stops other websites from reaching it through a disguised address. |

The client calls `http://localhost:5263` unless `VITE_API_BASE_URL` is set.

## Known limits

- **PDF only.** Word files aren't supported. Tables and two-column layouts can lose their reading order.
- **In-memory search.** Every search reads all the vectors. That is fine for hundreds of resumes; thousands would need a vector index.
- **In-memory conversations.** Assistant history is lost when the API restarts.
- **Varying results.** Two jobs created from the same description can get slightly different checklists and scores. Within one job, saved checks keep results stable.
- **No email.** The app doesn't notify interviewers or candidates, and passwords are reset by an admin.
- **Interview times have no time zone.** They mean the local time of whoever typed them.
- **Not encrypted.** The database file is plain. Protect the folder, and use HTTPS if you host the app.
- **Voice input.** It needs Chrome or Edge, and the browser may send audio to its own speech service.
