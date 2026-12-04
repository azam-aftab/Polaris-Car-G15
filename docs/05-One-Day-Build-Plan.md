# CAR (Corrective Action Request) – 1-Day Build Plan

**Related:** [Product Vision](01-Product-Vision.md) · [Product Requirements](02-Product-Requirements.md) · [AI-Assisted Development](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) · [Architecture Guidelines](04-Architecture-Guidelines.md)

**Goal:** By the end of one working day, deliver a working CAR MVP running on a local/developer machine. A quality engineer can raise a CAR, attach evidence, assign an owner, and move it through a controlled workflow to closure with a full audit trail. Email and Teams notifications are demonstrated with test recipients, and open CARs show on a dashboard.

**Stack:** .NET 10 / C# 14, ASP.NET Core, EF Core 10, Angular 20+, .NET Aspire, local SQL Server or SQLite, attachment storage (local server files, or optionally Azure Blob via Azurite), Azure Communication Services (Email), Microsoft Teams via the Microsoft 365 Agents SDK, team-selected user sign-in and Application Insights. External services are integrations, not app hosting.

**Team assumption:** 4–5 developers in **three parallel streams** (section 7). Attachments and notifications don't fit into one day for a single pair; with fewer people, see the cut list in section 7.

---

## 1. Assumptions

| #   | Assumption                                                                                                                                                                                                                                                                                 | Why it matters                                                                           |
| --- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ---------------------------------------------------------------------------------------- |
| A1  | CAR means an internal **Corrective Action Request** for a nonconformance (8D-lite). It is not a supplier portal.                                                                                                                                                                           | Drives scope and roles.                                                                  |
| A2  | **Angular 20+ is the required UI framework.** Developers choose the API style, UI/UX design, component library and overall solution structure within the [AI-Assisted Development Guidelines and Guardrails](03-AI-Assisted-Development-Guidelines-and-Guardrails.md). | The UI framework is fixed; implementation choices remain open. |
| A3  | The team chooses **one** sign-in method for the local demo: Google (Gmail), personal Microsoft (Outlook.com), or local username and password. Application-managed CAR roles authorize users; Active Directory/Entra user sign-in is out of scope. A test authentication handler is for isolated tests only, not the normal app or demo. | The chosen sign-in method, test users and role grants must be ready for the demo. |
| A4  | The app runs on the developer machine with a local SQL Server or SQLite database and local attachment storage (server files, or optionally Azure Blob via Azurite). | No hosted application deployment is required. |
| A5  | **Email** is sent with Azure Communication Services using its Azure-managed sender domain for the MVP. | Avoids DNS work on the day. Check that mail filtering accepts it. |
| A6  | **Teams** notifications are sent as Adaptive Cards to one CAR channel using the **Microsoft 365 Agents SDK**. Slack and Discord are not supported alternatives. | Teams card events are listed in FR-41 of the Product Requirements. |
| A7  | In dev/test, **all email is redirected** to an allow-listed test mailbox, and Teams posts go to a test channel.                                                                                                                                                                            | Synthetic data must never reach real people.                                             |
| A8  | All demo data is synthetic; use the 20 snapshots in [`car-seed.csv`](../data/car-seed.csv).                                                                                                                                                                                               | Required for compliance and a repeatable demo.                                           |

## 2. Before the build day: software installation

Install this software before the day. The plan assumes no other preparation; the build day covers the work in sections 3 and 7.

- [ ] .NET 10 SDK, Node.js, Aspire workload/templates and, if using containers for local services, Docker installed.
- [ ] SQL Server or SQLite installed, and Azurite if you will use Azure Blob for attachments; keep the data services on localhost and put attachment data on an encrypted disk.

## 3. MVP scope

**In scope (Day 1)**
1. Create a CAR. Fields: title, description, source, severity, plant/line, part number, due date.
2. Assign an owner and an approver.
3. Run the workflow with guarded transitions (state machine), each step with required fields.
4. **Attachments:** upload, list, download and remove evidence files (photos, PDFs, Office docs) on a CAR, with limits on size and file type, and private storage (local server files or Azure Blob).
5. **Notifications:** email to the people involved and Teams channel posts on key events, plus due-soon and overdue reminders (section 5).
6. Keep an audit trail of every change, including attachments added or removed (who, when, what).
7. Show a list/dashboard of open CARs by status, severity and overdue, with filters.
8. Provide the selected sign-in method with application-managed role-based actions.
9. Run the app and its data services on a developer machine, and smoke-test the local setup.
10. Implement a repeatable local import of the 20 synthetic CAR snapshots, following the [seed-data notes](../README.md#synthetic-seed-data).

**Out of scope (backlog)**
Azure and other hosted/shared deployment, CI/CD pipelines and repository guardrails (CI workflows, branch protection, CODEOWNERS, PR templates, analyzer, format and dependency-review checks), production or plant-pilot rollout, personal Teams messages (bot), user notification preferences, a Polaris email sender domain, attachment preview/thumbnails, malware scanning of attachments, full 8D/5-Why/Fishbone tooling, supplier portal, SLA escalations, ERP/MES/SAP integration, reporting/Power BI, AI-assisted root cause, effectiveness checks, multi-plant tenancy.

## 4. Domain model (minimal)

```
CorrectiveAction (CAR)
  Id (Guid), Number (CAR-2026-0001), Title, Description
  Source (enum), Severity (Low/Medium/High/Critical)
  Plant, Line, PartNumber
  Status (enum), OwnerId, ApproverId, InitiatorId
  DueDate, CreatedAt, ClosedAt
  ContainmentAction, RootCause, CorrectiveActionPlan, VerificationNotes
  RowVersion (concurrency)

CarAttachment
  Id, CarId, FileName (original, display only), ContentType, SizeBytes, Sha256
  StoredName (GUID – never the user's file name)
  UploadedBy, UploadedAt, DeletedBy?, DeletedAt?   (soft delete)

CarHistory
  Id, CarId, Timestamp, UserId, Action, FromStatus, ToStatus, Field, OldValue, NewValue, Comment

NotificationOutbox
  Id, CarId, EventType, Channel (Email/Teams), Recipient, PayloadJson
  CreatedAt, Attempts, NextAttemptAt, SentAt?, LastError?
  DedupKey (unique – e.g. "overdue:{carId}:{date}:{recipient}")
```

## 5. Workflow and notification rules

```
Draft → Open → Containment → RootCauseAnalysis → CorrectiveAction → Verification → Closed
                                                       ↑                    │
                                                       └──── reject ────────┘
Any status except Closed/Cancelled → Cancelled (Approver only, comment required)
```

| Transition | Who | Required to proceed | Email to | Teams channel |
|---|---|---|---|---|
| Draft → Open | Initiator | Title, description, severity, source, plant, owner, approver, due date | Owner, Approver | ✔ (new CAR) |
| Open → Containment | Owner | – | – | – |
| Containment → RCA | Owner | ContainmentAction | – | – |
| RCA → CorrectiveAction | Owner | RootCause | – | – |
| CorrectiveAction → Verification | Owner | CorrectiveActionPlan | Approver | – |
| Verification → Closed | **Approver** | VerificationNotes | Initiator, Owner | ✔ |
| Verification → CorrectiveAction (reject) | **Approver** | Rejection comment | Owner | – |
| Any → Cancelled | **Approver** | Comment | Initiator, Owner | ✔ |
| Owner reassigned | **Approver** | – | New owner | – |

| Scheduled reminder | Rule | Email to | Teams channel |
|---|---|---|---|
| Due soon | 3 days before the due date, once | Owner | – |
| Overdue | Daily at 07:00 plant time while overdue | Owner (High/Critical: also Approver) | One **daily digest** listing overdue CARs |

**Notification content:** CAR number, title, severity, status, due date, what changed, and a link to the CAR. **Never** description, root cause or other long text, attachments, or comments; people open the link and sign in to see details.

For the local demo, links point to localhost and work only on the developer machine. Scheduled reminders run only while the app and machine are running.

The transition rules live in **one pure domain class** (`CarWorkflow`), and the notification rules in **one table-driven class** (`NotificationRules`), so both can be unit-tested.

## 6. Solution structure (reference only)

This is **one possible design**, shown so the schedule can be sized. Developers can choose a different structure or API style, as long as the fixed outcomes in the [Architecture Guidelines](04-Architecture-Guidelines.md) (section 2) and the [AI guide](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) (section B1) hold and the tests required in section B4 of that guide pass.

```
Car.sln
  src/
    Car.AppHost/            (.NET Aspire – web + SQL locally, plus Azurite if used)
    Car.ServiceDefaults/    (OpenTelemetry, health checks, resilience)
    Car.Domain/             (entities, CarWorkflow, NotificationRules, attachment rules)
    Car.Infrastructure/     (EF Core, audit, attachment store, ACS email, Teams Agents SDK sender, outbox dispatcher, reminder job)
    Car.Web/                (UI + Minimal API /api/v1, selected sign-in method)
  tests/
    Car.Domain.Tests/       (workflow, notification rules, file validation)
    Car.Web.Tests/          (API integration, endpoint security, attachments against the chosen store, fake email/Teams senders)
```

**API (`/api/v1`)**
- `GET /cars?status=&severity=&overdue=&cursor=` – list
- `GET /cars/{id}` – detail + history + attachment list
- `POST /cars` – create (Idempotency-Key)
- `PUT /cars/{id}` – update editable fields (RowVersion)
- `POST /cars/{id}/transitions` – `{ toStatus, comment }`
- `GET /cars/summary` – dashboard counts
- `POST /cars/{id}/attachments` – multipart upload (≤ 25 MB, allow-listed types)
- `GET /cars/{id}/attachments/{attachmentId}` – authorised download
- `DELETE /cars/{id}/attachments/{attachmentId}` – soft delete (uploader or Approver, CAR not closed)

**Background work (inside the web app for MVP):** `OutboxDispatcher` (sends queued email/Teams messages with retry and back-off) and `ReminderJob` (once a day: due-soon and overdue). Both run as a single instance and only while the local app and machine are running.

**UI pages:** Dashboard, CAR List, New CAR, CAR Detail (fields, step panel, allowed transition buttons, **attachments panel** with upload/download/remove, history timeline).

## 7. Schedule: three parallel streams (about 8.5 hours)

| Time | Stream A – Core (workflow, API, auth) | Stream B – UI | Stream C – Attachments, notifications, local setup |
|---|---|---|---|
| **08:00–08:30** | **All:** scope lock, DoD, 10-minute AI guide briefing, agree the OpenAPI contract and the `IEmailSender` / `ITeamsNotifier` / `IAttachmentStore` interfaces | | |
| **08:30–09:30** | Solution + Aspire scaffold (SQL; Azurite if used) | Angular shell, layout, selected sign-in page | Prepare the attachment store; configure the ACS, Teams and App Insights connections |
| **09:30–11:00** | Entities, `CarWorkflow`, EF, audit, migration, CSV seed import; **workflow tests** | List + dashboard against a stub API | `IAttachmentStore` (local files or Azurite), file validation (size, type, magic bytes); attachment endpoints + tests |
| **11:00–12:15** | CAR endpoints, transitions, ProblemDetails, concurrency, role + owner checks; integration tests | Create form, detail page, transition buttons | Outbox table + `NotificationRules` + `OutboxDispatcher`; ACS email sender; Teams Adaptive Card sender; tests with fakes |
| 12:15–12:45 | Lunch | | |
| **12:45–14:15** | Write outbox entries in the same transaction as transitions; audit attachment add/remove; endpoint security test | Attachments panel (upload progress, download, remove); history timeline | `ReminderJob` (TimeProvider, dedup keys); dev email redirect |
| **14:15–15:15** | **Integration:** all streams merge to `main`; end-to-end run locally (Aspire) with fake senders; fix contract mismatches | | |
| **15:15–16:30** | Selected sign-in verified for the 3 CAR roles and a no-role test user | Accessibility pass (labels, keyboard, status as text) | Document local setup and migrations, smoke-test startup, and verify Teams can post to the test channel |
| **16:30–17:00** | **All:** demo script locally (section 9), real email + Teams to test recipients; fix blockers only | | |
| **17:00–17:30** | **All:** demos in parallel panels, 15 minutes per team (two teams per panel); known issues, Day-2 backlog | | |

**Review checkpoints:** At 09:30, 12:15 and 14:15 the tech lead spends 10 minutes reviewing merged PRs for drift (auth, audit, workflow, secrets, file handling, notification content).

**Cut list if behind at 14:15** (in this order): dashboard charts → list filters → Teams daily overdue digest → due-soon reminder → Teams posts (keep email) → reject path.
**Never cut:** audit trail, auth, server-side file validation, the dev email redirect, or a working local run.

**With only 2–3 developers:** merge streams A and B, and expect to finish attachments and email but move Teams posts and reminders to Day 2.

## 8. Definition of Done

- [ ] Running on the developer machine over localhost HTTPS with the selected sign-in method and application-managed CAR roles; no hosted deployment is required.
- [ ] A CAR can be taken from Draft to Closed by three different roles, and each transition is enforced server-side.
- [ ] Every change appears in the history (who/when/what), including attachments added and removed.
- [ ] Attachments: files over 25 MB or of a type that isn't allowed are rejected by the server; files are stored in a **private** store (local server files or Azure Blob) under a GUID name; downloads go through the API with authorisation; closed CARs' attachments are read-only.
- [ ] Notifications: each event in section 5 creates at most one logical outbox item per recipient; transient failures are retried and never block or roll back the user's action. A provider may deliver a duplicate if its acceptance acknowledgement is lost. Messages contain no long-text CAR content; dev/test email goes only to the redirect mailbox.
- [ ] No secrets in code or source-controlled config. Local database and Teams credentials use approved local secret storage; ACS uses an approved developer identity.
- [ ] The automated tests pass locally on `main`: workflow, notification-rule, file-validation and API integration tests.
- [ ] The other tests required in section B4 of the AI guide, including the endpoint security test, pass on `main`, and every PR has the AI-use disclosure completed.
- [ ] App Insights shows requests, exceptions, and dependency calls to ACS and Teams (and Azure Blob, if used). `/health` is live.
- [ ] The 20 CSV snapshots can be imported locally with seed-import audit entries and no notifications; re-import does not overwrite existing CARs, and new CAR numbers do not collide.
- [ ] README covers prerequisites, sign-in and role setup, seed import, local data services, migrations and the local run command (e.g. `dotnet run --project src/Car.AppHost` for the reference design).

## 9. Demo script (15 min per team)

Demos run on your own machine, in parallel panels. Each panel sees two teams, **15 minutes** each, questions included (30 minutes in all). Run the script below with synthetic data and show the automated tests passing, then state what you cut, the known issues and the Day-2 backlog.

1. As **Initiator**, create CAR "Weld porosity on frame batch AR-1042" (synthetic), severity High, **attach a photo**, then open it. → Owner and Approver emails reach the test mailbox; the test channel shows a Teams card.
2. Try to upload a 30 MB file and an `.exe`; both are rejected with clear messages.
3. As **Owner**, record containment ("Quarantine 120 frames"), root cause and corrective action, **attach the updated work instruction (PDF)**, then move to Verification. → The Approver gets an email.
4. As **Approver**, reject once with a comment (→ Owner email), then close after the update (→ email + Teams card).
5. Show the history timeline (including attachment entries) and the dashboard.
6. Move the fake clock / trigger the reminder job on a past-due CAR to show the overdue email and Teams digest.
7. Show App Insights (dependency calls to ACS and Teams) and the documented local startup and health check.
8. Run the automated tests on your machine. → All of them pass (workflow, notification-rule, file-validation, API integration and endpoint security).

## 10. Risks & mitigations

| Risk | Mitigation |
|---|---|
| Chosen sign-in method or external service permissions not ready | A test auth handler can unblock isolated local tests, but does not satisfy the demo sign-in requirement. |
| ACS email blocked or junked by Polaris mail filtering | Ask messaging admins to allow the sender. If unresolved, show the outbox and record the notification requirement as unmet. |
| Teams app/bot registration or tenant consent is not ready | Fallback: email only; Teams moves to Day 2. Do not substitute Slack or Discord. |
| Notifications reach real people from test data | Dev email redirect is mandatory and tested; Teams goes to a test channel only. |
| Duplicate or lost notifications | Outbox in the same transaction; unique `DedupKey`; retries with back-off; single dispatcher instance. |
| Local data setup or migrations fail | Test the documented setup and migration steps; retain local data across restarts. |
| Integration problems between streams | Agree interfaces and the OpenAPI contract at 08:30; merge small PRs often; fixed integration block at 14:15. |
| Scope creep from stakeholders | Scope locked at 08:30; all new asks go to the backlog. |

## 11. Day-2+ backlog (suggested order)

1. Personal Teams notifications (bot via Microsoft 365 Agents SDK) and per-user notification preferences
2. Polaris email sender domain (custom domain on ACS with SPF/DKIM)
3. Attachment previews/thumbnails; export a CAR with its attachments as an audit pack
4. Structured RCA: 5-Why and Fishbone templates; full 8D (D0–D8)
5. Effectiveness check scheduled N days after closure
6. SLA/escalation by severity
7. Reporting: trends by plant/line/source, Power BI
8. Integrations: link to NCR/quality system, ERP/MES part master
9. AI assist (Azure OpenAI): suggest containment and root-cause hypotheses from similar historical CARs, with human approval
10. Supplier CAR (SCAR) portal for external suppliers
