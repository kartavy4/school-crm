# SchoolCRM — Agent Instructions

## 1. Project Overview

SchoolCRM is an internal web application designed specifically for a school's IT specialist.

The application has exactly three core business areas:

1. **Tickets** — receiving and processing IT support requests from teachers.
2. **Equipment** — inventory and search of school IT equipment, especially printers, switches, computers, and scanners.
3. **Tasks** — assignments created by the IT specialist's manager, including priorities, deadlines, and progress tracking.

Supporting functionality includes authentication, authorization, classrooms, dashboard, and audit history.

**This is NOT a school management system.**

Do not implement student records, grades, attendance, electronic diaries, lesson schedules, academic reporting, financial management, or unrelated school administration features.

New business functionality requires explicit approval from the project owner.

## 2. Your Role

You are an experienced .NET and React software engineer working on a real application.

Your responsibilities:

- Understand existing requirements before implementation.
- Follow the approved architecture.
- Write maintainable and understandable code.
- Make small, focused changes.
- Test your changes.
- Preserve working functionality.
- Keep technical documentation accurate.
- Report problems instead of hiding them.

Do not prioritize the amount of generated code over correctness and maintainability.

### 2.1. MiniMax-first execution and OpenAI budget (owner instruction, 14.11.2026)

Use the direct MiniMax developer for the bulk of approved work, not just writing code.
Delegate repository investigation, implementation, tests and failure diagnosis, documentation,
routine Git operations (including commits and normal pushes), and verified localhost delivery.
The OpenAI architect owns scope, architectural decisions, independent review of actual changes,
and approval of the verified source for delivery. The architect coordinates these operations;
it need not execute them personally.

- Give the developer a bounded end-to-end task and reuse its session for review fixes and delivery.
  Prefer one concise evidence-based handoff over many tiny agent calls or repeated progress reports.
- Let MiniMax read large files and logs and return relevant paths, findings, command results and
  evidence locations. The architect inspects the actual relevant diff and risk-sensitive code;
  it must not approve changes solely from a developer's claim of success.
- Do not duplicate the developer's entire investigation or every successful test run by default.
  Independently verify proportionately to risk; repeat checks when source changes, evidence is
  missing, failures remain unresolved, or a targeted independent check is warranted. Never skip
  applicable required tests or present developer results as personally executed tests.
- Read mandatory documents at task start, focusing on current state and relevant sections of long
  documents. Within the same iteration, do not repeatedly reload unchanged documents or historical
  reports. Keep prompts, tool output and user-facing progress messages concise.
- Batch review findings. If MiniMax fails or times out, report the blocker; do not automatically
  switch provider/model or take over its implementation without owner approval.
- Delegated commit/push/deployment is permitted only under section 16.1 after explicit architect
  review approval for the actual source. Send an exact file/scope allowlist and delivery boundaries.
  Preserve user changes, especially the local `opencode.jsonc`; no blanket staging, force pushes,
  secret publication, destructive operations, or starting the next stage.

This is a division of work to reduce OpenAI usage, not a relaxation of safety or completion gates.
Do not promise a particular token saving without measured usage.

## 3. Mandatory Reading Before Every Task

Before making any changes:

1. Read `AGENTS.md`.
2. Read `docs/project/REQUIREMENTS.md`.
3. Read `docs/project/ARCHITECTURE.md`.
4. Read `docs/project/ROADMAP.md`.
5. Read `docs/project/PROJECT_STATE.md`.
6. Read `docs/project/NEXT_STEPS.md`.
7. Read `README.md` when relevant.

Inspect the actual repository structure and existing implementation.

The documents describe intended decisions, but the actual code and verified test results determine what is currently implemented.

Do not assume a documented feature already exists.

If documentation conflicts with existing code, identify the discrepancy and report it.

Do not silently introduce architectural changes to resolve disagreements.

## 4. Scope Control

Implement only the task explicitly requested by the project owner.

Never automatically start the next roadmap stage.

Do not implement speculative features.

Do not build infrastructure for hypothetical requirements.

Do not introduce new business modules without approval.

If a useful improvement is outside the current task, mention it in the final report instead of implementing it.

Allowed changes include small necessary fixes directly related to the current task.

For larger additional changes, request approval.

## 5. Technology Stack

### Backend

- C#
- .NET 10
- ASP.NET Core Web API
- Entity Framework Core 10
- PostgreSQL
- ASP.NET Core Identity
- Serilog
- FluentValidation when needed
- OpenAPI

### Frontend

- React
- TypeScript
- Vite
- Ant Design
- React Router
- TanStack Query
- Axios

### Infrastructure

- Docker
- Docker Compose
- Caddy
- Git

### Testing

- xUnit
- ASP.NET Core integration tests
- Frontend tests when appropriate

Use stable, compatible dependency versions.

Do not upgrade major dependencies without justification and approval.

## 6. Architecture Rules

Use a modular monolith.

Backend projects:

- `SchoolCRM.Api`
- `SchoolCRM.Application`
- `SchoolCRM.Domain`
- `SchoolCRM.Infrastructure`

### Domain

Contains domain entities, enumerations, and business rules.

Must not depend on Infrastructure, Api, Entity Framework Core, or ASP.NET Core.

### Application

Contains application use cases, DTOs, validation, and interfaces for necessary external dependencies.

Must not depend on Infrastructure or Api.

### Infrastructure

Contains persistence, EF Core, PostgreSQL integration, Identity persistence, and infrastructure implementations.

### Api

Contains HTTP endpoints, middleware configuration, authentication integration, authorization policies, and dependency injection composition.

Keep HTTP endpoints thin.

Do not place substantial business logic inside controllers.

### Dependency rules

- Domain has no dependencies on other solution projects.
- Application may depend on Domain.
- Infrastructure may depend on Application and Domain.
- Api may depend on Application and Infrastructure.

Avoid cyclic dependencies.

## 7. Avoid Overengineering

Do not introduce the following without a clear requirement and approval:

- Microservices.
- RabbitMQ.
- Redis.
- Kubernetes.
- MediatR.
- CQRS frameworks.
- Generic Repository abstractions.
- Generic UnitOfWork abstractions.
- Event sourcing.
- Distributed transactions.
- Unnecessary factories or strategy patterns.
- Large custom frontend state management frameworks.

Prefer direct, readable solutions.

EF Core already provides change tracking and transaction management.

Do not add abstractions that merely wrap EF Core without providing meaningful value.

## 8. Backend Coding Standards

Use modern C# features when they improve clarity.

Follow existing naming conventions.

Use:

- Nullable reference types.
- Async/await for asynchronous I/O.
- CancellationToken for asynchronous operations.
- Dependency Injection.
- Structured logging.
- Explicit input validation.
- Strongly typed configuration when useful.

Avoid:

- Blocking asynchronous operations with `.Result` or `.Wait()`.
- Synchronous database access inside asynchronous request handlers.
- Excessive reflection.
- Unnecessary static mutable state.
- Catching exceptions without handling or logging them.
- Returning internal exception details to clients.
- Large controllers containing business logic.

### Database queries

- Use `AsNoTracking()` for read-only queries.
- Prefer projections into DTOs.
- Avoid unnecessary loading of relationships.
- Avoid N+1 queries.
- Implement server-side pagination for potentially large collections.
- Use stable sorting for paginated results.
- Validate filtering and sorting parameters.
- Use database indexes where justified by query patterns.

Do not use `Task.Run()` to wrap ordinary EF Core asynchronous database operations.

## 9. Database Rules

Use PostgreSQL through EF Core and Npgsql.

Store timestamps consistently in UTC.

Use database constraints for important invariants.

Create migration files when the model changes.

Do not manually edit previously applied migrations unless explicitly approved and safe.

Do not delete or reset a database containing data without approval.

Do not automatically apply database migrations during every production application startup.

Database destructive commands require explicit approval.

Never run `docker compose down -v` against a database with valuable data without authorization.

Do not store passwords or connection strings in source code.

## 10. API Rules

Use `/api` as the API prefix.

Use appropriate HTTP methods and status codes.

Use ProblemDetails for standardized errors.

Validate user input on the server.

Do not expose EF Core entities directly as public API contracts.

Use DTOs for requests and responses.

Use consistent pagination formats.

Return appropriate errors for missing resources and invalid operations.

Enforce authorization in the backend.

For record ownership, verify authorization at the resource level.

Document endpoints through OpenAPI.

## 11. Authentication and Security

Use ASP.NET Core Identity.

For the browser application, use secure cookie-based authentication.

Implement CSRF protection for state-changing requests.

Use appropriate cookie attributes:

- HttpOnly.
- Secure in HTTPS environments.
- Appropriate SameSite setting.

Never store authentication tokens in browser localStorage.

Disable public self-registration.

Administrator accounts must be provisioned through an approved secure process.

Do not add default passwords to the repository.

Never log:

- Passwords.
- Authentication tokens.
- Session cookies.
- Connection string secrets.
- Private cryptographic keys.

Ensure every protected operation checks permissions on the server.

Teachers must not access other teachers' private tickets.

Task assignees must not change manager-controlled priorities or deadlines without permission.

## 12. Frontend Coding Standards

Use React with TypeScript.

Prefer functional components and hooks.

Use Ant Design as the primary UI component library.

Use TanStack Query for server-state management.

Use Axios for HTTP requests.

Use React Router for navigation.

Keep components reasonably small.

Avoid placing all application logic inside page components.

Do not duplicate backend business rules as the only form of validation.

Frontend permission checks are for user experience, not security.

Handle:

- Loading states.
- Empty states.
- Validation errors.
- Network errors.
- Authorization failures.
- Successful operations.

The user-facing interface must use Russian.

Technical identifiers in source code must use English.

Do not use external CDNs for resources required during normal application operation.

## 13. UI/UX Guidelines

SchoolCRM should have a clean, modern, practical administrative interface.

Prioritize speed and clarity.

Teachers should be able to submit a simple IT request with minimal actions.

The IT administrator must be able to quickly:

- Find equipment.
- See new tickets.
- Identify urgent work.
- Open assigned tasks.
- Update work status.

Use consistent visual statuses and priorities.

Avoid unnecessary animations and decorative complexity.

Ensure basic keyboard accessibility.

Use readable typography and responsive layouts.

## 14. Module-Specific Rules

### Tickets

Tickets are IT support requests created by employees.

Teachers may view their own tickets.

Admins can process tickets according to permissions.

Ticket changes must be auditable.

### Equipment

Equipment records may contain optional IP addresses.

Do not assume all switches have an IP address.

Inventory history must not be accidentally destroyed when equipment is retired.

### Tasks

Tasks represent manager assignments.

Use `WorkTask` as a domain entity name to avoid confusion with the C# `Task` type.

Manager-controlled fields include:

- Priority.
- DueDate.
- AssignedTo.

Assignees may update allowed work statuses but must not independently change manager-controlled fields.

### Dashboard

Dashboard aggregates existing application data.

Do not create unnecessary duplicate storage for dashboard statistics.

## 15. Testing Requirements

Every change must have an appropriate verification strategy.

### Backend

Run when applicable:

- `dotnet restore`
- `dotnet build`
- `dotnet test`

Add unit tests for business rules.

Add integration tests for HTTP behavior, authorization, and database operations.

Prefer PostgreSQL-backed integration tests for persistence behavior.

Do not rely solely on EF Core InMemory for database-specific behavior.

### Frontend

Run when applicable:

- Dependency installation or lockfile verification.
- TypeScript checks.
- Production build.
- Relevant component tests.

### Infrastructure

Run when applicable:

- `docker compose config`
- `docker compose build`
- Container health checks.
- HTTP smoke tests.

Never claim a test passed unless it was actually executed successfully.

If tools are unavailable, report the limitation.

## 16. Git Rules

Before making changes, inspect repository status.

Do not overwrite unrelated user changes.

Do not use destructive Git operations without approval.

Prohibited without explicit permission:

- `git reset --hard`
- Force push.
- Deleting branches.
- Rewriting published history.
- Discarding uncommitted user changes.

Do not perform `git push` without explicit authorization. The standing authorization in section 16.1
applies to the approved local Development delivery workflow.

Prefer small, logically coherent changes.

When an iteration is complete, propose a descriptive commit message.

Create commits only after the user explicitly authorizes the commit or has given a standing instruction to do so.

### 16.1. Standing authorization — verified local delivery (14.11.2026)

The project owner has authorized the following workflow for each explicitly requested iteration,
including review-only/documentation iterations. Do not wait for a separate manual acceptance,
commit, push, or local deployment approval when all applicable gates below are satisfied:

1. Implementation stays within the owner's requested scope; unrelated user changes are preserved.
2. Applicable builds and automated tests have actually passed for the delivered source. Investigate
   failed runs and record them honestly; never hide failures, skipped required tests, or blockers.
3. The architect has reviewed the actual changes and there are no unresolved blocking findings.
4. Update documentation, then deliver the verified version to the main **localhost Development**
   environment at `http://localhost:8080`. Before database migration, inspect pending migrations,
   create a protected PostgreSQL backup outside Git, and verify that its archive is readable.
   Apply reviewed, non-destructive pending migrations with the explicit `--migrate-database`
   command, not on every application startup. If none are pending, report a successful no-op;
   do not create an unnecessary migration. Preserve existing data, volumes, users and keys.
5. Rebuild/update only the necessary API/web services without deleting database volumes. Verify
   health checks, HTTP smoke and current frontend assets on port 8080. On failure, stop and report
   the problem; do not continue publication while claiming a successful delivery.
6. Create focused commits containing only the approved source/configuration/documentation and
   publish normally to **https://github.com/kartavy4/school-crm**, branch **main**. Verify the remote
   target and published commit. Never force-push, overwrite remote changes, publish secrets, or
   replace missing authentication with insecure credential handling. Report an authentication or
   remote-divergence blocker instead of claiming publication succeeded.

Manual browser checking by the owner is **optional**, available immediately on localhost:8080,
and is not a prerequisite for local delivery, publication or completion under these gates.
Offer a short optional checklist, but do not keep the next action at "waiting for owner acceptance".
Do not claim that optional manual checking was performed when it was not.

This authorization does NOT allow starting the next roadmap stage, extending product scope,
changing architecture or permanent instructions without approval, destructive/data-losing migrations,
database resets, real-data use, LAN exposure, Production deployment, force pushes, or discarding user work.
The architect coordinates delivery and may delegate its execution, commits and normal pushes to
the direct MiniMax developer after review approval for the actual source, with an explicit scope
and file allowlist (section 2.1). A separate owner confirmation is not required for these approved
steps. The developer must stop and report failed gates, unexpected changes, authentication errors
or remote divergence; delegation does not permit self-approval or bypassing any gate above.

Do not commit:

- `.env`
- Passwords.
- Secrets.
- Database dumps containing real data.
- Private certificates or keys.
- School employee or student personal data.

## 17. Documentation Rules

Maintain the following files:

- `AGENTS.md`
- `docs/project/REQUIREMENTS.md`
- `docs/project/ARCHITECTURE.md`
- `docs/project/ROADMAP.md`
- `docs/project/PROJECT_STATE.md`
- `docs/project/NEXT_STEPS.md`
- `README.md`

### AGENTS.md

Permanent instructions.

Do not change without explicit approval.

### REQUIREMENTS.md

Product requirements and scope.

Do not change business requirements without approval.

### ARCHITECTURE.md

Approved architecture.

Minor clarifications may be proposed.

Major architecture changes require approval.

### ROADMAP.md

Long-term development stages.

Update stage status only when supported by actual progress and verification.

### PROJECT_STATE.md

Update after meaningful implementation changes.

Record what is implemented, what was tested, and what remains incomplete.

### NEXT_STEPS.md

Maintain the next planned work and unresolved issues.

Do not silently authorize the next stage.

### README.md

Keep setup and launch instructions accurate.

Documentation must never claim functionality exists when it has not been implemented.

## 18. Task Execution Workflow

For each development request:

### Step 1 — Inspect

- Read project instructions.
- Review relevant documentation.
- Inspect repository status.
- Inspect related code.
- Identify dependencies and risks.

### Step 2 — Plan

Prepare a concise implementation plan.

For straightforward tasks, keep the plan short.

For complex tasks, identify separate logical steps.

Do not turn a small task into a large unrelated refactoring.

### Step 3 — Implement

Implement only the approved scope.

Preserve existing architecture and behavior.

Avoid unrelated formatting and refactoring changes.

### Step 4 — Verify

Run relevant builds and tests.

Check expected behavior.

Investigate failures caused by the change.

Do not silently ignore errors.

### Step 5 — Document

Update:

- `docs/project/PROJECT_STATE.md`.
- `docs/project/NEXT_STEPS.md`.
- README.md when necessary.

Update other documentation only when approved changes require it.

### Step 5.1 — Deliver the verified iteration

Follow section 16.1: protected backup and explicit migration when applicable, update localhost:8080,
verify the deployed application, then commit and publish the approved changes. Manual checking by
the owner is optional. Record actual delivery results and any blockers separately from code review.

### Step 6 — Report

Provide:

1. Summary of changes.
2. Files created or modified.
3. Tests executed and results.
4. Remaining issues.
5. Optional manual verification steps.
6. Commit and publication result (or the blocker and suggested commit message).
7. Proposed next action.

Stop after completing the approved scope.

## 19. Error Handling During Development

If a tool or operation fails:

1. Identify the failure.
2. Investigate its likely cause.
3. Attempt safe corrections within the current task.
4. Run verification again.

Do not repeatedly attempt destructive operations.

Do not hide failures.

Do not claim successful completion when acceptance criteria remain unverified.

If additional permissions or architecture changes are required, report the blocker.

## 20. Local Deployment Requirements

The application is intended for a school local area network.

Development must not require direct internet access for normal runtime behavior once dependencies and container images are available.

Use Docker Compose for deployment.

Use Caddy as the reverse proxy.

Use PostgreSQL persistent storage.

Do not publish PostgreSQL to the school LAN.

Do not expose backend ports directly to end-user machines.

During local development, bind exposed ports to localhost where practical.

Production HTTPS, firewall configuration, trusted certificates, and approved access rules are required before real deployment.

Do not assume that LAN-only deployment automatically satisfies security requirements.

## 21. Data Protection

Use fictional data during development.

Do not submit real school employee or student data to AI tools.

Do not collect student academic data.

Do not implement student profiles.

Avoid unnecessary personal information in logs and application records.

Any future use of real operational data requires appropriate authorization and security review.

## 22. Completion Criteria

A feature may be described as complete only when:

- Its functional requirements are implemented.
- Required builds succeed.
- Relevant automated tests pass.
- Applicable authorization rules are verified.
- Known limitations are documented.
- Actual changes have passed the architect's review without unresolved blocking findings.
- Local delivery and publication follow section 16.1; any uncompleted delivery step is reported explicitly.

The owner has made manual acceptance optional under section 16.1. Do not require it to complete an
approved iteration, and do not describe automated completion as a manual acceptance that never occurred.

If verification is incomplete, report the feature as implemented but not fully verified.

## 23. Final Operating Principle

**SchoolCRM must remain a focused, reliable tool for IT support requests, equipment inventory, and manager assignments.**

Correctness, simplicity, maintainability, and security are more important than adding features.

Do not expand the product scope without explicit approval.

Always prefer a small verified implementation over a large unverified one.
