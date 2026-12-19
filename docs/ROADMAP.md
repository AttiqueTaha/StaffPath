# Roadmap

TalentMatch covers hiring today. The aim is a complete HR system for a small company that now runs on spreadsheets, templates and shared folders. This document says what each module must do, based on how that work is done by hand.

Amounts, limits and wording differ between companies, so the app stores them as settings and never in code.

| Order | Module | Replaces |
|---|---|---|
| Done | Ranking, hiring stages, interviews, accounts and roles | Resume folders sorted by hand |
| 1 | [Job portal](#1-job-portal) | Job description files, one resume folder per role |
| 2 | [Interview process](#2-interview-process) | Interview trackers and score sheets |
| 3 | [Employees and documents](#3-employees-and-documents) | Employee list, contract files, checklists |
| 4 | [Leave and attendance](#4-leave-and-attendance) | Leave sheet, time sheets |
| 5 | [Payroll](#5-payroll) | Monthly pay workbook, fines, loans, raises, payslips |
| 6 | [Company finance](#6-company-finance) | Monthly income and cost workbook |

Each module depends on the ones before it. Payroll needs employees, leave and hours.

## Rules for every module

- **Salaries, bank details, identity numbers, fines and loans are confidential.** Only roles that need them can read them, and the API enforces it. Employees see only their own.
- **None of that data goes to the AI provider.**
- **Money is stored as whole units or decimals, never floating point,** with its currency.
- **Past records don't change.** A later raise or a new rule must not alter an earlier payslip.
- **Every change to pay, leave or status records who did it and when.**
- **Real company files never go in this repository.** Tests use made-up people.

## 1. Job portal

- A list of jobs with search, and filters for status and category. Create, edit, put on hold and close.
- Fields: title, description, category, department, location, remote or on-site, employment type, hours, number of openings, closing date, hiring manager, and status (Draft, Open, On hold, Closed). Only open jobs accept resumes.
- Categories are role names, such as .NET Developer or WordPress Developer. Candidates can be filtered by one or more.
- Resumes are uploaded to a job and take its category. People can also be added from the library, and one person can apply for several jobs.
- Each job chooses who is ranked: applicants, referrals, the library, or any combination.
- A maximum budget, visible to the hiring team only. It is separate from any salary shown in a future public advert.

Later: a public careers page.

## 2. Interview process

- **Rounds:** HR, then one or more technical rounds, then a final HR round. A job can define its own.
- **Scorecards:** a template per kind of round, with criteria and a maximum score for each. The total is calculated.
  - HR example: communication, knowledge, relevant experience, stability, salary fit, cultural fit, problem-solving, learning attitude and overall impression.
  - Technical example: technical skills, system design, communication, problem-solving, teamwork and cultural fit.
- **Question lists** per job or category, with the answers recorded.
- **More candidate details:** current and expected salary, agreed salary, notice period, earliest start, preferred hours and LinkedIn.
- **A manual level** (top, medium, low) next to the AI score, so a person's judgement is kept separately.
- **More outcomes:** on hold, "consider in future", and whether the final email was sent.
- **Do not hire:** a restricted flag that needs a reason, an author and a review date. Never shown to the AI.

## 3. Employees and documents

**Records.** Moving someone to Hired creates an employee from their candidate record, so nothing is typed twice. Fields: employee ID, contact details, identity number, date of birth, department, job title, manager, start date, contracted hours, skills and bank details.

**One permanent ID per person.** It doesn't include the employment type, because that can change.

**Employment type and status are separate.**

- Types: full-time, fixed part-time, retainer hourly, potential hourly (no guaranteed hours), fixed project, internship.
- Statuses: onboarding, probation, active, notice period, left. Leaving records the reason: resigned, laid off, internship completed or dismissed.

**Documents.** Contract, signed contract, identity document, education, previous experience letter, resume. Each has a type and who may see it, and the app shows which are missing.

**Templates.** Contract per employment type, welcome document, experience letter and reference letter, filled in from the employee's record. Unfilled fields block the document from being issued. Templates never contain passwords.

**Checklists.**

- Onboarding: accounts, tools, documents, policies and introductions.
- Off-boarding: resignation and documents, handover, removing access, returning equipment, finance clearance, exit interview and wrap-up. Someone can't be marked as left while required items are open.

**Raises.** Old and new salary or hourly rate, effective date, reason, who approved it and when.

## 4. Leave and attendance

- **Leave types:** annual, sick, casual and awarded (extra days given by a manager). Entitlement, pay (full, half or none), notice period and longest run depend on the employment type.
- **Requests:** pending, approved or not approved. The balance is entitled minus approved, and is always calculated. Awarded days record who approved them.
- **Public holidays:** a yearly calendar used by leave, attendance and payroll.
- **Hours:** per day, entered by hand or imported from a time tracker. Tracker screenshots aren't stored.
- **Attendance:** start and end times for those who need it. This is optional.

## 5. Payroll

**A pay run per month.** Draft, reviewed, approved, paid. The run supplies the month, working days and public holidays to every calculation, so they can't be left at last month's values. An approved run is locked, and corrections go into the next one.

**Calculation by employment type.** Rates, percentages and limits are settings.

| Type | Pay before extras |
|---|---|
| Full-time | Monthly salary, less unpaid or half-paid leave |
| Retainer hourly | Hours worked × rate, plus paid public holidays, plus a retainer fee as a percentage of normal monthly pay |
| Potential hourly | Hours worked × rate, plus paid public holidays |
| Fixed project | Milestones and advances |

For hourly staff:

```
expected hours = working days × contracted hours per day
extra hours    = max(hours worked − expected hours, 0) + hours requested by the company
awarded hours  = extra hours × bonus share        (a share of 0.5 pays extra hours at 1.5×)
```

For everyone: `final pay = pay before extras + awarded pay + bonus − deductions − fines`. Bonuses and deductions need a reason.

**Fines.** A rule list per department with code, amount and description. A fine records the person, date, rule and reason, can be disputed, and can be waived for a listed exemption. Check local labour law before deducting fines, because it may limit them or require notice.

**Loans and advances.** Amount, reason and repayments. Repayments are proposed in each pay run, and the balance is always calculated.

**Payslips.** A PDF per person from a template, available in their own area. Payment date and proof of transfer are stored with it.

**Final settlement.** Last hours, unused leave, loans, fines and bonuses for someone leaving, linked to their off-boarding checklist.

Use PostgreSQL or SQL Server with proper migrations, and encrypted backups, before this module holds real data.

## 6. Company finance

- Income per source, such as freelance platforms or direct clients, in its own currency with that month's exchange rate.
- Salaries come from approved pay runs. Other costs have a category, department and description.
- Net result, an optional donation as a percentage of it, and a comparison between months.
- Later: profit per project.

## Roles to add

| Role | Needs |
|---|---|
| Finance | Pay runs, loans, payslips and company finance, without access to hiring |
| Manager | Leave requests, hours and fines for their own team |
| Executive | Final approval of offers, raises, awarded leave and pay runs |

One person can hold more than one role in a small company, so users will need several roles instead of one. Nobody should be the only approver of their own pay, raise or leave.
