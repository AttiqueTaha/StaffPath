# Roadmap

The aim is one app that runs all HR work in a small company, from the first job advert to the last payslip, with as little typing as possible. Today that work is spread over spreadsheets, templates, shared folders and a separate time tracker. This document says what each module must do.

It must suit any kind of company, not only software firms. Each company runs its own copy with its own database.

| Order | Module | Replaces |
|---|---|---|
| Done | Ranking, hiring stages, interviews, accounts and roles | Resume folders sorted by hand |
| Done | [Job portal and company lists](#1-job-portal) | Job description files, one resume folder per role |
| 2 | [Interview process and email](#2-interview-process-and-email) | Interview trackers, score sheets, emails written by hand |
| 3 | [Employees and documents](#3-employees-and-documents) | Employee list, contract files, checklists |
| 4 | [Time, leave and attendance](#4-time-leave-and-attendance) | A separate time tracker, leave sheet, time sheets |
| 5 | [Payroll](#5-payroll) | Monthly pay workbook, fines, loans, raises, payslips |
| 6 | [Company finance](#6-company-finance) | Monthly income and cost workbook |

Each module depends on the ones before it. Payroll needs employees, leave and hours.

## What gets automated

Each piece of information is entered once and moves on by itself:

1. A resume sent for a job is read, sorted and ranked.
2. Booking an interview sends the invitation. Finishing the score sheet suggests the next step.
3. Moving someone to Hired creates their employee record, contract and onboarding checklist.
4. Their job type sets their leave, how their hours count and how they are paid.
5. Tracked hours and approved leave fill in the pay run.
6. An approved pay run makes the payslips and adds the salaries to the company's costs.

**People still decide.** The app prepares offers, rejections, raises, fines and payments, and a person approves each one. The AI never makes these decisions.

## Rules for every module

- **Nothing about one company is fixed in the code.** Lists, amounts, limits and wording are settings that the company manages in the app.
- **Salaries, bank details, identity numbers, fines and loans are confidential.** Only roles that need them can read them, and the API enforces it. Employees see only their own.
- **None of that data goes to the AI provider.**
- **Money is stored as whole units or decimals, never floating point,** with its currency.
- **Past records don't change.** A later raise or a new rule must not alter an earlier payslip.
- **Every change to pay, leave or status records who did it and when.**
- **Real company files never go in this repository.** Tests use made-up people.

## Company lists

A spreadsheet column often mixes several things, such as departments with job titles, or job types with reasons for leaving. Each gets its own list, so it can be filtered, counted and given its own settings.

| List | Says | Examples | Status |
|---|---|---|---|
| Categories | What kind of work someone does | Nurse, Accountant | Done |
| Departments | Where a job sits in the company | Finance, Sales | Done. A head of department comes with module 3. |
| Job types | The terms someone is employed on | Full-time, Hourly, Internship | Done. Leave, time and pay settings come with modules 4 and 5. |
| Job titles | What one employee is called | Finance Manager | Module 3 |
| Reasons for leaving | Why someone left | Resigned, Laid off, Internship completed | Module 3 |
| Leave types | What kind of day off | Annual, sick, casual | Module 4 |
| Fine rules | What can be deducted, and how much | | Module 5 |

## 1. Job portal

Done. The [architecture guide](ARCHITECTURE.md#jobs) explains how it works.

- A list of jobs with search, and filters for status, category and department. Create, edit, put on hold and close.
- Applicants, referrals and people from the library, in any combination, with everyone's source shown.
- A maximum budget that only the hiring team can see.
- Categories, departments and job types that the company manages itself.

Later: a public careers page, where people apply by themselves.

## 2. Interview process and email

- **Email** from the company's own domain, through any mail provider: interview invitations, changes and reminders, account invitations and password resets go out automatically. Offers and rejections are written from a template and wait until a person reads and sends them. The mail password is stored outside the repository.
- **Rounds:** HR, then one or more technical rounds, then a final HR round. The company defines its standard rounds once. Each new job starts with them and can add, remove or reorder its own.
- **Scorecards:** a template per kind of round, with criteria and a maximum score for each. The total is calculated. Each round has a pass mark, and the app suggests Next round, Hold or Reject. A person confirms it.
  - HR example: communication, knowledge, relevant experience, stability, salary fit, cultural fit, problem-solving, learning attitude and overall impression.
  - Technical example: technical skills, system design, communication, problem-solving, teamwork and cultural fit.
- **Who sees scores:** interviewers see each other's scores and feedback only after giving their own. The hiring team sees everything.
- **Question lists** per job or category, with the answers recorded.
- **More candidate details:** current and expected salary, agreed salary, notice period, earliest start, preferred hours and LinkedIn. Salaries are visible to the same people as the job's budget, with a warning when the expected salary is above it. They are kept apart from the candidate in the same way as the budget.
- **A manual level** (top, medium, low) next to the AI score, so a person's judgement is kept separately.
- **More outcomes:** on hold, "consider in future", and whether the final email was sent.
- **Do not hire:** HR can suggest it, and an HR manager or admin decides. It needs a reason and a review date, and records who set it and when. HR sees a warning if the person applies again. Never shown to the AI.

## 3. Employees and documents

**Records.** Moving someone to Hired creates an employee from their candidate record and the job, so nothing is typed twice. Fields: employee ID, contact details, identity number, date of birth, department, job title, manager, start date, contracted hours, skills and bank details.

**One permanent ID per person.** It doesn't include the job type, because that can change.

**Job type and status are separate.**

- Job types come from the company's list, such as full-time, fixed part-time, retainer hourly, potential hourly (no guaranteed hours), fixed project or internship.
- Statuses: onboarding, probation, active, notice period, left. Leaving records a reason from the company's list.

**Departments** get a head, who approves leave and hours for their team.

**Documents.** Contract, signed contract, identity document, education, previous experience letter, resume. Each has a type and who may see it, and the app shows which are missing.

**Templates.** Contract per job type, welcome document, experience letter and reference letter, filled in from the employee's record. Unfilled fields block the document from being issued. Templates never contain passwords.

**Checklists.**

- Onboarding: accounts, tools, documents, policies and introductions.
- Off-boarding: resignation and documents, handover, removing access, returning equipment, finance clearance, exit interview and wrap-up. Someone can't be marked as left while required items are open.

**Raises.** Old and new salary or hourly rate, effective date, reason, who approved it and when.

## 4. Time, leave and attendance

**Time tracking** replaces the separate tracker, so hourly staff record their work in the same app that pays them.

- Start and stop a timer, or enter hours by hand, with the project or task and a short note.
- The timer keeps running if the page closes, and one person can't run two at once. A timer left running is flagged, not paid without a check.
- A weekly sheet per person: hours per day against the contracted hours. The employee submits it, and their manager approves it or sends it back.
- Approved hours are locked and go to the pay run. Corrections are recorded with who made them and why.
- Hours from an old tracker can be imported once.
- Reports per person, project and month.

**To decide: how to verify hours.** Approval by a manager needs only the web app. Screenshots or activity levels need a separate program on each employee's computer. They also record private information, so they need a clear policy, the employee's consent and a check of local law. Start without them.

**Leave.**

- **Types:** annual, sick, casual and awarded (extra days given by a manager). Entitlement, pay (full, half or none), notice period and longest run depend on the job type.
- **Requests:** pending, approved or not approved. The balance is entitled minus approved, and is always calculated. Awarded days record who approved them.
- **Public holidays:** a yearly calendar used by time tracking, leave and payroll.

**Attendance.** Start and end times for those who need it. This is optional.

## 5. Payroll

**A pay run per month.** Draft, reviewed, approved, paid. The run supplies the month, working days and public holidays to every calculation, so they can't be left at last month's values. An approved run is locked, and corrections go into the next one.

**Calculation by pay basis.** Each job type has one, and its rates, percentages and limits are settings.

| Pay basis | Pay before extras |
|---|---|
| Monthly salary | Monthly salary, less unpaid or half-paid leave |
| Retainer hourly | Hours worked × rate, plus paid public holidays, plus a retainer fee as a percentage of normal monthly pay |
| Hourly | Hours worked × rate, plus paid public holidays |
| Fixed project | Milestones and advances |

For hourly staff, with the hours taken from approved time sheets:

```
expected hours = working days × contracted hours per day
extra hours    = max(hours worked − expected hours, 0) + hours requested by the company
awarded hours  = extra hours × bonus share        (a share of 0.5 pays extra hours at 1.5×)
```

For everyone: `final pay = pay before extras + awarded pay + bonus − deductions − fines`. Bonuses and deductions need a reason.

**Fines.** A rule list per department with code, amount and description. A fine records the person, date, rule and reason, can be disputed, and can be waived for a listed exemption. Check local labour law before deducting fines, because it may limit them or require notice.

**Loans and advances.** Amount, reason and repayments. Repayments are proposed in each pay run, and the balance is always calculated.

**Payslips.** A PDF per person from a template, emailed and available in their own area. Payment date and proof of transfer are stored with it.

**Final settlement.** Last hours, unused leave, loans, fines and bonuses for someone leaving, linked to their off-boarding checklist.

Use PostgreSQL or SQL Server with proper migrations, and encrypted backups, before this module holds real data.

## 6. Company finance

- Income per source, such as freelance platforms or direct clients, in its own currency with that month's exchange rate.
- Salaries come from approved pay runs. Other costs have a category, department and description.
- Net result, an optional donation as a percentage of it, and a comparison between months.
- Later: profit per project, using the tracked hours.

## Roles to add

| Role | Needs | Added with |
|---|---|---|
| Manager | Leave requests and hours for their own team | Module 4 |
| Finance | Pay runs, loans, payslips and company finance, without access to hiring | Module 5 |
| Executive | Final approval of offers, raises, awarded leave and pay runs | Module 3 |

One person can already hold several roles. Nobody should be the only approver of their own pay, raise or leave.
