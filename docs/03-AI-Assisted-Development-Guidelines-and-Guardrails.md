# CAR – AI-Assisted Development: Guidelines and Guardrails

| | |
|---|---|
| **Applies to** | Everyone writing code, tests, infra or docs for CAR with help from AI tools |
| **Related** | [Architecture Guidelines](04-Architecture-Guidelines.md) · [Product Requirements](02-Product-Requirements.md)
**Principle: fixed outcomes, free design.**
Developers decide how to design the API, web UI and overall solution, and can use AI as much as they like. The rules don't restrict *how* they build. They specify *what* must always be true, and the team's tests check it wherever possible.

The build runs locally. CI/CD pipelines and repository guardrails (CI workflows, branch protection, CODEOWNERS, PR templates, analyzer, format and dependency-review checks) are out of scope. The rules below are met by the application's design and by the tests the team writes and runs.

> If a rule matters, it is a failing test, not a sentence in a wiki.

---

## Part A – Guidelines (how to use AI well)

### A1. Good ways to use AI on CAR
- **Explore designs:** ask for two or three ways to model the workflow or API, with trade-offs, then pick one yourself.
- **Scaffold:** projects, EF configurations, endpoint boilerplate, local setup and UI forms.
- **Write tests from requirements:** paste the transition table from the [Product Requirements](02-Product-Requirements.md) (section 3) and ask for allowed, forbidden and wrong-role tests.
- **Explain and review:** "explain this code", "what could go wrong here", and a self-review prompt of your own before every PR.
- **Docs:** README, OpenAPI descriptions and decision notes.

### A2. Use AI with extra care
- Authentication, authorization and role checks
- Workflow and audit logic
- File upload and download handling (AI often trusts the file extension or the client's content type, uses the user's file name as a path, or hands out public/SAS links)
- Notification senders and recipients (AI often hard-codes credentials or addresses, sends synchronously inside the request, or forgets the non-prod redirect)
- Database migrations and anything that deletes data
- Local setup scripts and service configuration

The AI may draft these, but a person must read every line, and the tech lead reviews changes to them.

### A3. Working practices
1. **Give context, not secrets.** Point the AI at the requirement or the repo instructions; never paste credentials, production data or logs.
2. **Ask small.** One feature or one file at a time gives better results and smaller PRs.
3. **Ask for the reason.** "Why this approach? What are the alternatives?" If the answer doesn't convince you, don't use the code.
4. **Run it.** Build and test locally before you trust AI output. AI-suggested APIs and package versions can be made up.
5. **Check new packages.** If the AI adds a package, confirm it exists, is maintained, and is on the allowed licence list.
6. **Keep humans in charge of agents.** Review agent plans before they run, review each file change, and never "accept all".

## Part B – Rules (what must always be true)

### B1. Fixed vs. flexible

| Fixed (non-negotiable, enforced)                                                                                                                                                         | Flexible (developer's choice)                                                         |
| ---------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------- |
| .NET 10 / C# 14, local database (EF Core), and application-managed CAR roles; no Active Directory/Entra user sign-in                                                                    | Choose one user sign-in method: Google (Gmail), personal Microsoft (Outlook.com), or local username and password |
| Every `/api/*` endpoint requires authentication; role checks are server-side; sign-in endpoints are outside `/api/*`                                                                     | Endpoint shapes and resource design, **as long as the OpenAPI contract is published** |
| Workflow rules are enforced server-side and unit-tested                                                                                                                                  | How the state machine is implemented                                                  |
| Every change to a CAR is audited (who, when, from→to)                                                                                                                                    | Audit mechanism (EF interceptor, domain events, temporal tables, etc.)                |
| No secrets in code/config; approved local credential storage and least-privilege developer identity for Azure services                                                                   | Project/folder layout, naming, patterns                                               |
| Synthetic test data only (e.g. "Acme Rockets"); Angular 20+ for the UI                                                                                                                   | UI design, component library and user experience                                      |
| Application runs only on a local/developer machine; hosted deployment is out of scope                                                                                  | Test style, as long as the required tests in B4 pass                                 |
| Accessibility: labels, keyboard use, status not shown by colour alone                                                                                                                    | Visual design                                                                         |
| Attachments: private storage (local server files or Azure Blob, your choice), server-side size/type/content checks, download only through the authorised API                                                          | Upload UX, local-server or Azure Blob storage, storage abstraction design                      |
| Notifications: outbox (never fail the user's action), no long-text content, deduplicated logical notifications, non-prod redirect to test recipients; Teams via Microsoft 365 Agents SDK | Template design, dispatcher implementation, Adaptive Card layout                      |

### B2. AI tool rules

**Approved tools only**
- GitHub Copilot Personal/Business/Enterprise and Claude Code or HCL supported subscriptions.
- Visual Studio Code and Visual Studio Professional are approved development environments.
- Playwright is approved for browser automation and testing; it is not an AI assistant or a substitute for review.
- MCP servers are available only from the team allow-list. A new server or tool integration needs tech-lead approval and a data-handling review.

**Agent mode**
- Don't auto-approve terminal commands. Review every command before it runs.
- Dev machines hold **no deployment credentials** for shared environments.
- Agents may not change local setup scripts, service configuration or database migrations without a person reviewing that specific change.

### B3. Data rules for prompts
Never put in a prompt: real Polaris part numbers, supplier or customer names, customer complaints, employee names, **real email addresses**, bot credentials, real photos or documents from the plant, connection strings, tokens, or production logs. Use the synthetic "Acme Rockets" data set and `@acme.test` addresses.

### B4. Required tests

The team writes these tests and keeps them passing on `main`. There is no CI pipeline or merge gate in this hackathon, so run them locally before you merge; file names are examples.

| Test                                | Catches                                                                                                                          | How                                                      |
| ----------------------------------- | -------------------------------------------------------------------------------------------------------------------------------- | -------------------------------------------------------- |
| Unit + integration tests            | Regressions                                                                                                                      | `dotnet test`                                            |
| **Endpoint security test**          | Any anonymous `/api/*` endpoint, whatever the design                                                                             | `EndpointSecurityTests.cs`                               |
| **Workflow contract tests**         | Illegal transitions or the wrong role allowed                                                                                    | Team-written tests from the requirements (section 3)     |
| **Attachment tests**                | Oversized files, disallowed types, renamed files, download without a role                          | Team-written tests from FR-50, FR-51 and FR-53 to FR-56 (local store or Azurite)         |
| **Notification tests**              | Wrong recipients, duplicate logical outbox rows, long text in messages, user action failing when a sender fails, missing non-prod redirect | Team-written tests from FR-40 to FR-46 with fake senders |
| **No live sends in tests**          | Tests emailing people or posting to Teams                                                                                        | Tests use fakes; the test configuration holds no ACS/Teams credentials         |

### B5. Human accountability
1. **The author owns the code, whoever (or whatever) wrote it.** If you can't explain a line, it doesn't merge.
2. **Disclose AI use** in the PR description, including what an agent generated and what you changed.
3. **Two-person rule** for auth, workflow, audit, attachments, notifications and migrations: a second person reviews the change.
4. **Small PRs**: aim for under about 400 changed lines.
5. **Tests come from requirements, not from code.** Tests that only mirror the implementation don't count.

### B6. Escape hatch
If a rule blocks a genuinely good idea, don't bypass it. Raise it with the tech lead, who decides within **15 minutes**. If the answer is yes, record it in a one-line decision note in the repo, so the rules improve instead of being ignored.

## Part C – Rollout for the build day

| When | Activity | Time |
|---|---|---|
| 08:00 kickoff | 10-minute briefing on B1 and B6; the team picks its design and agrees to publish OpenAPI | 10 min |
| 09:30 / 12:15 / 14:15 | Tech lead reviews merged PRs for drift (auth, audit, workflow, secrets, file handling, notification content) | 3 × 10 min |
| 17:00 demo | Show the required tests passing on your own machine as part of the Definition of Done | – |

**Definition of Done additions:** all B4 tests written and passing on `main`; no anonymous `/api/*` endpoints; workflow tests cover every allowed and forbidden transition and the wrong-role case; every PR has the AI disclosure.
