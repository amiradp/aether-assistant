# Personal Assistant — Architecture

> Status: Architecture baseline  
> Scope: Cross-platform desktop personal assistant  
> Target platforms: Windows, Linux, macOS  
> Primary stack: C# / .NET, Avalonia UI, Python AI sidecar  
> Normative language: **MUST**, **SHOULD**, and **MAY** are used as requirement terms.

## 1. Purpose

This document defines the system architecture and module boundaries for Personal Assistant. It is the primary technical reference for contributors and AI coding agents. Implementations MUST preserve the boundaries and invariants described here. A change that violates an invariant requires an explicit architecture decision record (ADR).

The product is a local-first desktop assistant that accepts text and voice input, interprets natural-language requests, manages tasks and calendar events, and delivers reminders. It can optionally connect to online AI providers, Google Calendar, and a cloud synchronization service.

## 2. Product and architectural goals

### 2.1 Goals

- Run on Windows, Linux, and macOS from a shared codebase.
- Keep core scheduling, calendar, reminder, settings, and local memory features usable without network access.
- Support both local and remote AI providers through replaceable adapters.
- Support keyboard/manual activation and wake-word activation.
- Keep the AI runtime isolated from the product core.
- Survive AI process crashes and recover without losing scheduled reminders.
- Make data ownership, permissions, and side effects explicit.
- Provide automated tests and reproducible builds for all target desktop platforms.

### 2.2 Non-goals for the initial release

- A distributed multi-user collaboration platform.
- A mandatory hosted account or subscription.
- An AI model trained specifically for this product.
- A guarantee that every optional audio or OS integration behaves identically on every distribution/version.
- A full autonomous agent allowed to execute arbitrary shell commands or unrestricted computer actions.

## 3. Architectural principles and invariants

1. **C# owns product state.** Persistent product data and business rules live in the .NET application.
2. **Python is an isolated capability provider.** Python may interpret input and return structured proposals; it MUST NOT access the product database or independently commit business operations.
3. **Contracts before implementation.** Cross-process messages are versioned and validated.
4. **Local-first.** Core features do not depend on cloud availability.
5. **Least privilege.** The AI process receives only the context needed for a request and cannot invoke arbitrary system operations.
6. **Explicit side effects.** Mutations pass through application use cases and policy/confirmation checks.
7. **Failure isolation.** Failure of AI, Google Calendar, or cloud sync MUST NOT stop the local scheduler.
8. **Platform-specific code stays behind interfaces.** OS-specific APIs are implemented in platform projects, not in Domain or Application.
9. **Time is unambiguous.** Persist instants in UTC and retain the relevant time-zone identifier for calendar semantics and recurrence.
10. **No silent destructive migration.** Schema migrations are versioned, tested, and recoverable according to the release policy.

## 4. High-level system

```mermaid
flowchart TB
    User[User: voice / keyboard / UI]
    UI[Avalonia Desktop UI]
    App[Application Layer / Use Cases]
    Domain[Domain Model]
    DB[(SQLite)]
    Scheduler[Reminder Scheduler]
    Platform[Platform Adapters]
    IPC[AI IPC Host / Client]
    AI[Python AI Sidecar]
    Local[Local AI Providers]
    Remote[Remote AI Providers]
    Google[Google Calendar Adapter]
    Cloud[Optional Cloud Sync]

    User --> UI
    UI --> App
    App --> Domain
    App --> DB
    App --> Scheduler
    Scheduler --> DB
    Scheduler --> Platform
    App <--> IPC
    IPC <--> AI
    AI --> Local
    AI --> Remote
    App <--> Google
    App <--> Cloud
```

The diagram is logical, not a process topology requirement. The desktop application and Python AI runtime are separate processes. The database is owned by the desktop application. Platform integrations are loaded through abstractions and OS-specific implementations.

## 5. Technology baseline

| Concern | Baseline | Notes |
|---|---|---|
| Core language | C# | Product state and business logic |
| Runtime | .NET 10 LTS baseline | Re-evaluate target framework before each major release |
| Desktop UI | Avalonia UI 12.x | MVVM; verify package compatibility during implementation |
| AI runtime | Python 3.x | Exact supported minor version pinned by repository tooling |
| Local database | SQLite | Single-writer application ownership |
| C# tests | xUnit | Unit and integration tests |
| Python tests | pytest | AI component and contract tests |
| CI | GitHub Actions | Windows, Linux, macOS runners |
| IPC | Local authenticated transport | Named Pipes / Unix Domain Sockets behind an abstraction |

Versions MUST be pinned in repository configuration and updated deliberately. A package upgrade MUST run the complete CI matrix.

## 6. Repository and solution structure

```text
personal-assistant/
├── src/
│   ├── Desktop/
│   │   ├── Assistant.App/                    # Avalonia composition root and UI
│   │   ├── Assistant.Application/             # Use cases, ports, orchestration
│   │   ├── Assistant.Domain/                  # Entities, value objects, invariants
│   │   ├── Assistant.Infrastructure/          # SQLite, repositories, system services
│   │   ├── Assistant.Platform.Abstractions/   # OS capability interfaces
│   │   ├── Assistant.Platform.Windows/
│   │   ├── Assistant.Platform.Linux/
│   │   └── Assistant.Platform.MacOS/
│   ├── AI/
│   │   └── assistant_ai/
│   │       ├── app/
│   │       ├── audio/
│   │       ├── wakeword/
│   │       ├── stt/
│   │       ├── tts/
│   │       ├── nlu/
│   │       ├── providers/
│   │       ├── routing/
│   │       ├── tools/
│   │       ├── conversation/
│   │       └── tests/
│   ├── Integrations/
│   │   ├── Assistant.Integrations.GoogleCalendar/
│   │   └── Assistant.Integrations.CloudSync/
│   └── Contracts/
│       ├── ipc/
│       └── schemas/
├── tests/
│   ├── Unit/
│   ├── Integration/
│   ├── Contract/
│   └── E2E/
├── docs/
│   ├── architecture/
│   ├── decisions/
│   ├── database/
│   ├── ipc/
│   └── development/
├── scripts/
├── deployment/
├── .github/
│   └── workflows/
├── ARCHITECTURE.md
├── IPC_SPECIFICATION.md
├── DATABASE_SCHEMA.md
├── CONTRIBUTING.md
├── IMPLEMENTATION_ROADMAP.md
├── README.md
├── LICENSE
├── SECURITY.md
└── CHANGELOG.md
```

Projects MUST reference dependencies inward. `Domain` MUST NOT depend on `Infrastructure`, Avalonia, Python, or platform-specific assemblies. `Application` may depend on `Domain` and define interfaces (ports). `Infrastructure` implements those ports. `App` composes concrete implementations at startup.

## 7. C# application layers

### 7.1 Assistant.Domain

Contains pure business concepts and invariants:

- Task, CalendarEvent, Reminder, ConversationSummary, UserPreference (where appropriate).
- Identifiers and value objects such as `UtcInstant`, `TimeZoneId`, `RecurrenceRule`, `LocalDate`, and `Duration`.
- Domain validation and state transitions.

It MUST NOT contain UI view models, SQL, HTTP clients, process management, or provider SDKs.

### 7.2 Assistant.Application

Contains use cases and orchestration:

- Create/update/complete task.
- Create/update/cancel calendar event.
- Schedule, reschedule, dismiss, and snooze reminder.
- Interpret user request by calling the AI port and validating the returned proposal.
- Manage AI runtime lifecycle through an abstraction.
- Coordinate Google Calendar and cloud sync through integration ports.
- Enforce confirmation requirements and idempotency.

Application services MUST be testable without launching Avalonia or Python.

### 7.3 Assistant.Infrastructure

Implements persistence and non-OS infrastructure:

- SQLite connection and migration management.
- Repository implementations.
- Transaction boundaries.
- Outbox and sync persistence.
- Logging and diagnostics.
- Secure settings integration through platform credential-store abstractions.

Repositories MUST not leak SQL-specific types into Domain or Application.

### 7.4 Assistant.App

Composition root and presentation layer:

- Avalonia views and view models.
- Dependency injection configuration.
- Startup/shutdown orchestration.
- User-facing error and permission flows.
- UI navigation and accessibility.

Views MUST remain thin. Business decisions belong in Application use cases.

## 8. Python AI sidecar

Python runs as a separate process, supervised by the C# host.

### 8.1 Responsibilities

- Audio capture processing when implemented in Python.
- Wake-word detection when the selected implementation supports the target platform.
- Speech-to-text and text-to-speech adapters.
- Language detection and Persian-capable NLU.
- Conversation context assembly from explicitly supplied, minimized context.
- Provider routing (local or remote).
- Tool proposal generation using declared schemas.
- AI-provider health and capability reporting.

### 8.2 Prohibited responsibilities

The Python sidecar MUST NOT:

- Open or modify the SQLite database.
- Directly create or update tasks, events, reminders, or settings.
- Execute arbitrary shell commands.
- Access arbitrary files unless a separately approved capability explicitly permits it.
- Store provider secrets in source files or ordinary configuration.
- Treat model output as trusted instructions.
- Decide whether user confirmation or authorization can be bypassed.

### 8.3 Suggested internal Python packages

| Package | Responsibility |
|---|---|
| `audio` | Device selection, audio stream abstraction, preprocessing |
| `wakeword` | Wake-word engine adapters and detection events |
| `stt` | Speech-to-text provider adapters |
| `tts` | Text-to-speech provider adapters |
| `nlu` | Intent/entity extraction and structured proposal generation |
| `providers` | Local and remote model clients |
| `routing` | Provider selection, fallback, capability routing |
| `tools` | Tool schema registry and proposal serialization only |
| `conversation` | Session context and bounded conversation state |
| `app` | Process entry point, IPC server, lifecycle and health |

Each provider MUST implement a common interface and declare its capabilities, configuration requirements, and data handling characteristics.

## 9. AI request and action flow

1. User speaks, types, or submits a request.
2. UI sends the request to an Application use case.
3. Application creates a request ID and sends a minimal context package to the AI sidecar.
4. AI returns a typed result: answer, clarification request, or tool proposal.
5. Application validates schema, identity, permissions, date/time, and business constraints.
6. If the operation is low-risk and explicitly allowed by policy, Application may commit it; otherwise it asks the user for confirmation.
7. Application writes changes in a database transaction.
8. Scheduler and UI are notified through application events.
9. External integrations are queued through an outbox; they do not block the local commit.

A model response is never an executable command. It is untrusted data.

## 10. Process lifecycle and resilience

C# owns the Python process lifecycle.

- Start the sidecar on demand or during application startup according to settings.
- Perform a protocol-version handshake before accepting requests.
- Apply startup and request timeouts.
- Detect process exit and mark AI capability unavailable without disabling core features.
- Restart with bounded exponential backoff and a retry ceiling.
- Prevent restart loops and expose actionable diagnostics.
- Cancel in-flight requests on shutdown.
- Keep reminder scheduling independent of sidecar availability.

A sidecar restart MUST NOT create duplicate product operations. Request IDs and idempotency keys are required.

## 11. IPC and transport boundary

Application code depends on `IAITransport`, not directly on Named Pipes or Unix sockets.

- Windows: Named Pipes.
- Linux/macOS: Unix Domain Sockets.
- Messages: UTF-8 JSON envelopes, newline-delimited unless a future framed protocol is approved.
- The transport MUST be local-only, access-controlled, and bound to the current user/session.
- Every connection performs a handshake and validates protocol compatibility.
- See `IPC_SPECIFICATION.md` for the normative contract.

Transport selection and socket path/pipe name generation belong in platform infrastructure.

## 12. Platform adapters

Define interfaces in `Assistant.Platform.Abstractions`, with implementations in the OS-specific projects.

Initial capability interfaces:

- `INotificationService`
- `ISystemTrayService`
- `IStartupRegistrationService`
- `IBackgroundExecutionService`
- `IAudioInputService`
- `IAudioOutputService`
- `IWakeWordHost`
- `ISecretStore`
- `ILocalIpcEndpoint`

An interface MUST describe observable capability and failure states, not expose a specific OS API. Unsupported capabilities return an explicit `NotSupported` result rather than silently doing nothing.

Important: Avalonia provides the cross-platform UI layer; it does not guarantee identical native notification, tray, startup, background execution, or audio behavior. These require per-platform implementation and testing.

## 13. Scheduler and reminders

The scheduler is a C# application service backed by SQLite.

- Persist reminders before reporting successful scheduling.
- On startup, load pending reminders and reconcile overdue items.
- Use a monotonic timer for in-process waiting, but persist UTC due instants for recovery.
- Define recurring reminders using local calendar semantics plus a time-zone identifier.
- Handle daylight-saving gaps and overlaps explicitly.
- Use idempotent delivery keys to avoid duplicate notifications.
- Snooze creates or updates a durable schedule according to a documented rule.
- OS background execution is a platform capability; a system tray process alone does not guarantee reminders after full application termination.

If the application is fully terminated, reminder delivery is only guaranteed when the platform adapter has registered a supported OS-level background mechanism. The product MUST clearly communicate platform limitations.

## 14. Calendar and external integrations

### 14.1 Internal calendar

The internal calendar is the canonical local calendar. It works offline and is independent of Google services.

### 14.2 Google Calendar

Google Calendar is an adapter, not a dependency of the Domain. Use OAuth authorization through the supported platform flow and store refresh credentials in the OS credential store.

Use an outbox for outbound changes and a sync cursor/token for inbound changes. Conflicts must be surfaced or resolved by a documented policy; do not silently overwrite local edits.

### 14.3 Cloud sync

Cloud sync is optional and separately deployable. The local database remains usable when the service is unavailable. Sync payloads should be minimized and encrypted in transit; end-to-end encryption is a future design decision requiring key recovery and multi-device semantics.

## 15. Security and privacy

- Never commit API keys, OAuth tokens, signing keys, or personal data.
- Use OS credential stores for secrets.
- Minimize context sent to remote AI providers and disclose provider/data behavior in settings.
- Do not log raw audio, full prompts, access tokens, or sensitive event details by default.
- Validate every IPC message and model-generated proposal.
- Apply request size limits, timeouts, and rate limits.
- Keep the Python sidecar under the same user identity and least-privilege process permissions.
- Treat imported calendar descriptions and model responses as untrusted content.
- Provide a clear way to disable remote AI and cloud integrations.
- Publish a vulnerability reporting process in `SECURITY.md`.

## 16. Observability

Use structured logs with correlation IDs. Recommended fields:

- timestamp (UTC), severity, component, operation, correlation ID, duration, result code.
- Avoid personal content in logs.
- Provide a diagnostics export with redaction.
- Health states should distinguish `Starting`, `Ready`, `Degraded`, `Unavailable`, and `Stopping`.

## 17. Testing strategy

- Domain: pure unit tests.
- Application: use-case tests with fake ports.
- Infrastructure: SQLite integration tests using temporary databases.
- IPC: schema, compatibility, malformed input, timeout, and disconnect tests.
- Python: unit tests for NLU, provider routing, audio adapters, and serialization.
- Contract: shared golden JSON fixtures consumed by C# and Python tests.
- E2E: core user flows on Windows, Linux, and macOS.
- Platform: capability tests and documented manual verification where CI cannot exercise native behavior.

## 18. Build and packaging

Build each platform on its native GitHub Actions runner. Python packaging tools such as PyInstaller are not cross-compilers; build and test the executable on the target OS. Package the C# app and Python sidecar together with a versioned manifest.

Release artifacts MUST include platform, architecture, version, commit, and checksums. Signing and notarization requirements are platform-specific and should be added before public stable releases.

## 19. Architecture decision records

Create an ADR for decisions that affect:

- framework/runtime versions;
- IPC framing or transport;
- persistence or migration strategy;
- AI provider routing;
- secret storage;
- background reminder delivery;
- cloud sync conflict resolution;
- encryption/key management;
- packaging and auto-update.

Each ADR includes context, options, decision, consequences, and status.

## 20. Definition of architecture compliance

A change is compliant when:

- Domain/Application remain independent of UI, OS APIs, and provider SDKs.
- Python cannot mutate product persistence directly.
- all side effects pass through validated Application use cases;
- local core functionality works with network disabled;
- AI/integration failure does not disable reminders;
- IPC schemas and database migrations are versioned and tested;
- platform-specific behavior is behind adapters;
- tests cover changed contracts and failure paths.
