# CAR – Architecture Guidelines

| | |
|---|---|
| **Status** | Draft v0.1 |
| **Related** | [Product Requirements](02-Product-Requirements.md) · [AI-Assisted Development](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) · [One-Day Build Plan](05-One-Day-Build-Plan.md) |

These are **guidelines, not a blueprint.** Section 2 lists the constraints every design must meet. Sections 3–9 give principles and recommended defaults; teams can choose differently if they record the reason (section 10). The reference design in section 11 is there to size the build, not to prescribe it.

---

## 1. Architecture principles

1. **Simple first.** One deployable web app and one database until there's a measured reason to split. 
2. **Domain at the centre.** Workflow and validation rules live in plain C# with no ASP.NET Core or EF Core dependency, so they can be tested in milliseconds.
3. **Secure by default, fail closed.** Deny unless explicitly allowed; if a security check can't decide, the answer is "no".
4. **Contract-first API.** The API is described in OpenAPI and is the only way the UI changes data.
5. **Local by default.** Run the app and its data services on the developer machine; use approved external integrations where needed.
6. **Repeatable setup.** Document local startup and database migrations; keep configuration in source control without secrets.
7. **Observable from day one.** Logs, traces and metrics flow to Application Insights before the first demo.

## 2. Constraints (must)

| #   | Constraint                                                                                                                                                                                                 |
| --- | ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| C1  | .NET 10 / C# 14; ASP.NET Core; EF Core 10                                                                                                                                                                  |
| C2  | Run the app only on a developer machine, with a local SQL Server or SQLite database; attachments go to local server file storage or, optionally, Azure Blob Storage (Azurite locally, or an approved account); Azure and other hosted/shared deployment of the app is out of scope                                 |
| C3  | Choose one user sign-in method: Google (Gmail), personal Microsoft (Outlook.com), or local username and password. Use application-managed roles `Car.Initiator`, `Car.Owner`, `Car.Approver`; Active Directory/Entra user sign-in is out of scope. |
| C4  | Use an approved developer identity for Azure service connections where supported; no passwords, API keys or credentials in source-controlled config. Local database and Teams bot credentials use approved local secret storage if required |
| C5  | Document repeatable local setup, explicit database migrations and startup                                                                                  |
| C6  | Every `/api/*` endpoint requires authentication; authorization is enforced on the server. Public sign-in and provider callback endpoints live outside `/api/*`.                                          |
| C7  | Every change to a CAR is audited and the audit can't be changed through the app                                                                                                                            |
| C8  | Only synthetic data outside production                                                                                                                                                                     |
| C9  | WCAG 2.2 AA for the UI                                                                                                                                                                                     |
| C10 | Attachments are stored privately in local server file storage or Azure Blob Storage, the team's choice (no public or anonymous access, no SAS links handed to browsers) and downloaded only through the authorised API                               |
| C11 | Notifications are sent asynchronously through an outbox; a notification failure never fails the user's action. Notifications never contain CAR long-text content                                           |
| C12 | Non-production environments never send notifications to anyone except configured test recipients                                                                                                           |
| C13 | Angular 20+ is the required UI framework; API style, component library and UI/UX design remain developer choices                                                                                             |

## 3. Logical architecture

```
  Google, personal Microsoft, or local credentials
                    (choose one)
                         │
 Browser ──HTTPS──► CAR Web App (developer machine)
                    ├── UI (Angular)
                    ├── API  /api/v1/...  (OpenAPI)
                    ├── Application layer (use cases, authorization)
                    ├── Domain (CAR, workflow, notification rules, file rules)
                    ├── Infrastructure (EF Core, audit, time, identity, file store, senders)
                    ├── Background services: OutboxDispatcher, ReminderJob
                    ├── Local SQL Server or SQLite (CARs, audit, outbox)
                    ├── Attachment store: local server files, or Azure Blob (optional)
                    ├── Azure Communication Services Email (approved existing resource)
                    ├── Microsoft 365 Agents SDK + approved bot identity → Teams channel
                    └── OpenTelemetry → Application Insights
```

The app remains local even when it uses approved external identity, email, Teams or telemetry services. A `localhost` link in a test notification can be opened only on the developer machine.

**Layer rules**
- The domain depends on nothing else in the solution.
- The API/UI layer calls application code, never the database directly.
- Infrastructure implements interfaces the domain/application layers define (e.g. the current user, the clock).

How the layers map to projects (one project, several projects, vertical slices) is the team's choice.

## 4. Domain and workflow

- Model the workflow as an **explicit state machine** (transition table or class) that's the single source of truth for: allowed transitions, who can perform them, and required fields. Both the API and the UI read from it; the UI never re-implements the rules.
- Transitions are **commands** (e.g. `POST .../transitions`), not free edits of a `status` field.
- Use **optimistic concurrency** (row version or a provider-compatible token) on CAR updates; return 409 on conflict.
- Generate CAR numbers safely under concurrency (e.g. a database sequence), never "max + 1" in code.
- Use `TimeProvider` for all time-based logic (due dates, overdue) so it can be tested.

## 5. API guidelines

| Topic | Guideline |
|---|---|
| Style | REST over HTTPS, JSON, versioned under `/api/v1`. Minimal APIs or controllers: team choice. |
| Contract | OpenAPI generated from code and published at `/openapi/v1.json` (not anonymous in production). |
| Errors | RFC 9457 `ProblemDetails`: 400 validation, 401/403 auth, 404, 409 conflict or illegal transition. No stack traces. |
| Writes | `POST` that creates something accepts an `Idempotency-Key` header. Updates use a concurrency token (`If-Match` or a body field). |
| Lists | Paged (cursor or page/size with a maximum); filtering and sorting through query parameters. |
| Identity | The current user comes from the validated session or token principal, never from the request body. |
| DTOs | Separate request/response types from entities; don't expose EF entities. |

## 6. Data guidelines

- **EF Core 10** with migrations kept in source control. Apply migrations as an explicit, repeatable local setup step, **not** at app startup.
- Use a local SQL Server container via Aspire or SQLite. Use a provider-compatible concurrency token and isolate provider-specific features.
- No raw SQL built from strings; use LINQ or parameterised `FromSql`/`ExecuteSql`.
- **Audit trail:** append-only `CarHistory` table (or equivalent) written in the **same transaction** as the change. The app's database user has no rights to update or delete history rows if practical.
- Store timestamps as UTC `datetimeoffset`.
- Index for the main queries: status, due date, owner, plant.
- Limit user data to an application user ID, username where used, display name, email, and the minimum provider identifier or password hash needed for the chosen sign-in method.

## 6a. Attachment guidelines

| Topic | Guideline |
|---|---|
| Storage | The team chooses one: **(a) local server file storage**, a private folder outside the web root, restricted to the developer account and kept on an encrypted disk, or **(b) Azure Blob Storage**, a private container (e.g. `car-attachments`) in Azurite bound to localhost or in an approved account reached with an approved developer identity. Either way there are no public or shareable links. Record the choice in a decision note (section 10). |
| Abstraction | Code talks to an interface (e.g. `IAttachmentStore`) so the storage choice can be swapped and tests use an in-memory fake (or Azurite). If you choose Azure Blob locally, Aspire can run Azurite. |
| Upload | Stream the multipart body to the store without buffering whole files in memory. Enforce the 25 MB limit in the server (Kestrel/form options **and** the endpoint), the per-CAR file count, and the type allow-list by extension **and** file signature (magic bytes). |
| Naming | Stored name = new GUID (e.g. `{carId}/{attachmentId}`). The user's file name is metadata only, cleaned for display, never used as a path. Store a SHA-256 hash. |
| Download | Through the API only, after authorisation; stream with `Content-Disposition: attachment`, the stored content type, and `X-Content-Type-Options: nosniff`. No SAS URLs to the browser in the MVP. |
| Delete | Soft delete in the database; keep the stored file for audit and retention. Physical deletion only by a retention process (later). |
| Audit | Upload and removal write a `CarHistory` entry in the same transaction as the attachment row. |

## 6b. Notification guidelines

| Topic | Guideline |
|---|---|
| Rules | Which event notifies whom lives in one table-driven class (e.g. `NotificationRules`) so it's unit-testable and matches the [Product Requirements](02-Product-Requirements.md) (FR-40 to FR-46). |
| Outbox | Business actions write `NotificationOutbox` rows **in the same transaction** as the change. A `BackgroundService` dispatcher picks up due rows, sends them, and records `SentAt` or the error. Retries use exponential back-off with a maximum attempt count; exhausted rows are logged as errors and alerted. |
| No duplicate logical notifications | Each outbox row has a unique `DedupKey` (event + CAR + recipient, plus date for reminders). This prevents duplicate outbox work. Delivery is at-least-once: a retry after an ambiguous provider timeout can result in duplicate delivery, so do not claim end-to-end exactly-once behavior. |
| Email | Azure Communication Services Email via the `Azure.Communication.Email` SDK with `DefaultAzureCredential` and an approved developer identity (no connection string). Azure-managed sender domain for the MVP. Use plain HTML templates with no external images or tracking. |
| Teams | Send Teams channel notifications as Adaptive Cards through the Microsoft 365 Agents SDK. Use a pre-provisioned, approved Entra app/bot identity and follow Polaris identity credential-storage policy; never hard-code or log credentials. Do not substitute Slack or Discord. |
| Content | Number, title, severity, status, due date, what changed, and a deep link. No description, root cause, comments, attachment content or people's performance data. |
| Recipients | Resolve email addresses from the server-managed user record, never from the request. In non-production, a **redirect** setting replaces every recipient with the test mailbox, and this is unit-tested. Synthetic seed aliases are not deliverable addresses. |
| Scheduling | `ReminderJob` is a `BackgroundService` driven by `TimeProvider`, running once a day at the configured plant time when the single local app instance and machine are running. Scheduled delivery while they are stopped is not guaranteed. |
| Abstractions | `IEmailSender` and `ITeamsNotifier` (or similar) so tests use fakes and never send real messages. |

## 7. Security guidelines

| Area | Guideline |
|---|---|
| Authentication | Choose Google (Gmail), personal Microsoft (Outlook.com), or local username and password. For external sign-in, use a supported OpenID Connect library with authorization code and PKCE, validating issuer, audience, signature, expiry, state and nonce. For local credentials, use an established framework such as ASP.NET Core Identity with salted adaptive password hashes and login throttling/lockout. Keep public sign-in and callback endpoints outside `/api/*`. Use secure, HttpOnly, SameSite session cookies with CSRF protection, or validate bearer tokens server-side; no tokens in `localStorage`. |
| Authorization | Store CAR role grants in the application, provisioned only by an authorized administrator or protected bootstrap process; users without a role have no CAR access. Map external identities by validated issuer and subject, not a client-supplied email. Use role policies plus **resource checks** (is this user the assigned owner?); the fallback policy denies anonymous access, with explicit exceptions for public sign-in and callback endpoints outside `/api/*`. |
| Secrets | None in code or source-controlled config. Use approved local secret storage, such as `dotnet user-secrets`, for required credentials; use `DefaultAzureCredential` with an approved developer identity for Azure services where supported. |
| Transport | HTTPS only, HSTS, TLS 1.2+; bind the app and local data services to localhost by default. |
| Input/output | Validate at the boundary; encode output (Razor/Angular do this by default); set security headers (CSP, X-Content-Type-Options, frame-ancestors). |
| Logging | Never log authentication cookies, tokens, `Authorization` headers, or the full content of long-text fields. |
| Network | Keep local data services off shared networks; hosted/shared deployment is outside this scope. |

## 8. Local setup and run

| Component | Recommendation (MVP) |
|---|---|
| App | Run on the developer machine over localhost HTTPS; .NET Aspire can orchestrate the app and local dependencies. |
| Database | Local SQL Server container or SQLite; apply EF migrations explicitly before starting the app. |
| Attachments | Private local file storage on an encrypted disk, or optionally Azure Blob via local Azurite, as described in section 6a. |
| Email and Teams | Use approved existing Azure Communication Services and Microsoft 365 app/bot resources. Keep all recipients redirected to a test mailbox and channel. |
| Credentials | Provision the chosen sign-in method and synthetic test users separately from the seed CSV. Keep passwords, provider credentials and any real test-account mappings in approved local storage, never in the repository, logs or AI prompts. |
| Monitoring | Send synthetic-data telemetry to an approved Application Insights resource; the local Aspire dashboard may also be used. |

**Local run flow:**
1. Prepare the required local tools, HTTPS certificate, approved developer credentials and test recipients.
2. Start the local database (and Azurite, if you chose Azure Blob), and apply the source-controlled EF migrations.
3. Verify the attachment store and the Teams app/bot registration are available.
4. Start the app using the team's documented local command.
5. Smoke test `/health/ready`, sign-in and the test notification configuration. Document how to repeat the setup without losing local data.

## 9. Observability and operations

- Use `OpenTelemetry` with Azure Monitor (the .NET Aspire service defaults are a good starting point).
- Use structured logging (`ILogger`, source-generated `LoggerMessage` for hot paths) with the CAR number as a property.
- Provide health checks: `/health` (liveness) and `/health/ready` (database and attachment store reachable).
- Monitor HTTP 5xx responses, **outbox rows that exhausted their retries**, and **oldest unsent notification older than 15 minutes** while the local app is running. The app cannot process reminders while it or the machine is stopped.
- Track business events as telemetry (CAR created, transitioned, closed) for the success measures in the [Product Vision](01-Product-Vision.md) without user-identifying data.

## 10. Recording decisions

Any choice that changes a section 2 constraint, or a significant design choice (e.g. UI framework, state-machine library, audit approach), gets a short decision note in `docs/decisions/NNNN-title.md`:

```
# NNNN – Title
Status: Proposed | Accepted | Superseded
Context: what problem, what constraints
Decision: what we chose
Consequences: trade-offs, follow-ups
```

## 11. Reference design (for sizing only)

```
src/
  Car.AppHost/          .NET Aspire – local orchestration (web + SQL, plus Azurite if used)
  Car.ServiceDefaults/  OpenTelemetry, health checks, resilience
  Car.Domain/           Entities, workflow, notification rules, file rules
  Car.Infrastructure/   EF Core, audit, attachment store, email/Teams senders, outbox dispatcher, reminder job
  Car.Web/              UI + /api/v1 endpoints, auth, Angular
tests/
  Car.Domain.Tests/     Workflow, notification rules, file validation
  Car.Web.Tests/        API integration + endpoint security
```

Teams can restructure this freely (e.g. vertical slices in one project) as long as section 2 holds and the tests required in section B4 of the [AI-Assisted Development guide](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) pass.
