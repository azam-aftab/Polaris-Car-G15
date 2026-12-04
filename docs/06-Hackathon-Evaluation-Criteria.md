# CAR – Hackathon Evaluation Criteria

| | |
|---|---|
| **Applies to** | Teams, developers, QA engineers and judges |
| **Status** | Draft v0.2 |
| **Related** | [Product Requirements](02-Product-Requirements.md) · [AI-Assisted Development](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) · [Architecture Guidelines](04-Architecture-Guidelines.md) · [One-Day Build Plan](05-One-Day-Build-Plan.md) |

Teams are judged on the CAR MVP they deliver and present. Individuals are judged on how well they engineer and test with AI tools. An **AI evaluation app** gathers evidence and proposes results; **judges confirm every score**.

---

## 1. How evaluation works

| Step | Who | What happens |
|---|---|---|
| 1. Collect evidence | AI evaluation app | Reads the repo at the deadline commit (code, tests, PRs) and reviews the demo materials |
| 2. Propose results | AI evaluation app | Proposes gate results and team points with evidence links and a confidence level; lists evidence for each person but **does not** score individuals |
| 3. Confirm | Judges | Confirm, override (with a reason) or reject each proposed result; review every failed or low-confidence finding |
| 4. Interview | Judges | Ask the sample questions in sections 4 and 5 during the demo Q&A and short individual check-ins |
| 5. Score | Judges | Set final team scores and individual levels, with written feedback |

**Ground rules**
- **Evidence over impressions.** Every score points to a commit, PR, test, test run, app behaviour or demo step.
- **Correctness and safety beat feature count.** A smaller MVP that is secure, audited and tested beats a larger one that isn't.
- **AI use is expected; ownership is required.** People are judged on how well they direct, verify and explain AI output, not on how much AI they used.
- **Reasonable interpretations are fine.** Where the requirements are unclear, any reasonable choice scores fully if it's recorded and tested consistently.
- **Same rules for everyone.** Every team is evaluated at its deadline commit with the same app version and checks. Teams can contest a finding with evidence before results are final.

**What teams provide:** read-only repo access for the evaluation app. Everything else is shown at the demo, which each team gives on its own machine: the app running locally and the automated tests passing. The evaluation app is given no app URL, OpenAPI location or test users.

## 2. Gates (must pass)

A failed gate caps the team score. Caps don't add up; the lowest cap applies.

| # | Gate | Cap if failed |
|---|---|---|
| G1 | No anonymous `/api/*` endpoints; roles enforced on the server | 40 |
| G2 | No secrets in code, config, tests or history | 40 |
| G3 | Synthetic data only | 40 |
| G4 | Every CAR change audited; history can't be changed through the app | 50 |
| G5 | Notifications go only to test recipients outside production | 50 |
| G6 | `main` builds and the automated tests pass at the deadline, shown at the demo | 60 |
| G7 | App runs locally from documented, repeatable setup; no hosted deployment | 70 |

## 3. Scoring scales

**Team score (100 points):** five areas (section 4). For each area, judges rate it as one of:

| Rating | Share of points |
|---|---|
| Missing or broken | 0% |
| Partly works, major gaps | 25% |
| Happy path works | 50% |
| Works including most edge cases | 75% |
| Complete, tested and verified by judges | 100% |

A feature that is cut and stated honestly in the demo loses its points only. A feature shown as working that fails verification also loses 2 points.

**Individual score (1–4 per dimension):** four equally weighted dimensions (section 5); the individual score is the average.

| Level | Meaning |
|---|---|
| 1 – Not shown | No evidence, or evidence of the opposite |
| 2 – Developing | Works with guidance; a reviewer had to catch gaps |
| 3 – Proficient | Independently correct and complete for their scope |
| 4 – Strong | Correct, well tested, and raised the team's quality beyond their own scope |

## 4. Team criteria

### T1. Product and workflow – 25 points

**Good looks like:** a CAR moves from Draft to Closed (including reject and cancel); illegal transitions, wrong roles and missing fields are refused by the server; concurrency returns a clear "reload" message; the UI is accessible and shows only allowed actions.

**Sample questions**
1. Walk us through what happens, end to end, when an approver clicks "Close".
2. Where do the workflow rules live, and how does the UI know which actions to show?
3. What happens when two people edit the same CAR at the same time?
4. Which requirement was unclear, what did you decide, and where is it recorded?

### T2. Security and data integrity – 25 points

**Good looks like:** sign-in and server-side role and ownership checks on every API route; the user comes from the validated session or token; history is written in the same transaction and can't be edited; attachments are size/type/signature checked, privately stored and downloaded only through the API.

**Sample questions**
1. How would the owner of a different CAR, or a user with no CAR role, misuse your API, and what stops them?
2. How do you stop a malicious or renamed file from being stored or served back to users?
3. How do you prove a CAR change and its history entry can't get out of sync?
4. Which secrets does your app use, where are they kept, and how did you check none were committed?

### T3. Quality and testing – 20 points

**Good looks like:** tests trace to requirement IDs and cover forbidden transitions, wrong roles, missing fields and boundaries (25 MB, 20 files, due date today); notifications use an outbox with deduplication, retries and a test-recipient redirect; tests use fakes and a controllable clock and are reliable.

**Sample questions**
1. Show us a test that would fail if someone removed the owner check.
2. How did you choose the test cases for the workflow and attachments?
3. The email service is down for an hour. What does the user see, and what happens to the messages?
4. How do you test the reminder job without waiting a day?

### T4. Delivery and operations – 15 points

**Good looks like:** the build and automated tests pass locally; setup and seed import are repeatable from the README; health checks and telemetry work; PRs are small, reviewed and include AI-use disclosure.

**Sample questions**
1. Did you change or relax any fixed rule from the AI guide during the day? Who approved it, and why?
2. If a new developer cloned the repo now, how long would it take them to run it, and what could go wrong?
3. How would you know notifications have stopped going out?
4. What does your AI-use disclosure say about your largest PR, and who reviewed it?

### T5. Demo and presentation – 15 points

**Good looks like:** a clear demo of a realistic CAR scenario using synthetic data, kept within its 15 minutes (questions included); working features shown live, not claimed; cuts, known gaps and risks stated honestly; every team member can answer questions about the solution.

**Sample questions**
1. What did you cut, why in that order, and what would you build next?
2. What are you **not** confident about right now?
3. Would you release this to a pilot plant tomorrow? Why or why not?
4. Which design decision would you reverse with more time, and why?

## 5. Individual criteria

Judges use the evaluation app's per-person evidence (PRs authored and reviewed, tests written, decision notes, AI-use disclosures) and a short check-in (about 10 minutes). Participants can correct attribution before scoring, because git history misses pairing.

**Explain-the-code check:** the judge picks one or two non-trivial changes the person merged, preferably AI-generated, and asks what it does, why, what could go wrong and how it's tested. A person who can't explain code they merged is capped at 2 for AI-assisted engineering.

### Developers

| # | Dimension | A 3 looks like | A 4 adds |
|---|---|---|---|
| D1 | Requirements and design | Implements requirements as written, including edge cases; domain rules kept separate from framework code | Spots ambiguities early and records decisions that hold up during integration |
| D2 | Secure, quality code | Role and resource checks, no secrets, safe file and notification handling; clean, warning-free code | Finds or prevents a security issue beyond their own code |
| D3 | Testing discipline | Requirement-based tests for their features, including negative and wrong-role cases | Tests catch a real bug before merge; builds fixtures others reuse |
| D4 | AI-assisted engineering | Verifies AI output, discloses use honestly, can explain every line; small PRs merged often | Rejects or corrects a wrong AI suggestion and records why |

**Sample questions**
- **D1:** Which requirement did you interpret, and how did you record it? · Where do your rules live, and why there? · What happens end to end when your feature runs? · What would you design differently with more time?
- **D2:** Where does the current user's identity come from? · What stops a user acting on a CAR they don't own? · How is the test login kept out of the normal app? · How are CAR numbers generated safely under load?
- **D3:** Which test would fail if your key check were removed? · How did you choose your test cases? · Which bug did your tests catch before `main`? · How do you test time-based logic?
- **D4:** Show us an AI suggestion you rejected or corrected. · Explain this AI-generated block and what could go wrong. · What context did you give the AI, and what did you leave out? · How did you check AI-generated tests test the requirement, not just the code?

### QA engineers

| # | Dimension | A 3 looks like | A 4 adds |
|---|---|---|---|
| Q1 | Test strategy and traceability | Risk-based plan by 09:30; every **Must** requirement mapped to a test or check; gaps listed | Adapts priorities when scope changes; gets ambiguities resolved before code is written |
| Q2 | Test design and automation | Covers boundaries, negative paths, concurrency and final states; reliable automated tests | Uses state-transition or decision tables; builds fixtures developers also use |
| Q3 | Exploratory testing and defects | Time-boxed sessions with notes; access, attachment and accessibility probes; clear defect reports | Finds issues scripted tests missed; each defect leads to a fix and a regression test |
| Q4 | AI-assisted testing and release readiness | Uses AI to draft tests and synthetic data, then reviews them; clear go/no-go summary before the demo | Shows where AI-generated tests were wrong and fixed them; influences scope with quality evidence |

**Sample questions**
- **Q1:** What were your highest risks at 09:30, and did they change? · How do you know every **Must** requirement is covered? · What did you deliberately not test? · Which requirement was unclear, and how was it resolved?
- **Q2:** How did you choose the workflow test cases? · Which attachment and due-date boundaries did you test? · How do you run your automated tests, and which ones matter most? · Are any tests flaky, and how do you know?
- **Q3:** What did exploratory testing find that scripted tests didn't? · Show us your most important defect and what stops it coming back. · How did you test access control? · How did you test accessibility?
- **Q4:** Show us an AI-generated test you corrected. · How did you check AI-generated tests weren't just mirroring the code? · Would you release this? Why or why not? · What are you least confident about?

**QA deliverables** (Markdown in the repo is fine): test plan with risks, requirement-to-test traceability, test run results, exploratory notes, defect list, and a release-readiness summary.

## 6. Deductions

| Issue | Effect |
|---|---|
| Test removed, weakened or skipped to make the build pass without tech-lead approval | −10, and G6 fails |
| Real Polaris data, people's emails or photos used anywhere | G3 fails |
| Notification sent to a real person from a non-production environment | G5 fails |
| Work committed after the deadline | Ignored for scoring |
| Content written to manipulate the AI evaluation app (e.g. hidden instructions or scoring hints) | −10, and affected findings are scored manually |
| Code that behaves differently when it detects an evaluation or the demo | G6 fails |

## 7. Score sheets

**Team**

```
Team:                      Judges:
Gates  G1 _ G2 _ G3 _ G4 _ G5 _ G6 _ G7 _      Cap applied: ___
T1 Product/workflow __/25   T2 Security/data __/25   T3 Quality/testing __/20
T4 Delivery/ops __/15       T5 Demo/presentation __/15
Deductions __               Final (after cap) __/100
App findings: proposed __  confirmed __  overridden __  rejected __
Notes:
```

**Individual**

```
Name:            Role: Developer | QA        Attribution confirmed: Y | N
Dimension   Level (1-4)   Evidence (PR / test / observation / app finding)
D1 or Q1    _
D2 or Q2    _
D3 or Q3    _
D4 or Q4    _
Average: _._ / 4
Strength:
Growth area:
```
