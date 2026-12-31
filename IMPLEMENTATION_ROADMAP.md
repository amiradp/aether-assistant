# Personal Assistant — Implementation Roadmap

> Status: Proposed delivery plan  
> Strategy: Local-first vertical slices, then optional integrations  
> Target platforms: Windows, Linux, macOS  
> Primary stack: C# / .NET + Avalonia + Python sidecar

## 1. Purpose

This roadmap turns the architecture into a sequence of verifiable milestones. It is designed for a small team or AI-assisted solo development. Each phase has an explicit outcome, dependencies, acceptance criteria, and exit gate.

The roadmap is not a promise of dates. Do not begin later phases merely because earlier code compiles; advance when the acceptance criteria are met.

## 2. Delivery strategy

Build a working local-first product before adding cloud complexity.

Recommended order:

1. Repository, build, and architecture skeleton.
2. Local persistence and core task/calendar/reminder use cases.
3. Avalonia shell and usable UI.
4. Python sidecar and IPC contract.
5. Text-based AI interpretation and safe tool proposals.
6. Voice input/output and wake-word capability.
7. Native notifications and background behavior per platform.
8. Google Calendar integration.
9. Optional cloud sync and memory.
10. Packaging, hardening, accessibility, and stable release.

This sequence deliberately makes reminders and core data independent of AI. The application must remain useful if Python is not installed, crashes, or has no configured provider.

## 3. Milestone 0 — Product decisions and repository foundation

### Deliverables

- Repository created with selected open-source license.
- `README.md`, `LICENSE`, `SECURITY.md`, `CHANGELOG.md`.
- This documentation set committed.
- `.editorconfig`, `.gitignore`, `global.json`, Python project metadata.
- C# solution and placeholder projects.
- GitHub Actions baseline for restore, build, lint, and tests.
- ADR template and initial ADRs for stack, process boundary, local-first data ownership.

### Acceptance criteria

- Clean clone can restore and build the empty solution.
- Python environment can be created from documented metadata.
- CI runs on Windows, Linux, and macOS.
- No machine-specific paths or secrets are required.
- License and third-party asset policy are visible.

### Exit gate

All three platform CI jobs pass for the skeleton. A build-only result is acceptable at this phase; it does not claim native feature parity.

## 4. Milestone 1 — Domain and local persistence

### Scope

Implement the core domain and SQLite persistence without AI or external services.

### Deliverables

- Domain entities/value objects for tasks, calendar events, reminders.
- Application use cases for create/update/complete/cancel.
- SQLite connection management and migration runner.
- Initial schema migration.
- Repository implementations.
- Unit and integration tests.
- Basic import/export or backup design, at least for database recovery.

### Acceptance criteria

- Tasks and events can be created, queried, updated, and deleted/cancelled through use cases.
- Reminders persist across application restarts.
- Invalid time ranges and invalid state transitions are rejected.
- Foreign keys and indexes are active.
- Migration tests work from an empty database.
- Application tests run without Avalonia or Python.
- No secret values are written to SQLite.

### Exit gate

Core use cases pass tests with a temporary SQLite database. A simulated restart recovers pending reminders.

## 5. Milestone 2 — Avalonia desktop shell

### Scope

Create a cross-platform user interface over the existing Application layer.

### Deliverables

- Avalonia application bootstrap and dependency injection.
- MVVM conventions and navigation.
- Main dashboard.
- Task list and task editor.
- Internal calendar view (initial basic day/week/month representation).
- Reminder list and reminder details.
- Settings shell with locale/time-zone selection.
- Persian RTL and English LTR layout support.

### Acceptance criteria

- UI does not contain SQL or business rules.
- All mutations go through Application use cases.
- Keyboard navigation works for core flows.
- Empty, loading, validation, and error states exist.
- UI can run without Python and without internet.
- Build launches on all three target OSs, with native behavior gaps documented.

### Exit gate

A user can manage tasks and internal calendar events from the desktop UI with network disconnected.

## 6. Milestone 3 — Reminder engine and platform notifications

### Scope

Make reminders reliable and visible through OS-native capabilities.

### Deliverables

- Durable scheduler service.
- Startup reconciliation of overdue and pending reminders.
- Notification abstraction and initial adapters.
- Snooze/dismiss flows.
- Idempotent delivery tracking.
- OS startup/background capability investigation and platform implementation plan.

### Acceptance criteria

- Reminder is persisted before success is reported.
- Restart does not lose pending reminders.
- A reminder is not delivered twice under normal retry/restart scenarios.
- Scheduler works while AI sidecar is stopped.
- Unsupported native capabilities are reported honestly.
- Full-app-termination behavior is documented per OS; no false guarantee is made.

### Exit gate

Automated scheduler tests pass and at least one native notification path is verified on each claimed platform, or the platform is explicitly marked experimental.

## 7. Milestone 4 — Python sidecar and IPC

### Scope

Establish the process boundary before integrating real AI providers.

### Deliverables

- Python package and executable entry point.
- C# sidecar process supervisor.
- Named Pipe transport for Windows.
- Unix Domain Socket transport for Linux/macOS.
- Handshake and protocol version validation.
- Request/response/event envelopes.
- Health, ping/pong, cancellation, shutdown.
- Shared JSON Schemas and contract fixtures.
- Crash detection, restart policy, timeouts, and bounded concurrency.

### Acceptance criteria

- C# starts and stops Python sidecar cleanly.
- Incompatible protocol versions are rejected.
- Malformed and oversized messages are rejected.
- Concurrent requests correlate correctly.
- Sidecar crash does not crash the desktop app or scheduler.
- C# and Python contract tests use the same fixtures.
- No database access exists in Python code.

### Exit gate

A fake `nlu.interpret` operation completes end-to-end through IPC on Windows, Linux, and macOS CI.

## 8. Milestone 5 — Text AI and safe tool proposals

### Scope

Allow users to type natural-language requests and receive useful interpretations.

### Deliverables

- Provider interface and capability registry.
- At least one local or mock provider for development.
- At least one optional remote provider adapter if credentials and terms permit.
- Persian-capable NLU prompt/structured output strategy.
- Tool proposal schemas for task, event, and reminder operations.
- Host-side validation, confirmation, and idempotency.
- Conversation context minimization and user-facing error handling.

### Acceptance criteria

- User can type a natural-language request and receive an answer or clarification.
- AI can propose task/event/reminder creation using structured data.
- Invalid dates and ambiguous time expressions cause clarification rather than fabricated values.
- C# validates every proposal before execution.
- User confirmation policy is enforced by C#, not model output.
- Provider outage leaves manual task/calendar/reminder flows working.
- Remote provider use is controlled by settings and disclosed to the user.

### Exit gate

A test suite demonstrates successful, invalid, ambiguous, malicious, and provider-failure scenarios.

## 9. Milestone 6 — Voice interaction

### Scope

Add speech input/output and activation modes without coupling core logic to a specific vendor.

### Deliverables

- Audio capture abstraction and platform adapters.
- STT adapter interface and at least one usable Persian-capable implementation.
- TTS adapter interface and initial voice implementation.
- Push-to-talk/shortcut activation.
- Wake-word interface and one implementation where licensing/platform support is acceptable.
- Device selection and permission UI.
- Audio diagnostics and privacy controls.

### Acceptance criteria

- User can trigger voice capture using a shortcut.
- Transcribed text follows the same NLU path as typed input.
- TTS output can be interrupted/stopped.
- Wake word can be enabled/disabled independently.
- Microphone permission denial is handled gracefully.
- Audio is not persisted by default.
- Unsupported platform/audio backends are clearly reported.

### Exit gate

Voice interaction is verified on each platform claimed in release notes. Wake-word support may be marked experimental on platforms where robust background capture is not available.

## 10. Milestone 7 — Google Calendar integration

### Scope

Connect the internal calendar to Google Calendar through an optional adapter.

### Deliverables

- OAuth authorization and callback flow.
- Credential storage through OS secret store.
- Google Calendar adapter.
- Sync account model and status UI.
- Outbox and sync cursor implementation.
- Conflict detection and user-visible resolution.
- Disconnect and credential revocation flow.

### Acceptance criteria

- Local calendar works without Google connection.
- Connect/disconnect is user-controlled.
- Tokens are not stored in plaintext in SQLite or logs.
- Sync retries are idempotent.
- Network failure does not block local edits.
- Conflicts are not silently overwritten.
- Provider quota and authorization errors are surfaced clearly.

### Exit gate

Create/update/cancel and inbound sync scenarios pass integration tests using a test account or mocked API.

## 11. Milestone 8 — Local memory and optional cloud sync

### Scope

Add useful assistant memory while preserving user control and local-first behavior.

### Deliverables

- Memory data model and retrieval interface.
- Explicit memory categories and retention settings.
- Local search/indexing approach.
- Cloud sync adapter and backend contract (only if a backend is selected).
- Encryption and key-management ADR.
- Conflict handling and deletion propagation.
- Export and delete controls.

### Acceptance criteria

- Local memory works with network disabled.
- User can inspect, disable, export, and delete stored memory.
- Cloud sync is opt-in.
- Secret and key handling is documented and tested.
- Deletions propagate according to the sync contract.
- The app remains usable when cloud service is unavailable.

### Exit gate

Security review approves the data flow and key-management approach before public cloud-sync release.

## 12. Milestone 9 — Release engineering and stable launch

### Deliverables

- Native packaging for Windows, Linux, macOS.
- Versioned Python sidecar bundle.
- Platform signing/notarization where applicable.
- Installer/uninstaller and clean upgrade behavior.
- Crash diagnostics with privacy redaction.
- Accessibility and localization review.
- Performance and resource usage tests.
- SBOM/dependency inventory and license notices.
- Release notes and update policy.

### Acceptance criteria

- Clean install, upgrade, uninstall, and data-preservation paths are tested.
- Release artifacts include checksums and build metadata.
- No required feature silently fails on a supported OS.
- Security and privacy documentation matches actual behavior.
- Backup and restore are tested.
- CI produces reproducible, traceable artifacts to the extent supported by toolchains.

### Exit gate

Maintainers approve the release checklist and all blocking issues are closed.

## 13. Cross-cutting workstreams

These activities run across milestones:

### 13.1 Quality

- Keep unit, integration, contract, and E2E tests separate.
- Add regression tests for every fixed bug.
- Maintain a test matrix for OS, architecture, and relevant runtime versions.

### 13.2 Localization

- Persian and English are initial localization targets.
- Separate locale from calendar system and time zone.
- Test RTL, mixed-script input, digits, punctuation, and accessibility.

### 13.3 Security

- Threat model IPC, AI proposals, OAuth, local files, and update mechanism.
- Use least privilege and OS credential stores.
- Review every new permission and tool capability.
- Do not ship arbitrary command execution as an AI tool.

### 13.4 Performance

Track:
- cold startup time;
- memory usage with sidecar stopped/started;
- idle CPU usage;
- reminder delivery latency;
- database query latency;
- voice round-trip latency.

Do not set arbitrary performance promises until baseline measurements exist.

## 14. Suggested issue labels

- `area:domain`
- `area:application`
- `area:ui`
- `area:ai`
- `area:ipc`
- `area:database`
- `area:platform-windows`
- `area:platform-linux`
- `area:platform-macos`
- `area:integrations`
- `type:bug`
- `type:feature`
- `type:docs`
- `type:security`
- `priority:p0` through `priority:p3`
- `status:blocked`
- `good first issue`

## 15. Release stages

| Stage | Meaning | Expected scope |
|---|---|---|
| Prototype | Architecture and technical feasibility | Local core, no stability promise |
| Alpha | End-to-end core flows | Internal calendar, reminders, sidecar, text AI |
| Beta | Broader user testing | Voice, platform adapters, hardening |
| 1.0 | Stable local-first product | Installers, recovery, docs, supported platform matrix |
| 1.x | Incremental capabilities | Integrations, provider improvements, cloud sync |

## 16. First implementation sprint

The first sprint should not start with AI prompts or voice features. It should produce a clean and testable foundation.

Recommended tasks:

1. Create repository and solution structure.
2. Pin SDK/runtime and Python versions.
3. Add CI matrix for Windows/Linux/macOS.
4. Add Domain and Application projects.
5. Implement `Task`, `CalendarEvent`, and `Reminder` domain types.
6. Add SQLite migration runner and schema version 1.
7. Implement task/event/reminder repositories and use cases.
8. Add tests for time validation, recurrence placeholder behavior, and restart recovery.
9. Create Avalonia shell and wire one read-only dashboard.
10. Record unresolved decisions as ADRs rather than embedding assumptions.

**Sprint exit condition:** a clean clone builds on the CI matrix and a small automated test suite proves that local task/event/reminder operations work without Python or internet access.

## 17. AI coding-agent execution protocol

For each roadmap issue, the AI developer should:

1. Read the relevant architecture and schema sections.
2. Identify dependencies and exact files to change.
3. Propose a small implementation plan.
4. Implement only the approved scope.
5. Add tests before claiming completion.
6. Run tests and report actual output.
7. Update docs if behavior or contract changed.
8. Report remaining assumptions and platform-specific gaps.

The agent must not silently skip a milestone dependency, invent an external API, claim untested platform support, or make an architectural change without an ADR.
