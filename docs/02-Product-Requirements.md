# CAR – Product Requirements

|             |                                                                                                                                                                                        |
| ----------- | -------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Status**  | Draft v0.1 – MVP requirements for the [One-Day Build Plan](05-One-Day-Build-Plan.md)                                                                                                   |
| **Related** | [Product Vision](01-Product-Vision.md) · [Architecture Guidelines](04-Architecture-Guidelines.md) · [AI-Assisted Development](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) |

Priority uses **MoSCoW**: **M**ust (MVP, Day 1), **S**hould (pilot), **C**ould (later), **W**on't (not now).
Requirements describe **what** the system must do. How it's built is up to the team, within the [Architecture Guidelines](04-Architecture-Guidelines.md).

---

## 1. Roles and permissions

| Role (application-managed)      | Can do                                                                                                         |
| ------------------------------- | -------------------------------------------------------------------------------------------------------------- |
| `Car.Initiator`                 | Create CARs; edit their own CARs while in Draft; open them; view all CARs                                      |
| `Car.Owner`                     | Everything an Initiator can; record containment, root cause and corrective action on CARs **assigned to them** |
| `Car.Approver`                  | Everything an Owner can; close, reject (send back) or cancel any CAR; reassign owner                           |
| Signed-in user with no CAR role | No access (403)                                                                                                |

A user can hold more than one role. Roles are provisioned in the application by an authorized administrator or a protected bootstrap process; users cannot grant themselves roles. All permission checks happen on the server.

**Attachments:** anyone with a CAR role can view and download attachments. The CAR's initiator, assigned owner and any Approver can add attachments while the CAR isn't Closed or Cancelled. The uploader or an Approver can remove an attachment while the CAR isn't Closed or Cancelled.

## 2. CAR data

| Field | Type | Required | Notes |
|---|---|---|---|
| Number | Text | System | `CAR-YYYY-NNNN`, unique, never reused |
| Title | Text (≤ 200) | Yes | |
| Description | Long text (≤ 4,000) | Yes | |
| Source | Choice | Yes | Internal Audit, Customer Complaint, Production Nonconformance, Supplier |
| Severity | Choice | Yes | Low, Medium, High, Critical |
| Plant | Choice/Text | Yes | Synthetic in non-production (e.g. "Acme Rockets – Plant 1") |
| Line | Text | No | |
| Part number | Text | No | |
| Initiator | User | System | Current user at creation |
| Owner | User | To open | |
| Approver | User | To open | Must hold `Car.Approver` |
| Due date | Date | To open | Must be today or later |
| Containment action | Long text | To leave Containment | |
| Root cause | Long text | To leave Root Cause Analysis | |
| Corrective action plan | Long text | To leave Corrective Action | |
| Verification notes | Long text | To close | |
| Status | Choice | System | See section 3 |
| Created / Closed at | Timestamp (UTC) | System | |

## 3. Workflow

```
Draft → Open → Containment → RootCauseAnalysis → CorrectiveAction → Verification → Closed
                                                       ↑                    │
                                                       └──── reject ────────┘
Any status except Closed/Cancelled → Cancelled (Approver, comment required)
```

| ID | From → To | Who | Must be filled in |
|---|---|---|---|
| T1 | Draft → Open | Initiator (creator) | Title, description, source, severity, plant, owner, approver, due date |
| T2 | Open → Containment | Assigned owner | – |
| T3 | Containment → RootCauseAnalysis | Assigned owner | Containment action |
| T4 | RootCauseAnalysis → CorrectiveAction | Assigned owner | Root cause |
| T5 | CorrectiveAction → Verification | Assigned owner | Corrective action plan |
| T6 | Verification → Closed | Approver | Verification notes |
| T7 | Verification → CorrectiveAction (reject) | Approver | Comment |
| T8 | Any status except Closed or Cancelled → Cancelled | Approver | Comment |

Any transition not in this table is rejected. Closed and Cancelled are final.

## 4. Functional requirements

### 4.1 Raise and manage CARs
| ID | Requirement | Priority |
|---|---|---|
| FR-01 | A user with `Car.Initiator` can create a CAR in Draft. The system assigns the next CAR number. | M |
| FR-02 | The initiator can edit a Draft CAR and open it (T1) once the required fields are filled in. | M |
| FR-03 | An Approver can reassign the owner of any open CAR. | M |
| FR-04 | Editable fields can be changed only in the status where they're relevant (e.g. root cause during Root Cause Analysis). | M |
| FR-05 | If two people edit the same CAR at once, the second save is rejected with a clear "this CAR changed, reload" message. Nothing is silently overwritten. | M |
| FR-06 | Users can add comments to a CAR at any status except Closed or Cancelled. | S |

### 4.2 Workflow
| ID | Requirement | Priority |
|---|---|---|
| FR-10 | The system allows only the transitions in section 3, by the roles listed, with the required fields filled in. | M |
| FR-11 | The UI shows only the actions the current user may take on the CAR in its current status. | M |
| FR-12 | Reject and cancel require a comment. | M |
| FR-13 | After closure, an effectiveness check can be scheduled (e.g. 30/60/90 days). | C |
| FR-14 | Structured root-cause tools (5-Why, Fishbone) and full 8D (D0–D8). | C |

### 4.3 Audit trail
| ID | Requirement | Priority |
|---|---|---|
| FR-20 | Every create, field change, transition and comment is recorded with user, UTC timestamp, old and new value, and comment. | M |
| FR-21 | History entries can't be edited or deleted through the application. | M |
| FR-22 | The CAR detail page shows the history as a timeline, newest first. | M |
| FR-23 | A CAR and its history can be exported (PDF or CSV) for audits. | S |

### 4.4 Find and monitor
| ID | Requirement | Priority |
|---|---|---|
| FR-30 | A list of CARs filterable by status, severity, plant, owner and overdue, sortable by due date and created date, with paging. | M |
| FR-31 | A dashboard shows counts by status and severity, plus the number of overdue CARs. A CAR is overdue when its due date has passed and it isn't Closed or Cancelled. | M |
| FR-32 | Search by CAR number, title or part number. | S |
| FR-33 | Trends by plant, line and source over time. | C |

### 4.5 Notifications
| ID | Requirement | Priority |
|---|---|---|
| FR-40 | Send an **email** to the people involved on these events: CAR opened (owner, approver), owner reassigned (new owner), sent to verification (approver), rejected (owner), closed or cancelled (initiator, owner). | M |
| FR-41 | Post an Adaptive Card to the **CAR Teams channel** when a CAR is opened, closed or cancelled. | M |
| FR-42 | Email the owner once, 3 days before the due date. | M |
| FR-43 | While a CAR is overdue, email the owner once a day (High/Critical: also the approver), and post one daily overdue digest to the Teams channel. | M |
| FR-44 | Notifications contain only CAR number, title, severity, status, due date, what changed and a link to the CAR. They never contain the description, root cause, other long text, comments or attachments. | M |
| FR-45 | A failed notification is retried automatically and never blocks, slows down or rolls back the user's action. The outbox creates at most one logical notification per event and recipient; delivery retries can result in a duplicate if the provider accepted a message but its acknowledgement was lost. | M |
| FR-46 | In non-production environments, all email goes to a configured test mailbox and Teams posts go to a test channel. | M |
| FR-47 | Users can choose which notifications they receive, and get personal Teams messages. | C |
| FR-48 | Escalation to the plant quality manager when a High/Critical CAR is overdue by more than N days. | C |

Scheduled reminders run only while the local app and developer machine are running. Uninterrupted daily delivery while they are stopped is outside the local-only deployment scope.

### 4.6 Attachments
| ID | Requirement | Priority |
|---|---|---|
| FR-50 | Authorised users (section 1) can upload one or more files to a CAR, each up to **25 MB**, up to **20 files** per CAR. | M |
| FR-51 | Only these file types are accepted: JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, CSV. The server checks both the extension and the file content; anything else is rejected with a clear message. | M |
| FR-52 | Malware scanning of uploads is not required for the MVP. A file can be downloaded as soon as it is stored; there is no scan status. | W |
| FR-53 | Attachments are listed on the CAR with file name, size, type, uploaded by and uploaded at. | M |
| FR-54 | Downloads go through the application and require a signed-in user with a CAR role; there are no public or shareable links. | M |
| FR-55 | Removing an attachment hides it from the CAR but keeps the file for audit (soft delete). After a CAR is Closed or Cancelled, its attachments are read-only. | M |
| FR-56 | Adding and removing attachments is recorded in the CAR history. | M |
| FR-57 | Image previews/thumbnails in the CAR detail page. | C |
| FR-58 | Export a CAR with its history and attachments as one audit pack. | S |

## 5. Non-functional requirements

| ID     | Area          | Requirement                                                                                                                                                                             | Priority |
| ------ | ------------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | -------- |
| NFR-01 | Security      | Each team implements one sign-in method: Google (Gmail), a personal Microsoft account (Outlook.com), or local username and password. Active Directory/Entra user sign-in is out of scope. Every `/api/*` request is authenticated, and application-managed roles are enforced on the server. Sign-in endpoints are outside `/api/*`. | M |
| NFR-02 | Security      | No secrets in code or source-controlled config. Use approved local secret storage and least-privilege developer identities for any Azure services.                                      | M        |
| NFR-03 | Security      | HTTPS only, TLS 1.2+. Errors don't reveal internal details.                                                                                                                             | M        |
| NFR-04 | Privacy       | No individual performance metrics or rankings. Limit user data to a stable identifier, username where used, name and email, plus the minimum provider identifier or password hash needed for authentication. | M |
| NFR-05 | Data          | Use only synthetic data in non-production environments and tests. Implement and document a repeatable local bootstrap/import using the 20 records in [`car-seed.csv`](../data/car-seed.csv); no user-facing CSV import is required. | M |
| NFR-06 | Deployment    | Run the application on a local/developer machine only. Azure and other hosted/shared deployments are out of scope.                                                                     | M        |
| NFR-09 | Observability | Requests, errors and dependencies are visible in Application Insights. A health endpoint is available.                                                                                  | M        |
| NFR-11 | Browsers      | Current Edge and Chrome on desktop and tablet (shop-floor use).                                                                                                                         | M        |
| NFR-12 | Notifications | Event notifications are delivered the event when email and Teams are available.                                                                                                         | O        |
| NFR-13 | Attachments   | Uploading a 25 MB file over the plant network completes in < 60 s; the UI shows progress. Files are stored encrypted at rest in a private store with no public access: local file storage on the server or Azure Blob Storage, the team's choice. | M |


## 6. User stories and acceptance criteria (MVP)

**US-01 – Raise a CAR.** *As a quality engineer, I want to raise a CAR quickly so the issue is tracked from the start.*
- Given I have `Car.Initiator`, when I submit title, description, source, severity and plant, then a Draft CAR is created with the next number and I'm recorded as initiator.
- Given a required field is missing, when I submit, then I see which field is missing and nothing is saved.

**US-02 – Open and assign.** *As an initiator, I want to assign an owner, approver and due date so someone is accountable.*
- Given a complete Draft, when I open it, then its status is Open and the history shows the change.
- Given a due date in the past, when I open it, then the change is rejected with a reason.

**US-03 – Work the CAR.** *As the owner, I want to record containment, root cause and the fix so progress is visible.*
- Given I'm the assigned owner, when I move the CAR forward with the required field filled in, then the status changes and the history records it.
- Given I'm **not** the assigned owner (and not an Approver), when I try, then I get "not allowed" and nothing changes.

**US-04 – Verify and close.** *As an approver, I want to check the fix before closure so only effective fixes are closed.*
- Given a CAR in Verification, when I close it with verification notes, then it's Closed with a closed date.
- When I reject it with a comment, then it goes back to Corrective Action and the owner can see why.
- Given I'm an Owner but not an Approver, when I try to close, then I'm refused.

**US-05 – See open risk.** *As a quality manager, I want to see open and overdue CARs so I can act early.*
- The dashboard shows counts by status and severity and the overdue count, and these match the list filters.

**US-06 – Audit history.** *As an auditor, I want a complete, unchangeable history for any CAR.*
- Every change from US-01 to US-04 and US-07 appears in the timeline with who, when and what. No UI or API action can change or delete it.

**US-07 – Attach evidence.** *As an initiator or owner, I want to attach photos and documents so the evidence stays with the CAR.*
- Given I'm the initiator, assigned owner or an Approver and the CAR is not Closed or Cancelled, when I upload a 5 MB photo, then it appears in the attachment list and I can download it.
- When I upload a 30 MB file or an `.exe` (or a file renamed to `.pdf` that isn't a PDF), then it's rejected with a reason and nothing is stored.
- Given I have no CAR role, when I try to download an attachment by URL, then I'm refused.
- When I remove an attachment, then it disappears from the list and the history shows who removed it and when.

**US-08 – Be told when I need to act.** *As an owner or approver, I want an email when a CAR needs me so nothing waits unnoticed.*
- Given a Draft CAR, when the initiator opens it, then one logical email notification is enqueued for each of the owner and approver with the CAR number, title, severity, due date and a link, and a Teams channel notification is enqueued. A provider retry after an ambiguous timeout may result in duplicate delivery.
- When the owner moves the CAR to Verification, then the approver gets an email.
- Given a CAR whose due date passed yesterday, when the daily reminder runs, then the owner gets an overdue email and the Teams digest lists the CAR; running the job again the same day creates no duplicate logical notifications.
- Given the email service is down, when I make a transition, then my transition still succeeds and the notification remains queued for retry. Once the service recovers, the notification is delivered; a duplicate is possible if the provider accepted the first send but its acknowledgement was lost.
- No notification includes the description, root cause or attachment content.

## 7. Out of scope (MVP)

Azure and other hosted/shared deployment, production or plant-pilot rollout, supplier access, NCR/ERP/MES integration, mobile apps, offline use, AI features, multi-language UI, personal Teams messages, notification preferences, attachment previews, malware scanning of attachments, CI/CD pipelines and repository guardrails. See the [Product Vision](01-Product-Vision.md) roadmap.

## 8. Glossary

| Term | Meaning |
|---|---|
| CAR | Corrective Action Request: a formal request to find and remove the cause of a nonconformance |
| Nonconformance (NC) | A product or process that doesn't meet a requirement |
| Containment | Short-term action to stop the problem reaching the customer (e.g. quarantine, sort) |
| Root cause | The underlying reason the nonconformance happened |
| Corrective action | The permanent change that removes the root cause |
| Verification | Evidence that the corrective action worked |
| 8D | Eight Disciplines: a structured problem-solving method |
