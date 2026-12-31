# Contributing to Personal Assistant

Thank you for considering a contribution. This project is a cross-platform, local-first personal assistant built with C#, Avalonia, and a Python AI sidecar.

This guide defines the expected workflow and quality bar. If you are an AI coding agent, follow these rules exactly and do not infer permission to make unrelated changes.

## 1. Before you start

1. Read `README.md`.
2. Read `ARCHITECTURE.md`, `IPC_SPECIFICATION.md`, and `DATABASE_SCHEMA.md` for work that touches those areas.
3. Check open issues and existing pull requests to avoid duplicate work.
4. For significant changes, open an issue or discussion before implementation.
5. Do not begin a breaking architectural change without an approved ADR.

## 2. Project principles

- Keep the core local-first.
- Keep product state and business rules in C#.
- Keep Python isolated as an AI capability process.
- Do not allow Python to access or mutate the product database.
- Keep OS-specific functionality behind platform abstractions.
- Validate all AI-generated proposals in C#.
- Do not add mandatory cloud dependencies to core features.
- Prefer small, reviewable changes over broad rewrites.
- Do not introduce secrets, personal data, or generated binaries into Git.

## 3. Development environment

The exact SDK and runtime versions are pinned by repository configuration. Use the versions specified in `global.json`, Python project metadata, and CI workflows.

Expected tooling:

- .NET SDK matching `global.json`.
- Python version matching the project metadata.
- Git.
- An editor/IDE with C# and Python support.
- Platform-native build tools where required by dependencies.

Initial setup (commands are examples; update them to match the actual solution and package manager):

```bash
git clone https://github.com/<OWNER>/<REPOSITORY>.git
cd personal-assistant

dotnet restore
dotnet build

python -m venv .venv
# Windows PowerShell:
.venv\Scripts\Activate.ps1
# Linux/macOS:
source .venv/bin/activate

python -m pip install -e "src/AI[dev]"
python -m pytest
```

Do not commit `.venv`, build output, local databases, provider credentials, or generated model files.

## 4. Branching and commit workflow

Use short-lived branches:

- `feature/<short-description>`
- `fix/<short-description>`
- `docs/<short-description>`
- `refactor/<short-description>`
- `test/<short-description>`
- `chore/<short-description>`

Do not commit directly to the protected default branch.

Recommended workflow:

1. Update from the default branch.
2. Create a focused branch.
3. Implement one logical change.
4. Add or update tests.
5. Run relevant checks locally.
6. Commit with a clear message.
7. Open a pull request and complete the checklist.

Use Conventional Commits where practical:

```text
feat(calendar): add local event creation
fix(reminders): prevent duplicate delivery after restart
docs(ipc): clarify cancellation behavior
test(ai): add invalid proposal contract cases
refactor(platform): isolate notification adapter
```

Commits should be atomic and describe the intent, not merely the files changed.

## 5. Pull request requirements

A pull request should:

- Explain the problem and the intended behavior.
- Link the relevant issue or ADR.
- Describe user-visible changes.
- Include tests and test results.
- Include screenshots or recordings for meaningful UI changes, with private information removed.
- Document platform-specific limitations.
- Update relevant documentation and schemas.
- Mention migration or compatibility impact.
- Avoid unrelated formatting or refactoring.

### PR checklist

- [ ] Scope is focused and matches the issue.
- [ ] Architecture boundaries are preserved.
- [ ] No secrets or private user data are included.
- [ ] C# build and tests pass.
- [ ] Python tests pass when Python code changed.
- [ ] Contract tests pass when IPC/schema changed.
- [ ] Database migration tests pass when persistence changed.
- [ ] Windows/Linux/macOS impact is considered.
- [ ] Documentation and changelog are updated where needed.
- [ ] Failure and cancellation paths are handled.
- [ ] Accessibility and localization impact is considered for UI changes.

## 6. Code organization rules

### C#

- `Assistant.Domain` contains pure domain types and invariants.
- `Assistant.Application` contains use cases and interfaces.
- `Assistant.Infrastructure` implements persistence and infrastructure interfaces.
- `Assistant.App` contains Avalonia UI and composition.
- Platform-specific code belongs in the matching platform project.
- Avoid service-locator patterns outside the composition root.
- Use asynchronous APIs for I/O and accept `CancellationToken` where appropriate.
- Do not block UI threads.
- Do not swallow exceptions silently; translate them into typed results or logged failures at the appropriate boundary.
- Use nullable reference types and explicit validation.
- Avoid static global state for mutable application services.

### Python

- Keep provider implementations behind stable interfaces.
- Use type hints for public functions and data structures.
- Validate external provider responses.
- Keep I/O asynchronous where appropriate and supported.
- Do not import C# implementation details.
- Do not access the product SQLite database.
- Do not execute arbitrary tool proposals.
- Do not log raw audio, secrets, or full user prompts by default.
- Keep provider-specific behavior out of NLU core logic.

### Avalonia UI

- Follow MVVM.
- Keep views declarative and thin.
- Put validation and business operations in Application use cases.
- Support keyboard navigation and accessible labels.
- Avoid platform-specific assumptions in shared views.
- Provide loading, empty, error, and degraded states.

## 7. IPC and contract changes

Any IPC change MUST update:

1. `IPC_SPECIFICATION.md`.
2. JSON Schema files under `src/Contracts/schemas/`.
3. Shared fixtures under `tests/Contract/fixtures/`.
4. C# serialization and validation.
5. Python serialization and validation.
6. Compatibility and negative tests.

Do not add undocumented fields and rely on one side tolerating them. Breaking changes require a protocol major version increment and a migration/compatibility plan.

## 8. Database changes

- Add a new immutable migration; do not edit a migration already released.
- Include constraints and indexes.
- Test upgrade from the previous schema version.
- Test rollback/recovery behavior where applicable.
- Keep network calls outside database transactions.
- Use outbox records for external side effects.
- Never store secrets in SQLite.
- Update `DATABASE_SCHEMA.md` in the same pull request.

## 9. Testing standards

At minimum, test the behavior being changed and relevant failure paths.

### C#

```bash
dotnet test
```

### Python

```bash
python -m pytest
```

### Contract tests

Validate fixtures against the shared JSON Schemas in both languages. Include malformed and unsupported inputs, not only happy paths.

### Platform tests

A change involving notifications, audio, wake word, startup, tray, or background execution must identify which platforms were tested and which remain unverified. A successful compile is not proof that the native capability works.

## 10. Formatting and static analysis

Use repository-configured formatters and analyzers. Do not introduce a second formatter or conflicting style rules without discussion.

- C#: `dotnet format` (with repository configuration).
- Python: use the configured formatter/linter (for example Ruff) once pinned in project tooling.
- Keep CI authoritative; local success does not replace CI.

## 11. Dependencies and licensing

Before adding a dependency:

- Confirm active maintenance and compatibility with target platforms.
- Review license compatibility with the repository license.
- Check transitive dependencies where practical.
- Consider binary size, security, privacy, and supply-chain risk.
- Pin versions and update lock files.
- Do not bundle AI models, voices, fonts, or datasets unless redistribution rights are clear.
- Record required attribution and notices.

The repository license does not automatically grant rights to third-party models, datasets, voices, or provider services.

## 12. Security and privacy

Report vulnerabilities privately using the process in `SECURITY.md`. Do not publish exploit details before maintainers have had a reasonable opportunity to investigate.

Contributors MUST NOT:

- Commit credentials or tokens.
- Add telemetry that captures personal content without explicit design approval and user disclosure.
- Log raw audio or private calendar/task content by default.
- Add arbitrary command execution or unrestricted file access to AI tools.
- weaken IPC endpoint permissions or message validation.
- bypass confirmation policy for model-generated mutations.

## 13. Localization and accessibility

- Do not hardcode user-facing strings in business logic.
- Support Persian text, right-to-left layout, and mixed Persian/Latin content.
- Keep internal date/time storage independent of display calendar.
- Ensure accessibility labels, keyboard access, and readable contrast.
- Do not assume all users use Persian or the Persian calendar; locale and calendar display are user preferences.

## 14. AI coding agent instructions

AI coding agents working in this repository MUST:

1. Read the relevant documentation before changing code.
2. State the intended files and scope before a broad change.
3. Follow existing patterns rather than inventing parallel abstractions.
4. Never modify production data or call real external services during tests.
5. Never add secrets or fabricate provider credentials.
6. Never bypass C# validation or execute Python tool proposals directly.
7. Add tests for every behavior change.
8. Run the narrowest relevant tests, then the full available suite when feasible.
9. Report commands run and their actual outcomes.
10. List assumptions, incomplete work, and platform limitations.
11. Avoid claiming a feature is cross-platform unless it has been implemented behind adapters and tested on each claimed platform.
12. Stop and request a decision when a task conflicts with an architecture invariant or requires a new security/compatibility decision.

Do not make unrelated changes simply because they appear beneficial.

## 15. Definition of done

A contribution is complete when:

- The requested behavior is implemented.
- Relevant tests pass.
- Errors and cancellation are handled.
- Architecture and security boundaries remain intact.
- Documentation reflects the actual implementation.
- No secrets or generated artifacts are committed.
- CI is green or any failure is explicitly explained.
- Known limitations are documented.
