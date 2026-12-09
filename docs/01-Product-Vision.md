# CAR – Product Vision

|             |                                                                                                                                                                                                                                                     |
| ----------- | --------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------- |
| **Product** | CAR – Corrective Action Request management                                                                                                                                                                                                          |
| **Owner**   | Quality Engineering                                                                                                                                                                                                                                 |
| **Status**  | Draft v0.1 – for review with the Quality lead                                                                                                                                                                                                       |
| **Related** | [Product Requirements](02-Product-Requirements.md) · [Architecture Guidelines](04-Architecture-Guidelines.md) · [AI-Assisted Development](03-AI-Assisted-Development-Guidelines-and-Guardrails.md) · [One-Day Build Plan](05-One-Day-Build-Plan.md) |

---

## 1. Vision statement

> **For** quality engineers, production supervisors and plant quality managers at Polaris Manufacturing sites
> **who** need to make sure every nonconformance is contained, understood and permanently fixed,
> **CAR is** a single, auditable system for raising and driving Corrective Action Requests
> **that** makes ownership, status and evidence visible from the moment an issue is found until the fix is verified.
> **Unlike** spreadsheets, email threads and paper forms,
> **CAR** enforces a consistent, audit-ready workflow and gives leaders a live view of open risk.

## 2. Problem today

These are working hypotheses. Validate them with the Quality lead and replace them with measured baselines.

- **Corrective actions are tracked in many places** (spreadsheets, email, shared drives, paper), so nobody can see all open CARs at once.
- **Ownership and due dates are unclear**, so CARs stall between containment and root cause.
- **Evidence for audits** (IATF 16949 / ISO 9001 style) is assembled by hand, which is slow and error-prone.
- **CARs get closed without verification** that the fix worked, so the same issues come back.
- **Leaders can't see** ageing, overdue or high-severity CARs by plant or line until a review meeting.

## 3. Target users

| Persona | Role in CAR | What they need |
|---|---|---|
| **Quality Engineer** (Initiator) | Raises the CAR | Raise a CAR in under 2 minutes; see what happens next |
| **Action Owner** (engineer/supervisor) | Contains, finds root cause, fixes | Clear tasks, due dates, and one place to record the work |
| **Quality Manager** (Approver) | Verifies and closes | Confidence the fix worked; can send it back with a reason |
| **Plant / Quality leadership** (Viewer) | Oversight | Live view of open, overdue and high-severity CARs |
| **Auditor** (internal/external, read-only) | Compliance | A complete, unchangeable history for any CAR |

## 4. Goals and success measures

| Goal | Measure | Target (to confirm) |
|---|---|---|
| One place for all CARs | % of new CARs raised in CAR (not spreadsheets) at the pilot plant | 100% within 4 weeks of go-live |
| Faster closure | Median days from Open to Closed | −25% against the baseline |
| Fewer overdue CARs | % of open CARs past due date | < 10% |
| Audit readiness | Time to produce the evidence pack for one CAR | < 5 minutes (from hours) |
| Fixes that hold | % of closed CARs reopened or repeated within 90 days | Tracked from day 1; target set after the baseline |
| Adoption | Weekly active users at the pilot plant | All quality engineers and owners |

Measures describe the **process**, not individual people. CAR does not rank or score individual employees.
These targets describe a possible future pilot; the local MVP is demonstrated with synthetic data, not a plant rollout.

## 5. Product principles

1. **The workflow is the product.** Every CAR follows the same controlled steps, and the system (not a person's memory) enforces them.
2. **Evidence by default.** Every change is recorded automatically. Users never have to "build" an audit trail.
3. **Fast to raise, hard to skip.** Raising a CAR is quick. Closing one needs real evidence and an approver.
4. **Visible ownership.** Every open CAR has exactly one owner and a due date, and the owner is told when it's theirs, when it's due and when it's late.
5. **Secure and private by design.** Authenticated sign-in, least privilege, and no personal performance metrics.
6. **Start small, ship daily.** Deliver a working slice first (see the [One-Day Build Plan](05-One-Day-Build-Plan.md)), then grow based on real use.

## 6. Scope over time

Deployment is restricted to a developer machine. The roadmap describes feature ideas, not approval for a hosted deployment or plant rollout. The local app may still use approved external services for sign-in, email, Teams and telemetry.

| Horizon              | Focus                   | Highlights                                                                                                                                                                                                                                       |
| -------------------- | ----------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| **MVP (Day 1)**      | Core workflow           | Raise, assign, contain, root cause, correct, verify, close; **evidence attachments**; **email and Teams channel notifications with due-soon/overdue reminders**; audit trail; dashboard; application-managed roles; runs on a developer machine |
| **Next (weeks 1–4)** | Pilot-ready             | Personal Teams notifications and preferences, Polaris email sender domain, attachment previews, structured 5-Why and Fishbone, audit-pack export |
| **Later (quarter)**  | Scale                   | Full 8D, effectiveness checks after closure, SLA escalation by severity, multi-plant reporting/Power BI, links to NCR/ERP/MES part data                                                                                                          |
| **Future**           | Intelligence & partners | AI help suggesting containment and root-cause ideas from similar past CARs (always approved by a person), supplier CAR (SCAR) portal                                                                                                             |

## 7. Out of scope (for now)

- Azure or other hosted/shared deployment, and production or plant-pilot rollout
- CI/CD pipelines and repository guardrails (CI workflows, branch protection, CODEOWNERS, PR templates, analyzer, format and dependency-review checks)
- Replacing the existing NCR / quality management system of record
- Supplier-facing access
- Any automated decision without human approval
- Individual performance reporting

## 8. Key assumptions and open questions

| # | Item | Owner |
|---|---|---|
| Q1 | Confirm that CAR is internal (not supplier-facing) for the MVP. | Quality lead |
| Q2 | Which plant and lines are the pilot? | Product Owner |
| Q3 | Do the CAR fields and workflow match the current Polaris quality procedure? | Quality lead |
| Q4 | Which standard does the audit trail need to satisfy (IATF 16949, ISO 9001, customer-specific)? | Quality lead |
| Q5 | Where do baseline metrics come from (current spreadsheets, QMS reports)? | Product Owner |
| Q6 | Record retention period for closed CARs and their attachments. | Quality / Legal |
| Q7 | Which Teams team/channel receives CAR posts at the pilot plant? Can the M365 admin provision and approve the Teams app/bot required by the Microsoft 365 Agents SDK? | Product Owner / M365 admin |
| Q8 | Is an Azure-managed sender address (`…azurecomm.net`) acceptable for the pilot, or is a Polaris sender domain needed from day one? | Messaging admin |
