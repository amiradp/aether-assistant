# Aether

**A local-first desktop assistant for tasks, calendars, and reminders.**

[فارسی](#فارسی) · [Getting started](#getting-started) · [Architecture](#architecture) · [Roadmap](#roadmap) · [Contributing](#contributing)

> **Status: early foundation (`0.1.0-alpha.1`).** This repository contains documentation, empty .NET project scaffolding, a Python package scaffold, and CI configuration. It is not yet a usable desktop application.

## Vision

Aether aims to provide a cross-platform desktop workspace for tasks, calendar events, and reminders, with optional text and voice assistance. The core is designed to work locally without a cloud account or a running AI service. Persian and English, including right-to-left layouts, are initial localization goals.

These are planned capabilities, not completed features. The [implementation roadmap](IMPLEMENTATION_ROADMAP.md) defines their order and acceptance criteria.

## Architecture

- **.NET / C#:** owns application state, business rules, persistence, and scheduling.
- **Avalonia:** planned cross-platform desktop interface; not integrated yet.
- **SQLite:** planned local database, owned exclusively by the C# application.
- **Python:** a separate AI capability process; it cannot access product persistence or commit operations.
- **IPC:** planned versioned local communication through Windows named pipes or Unix domain sockets. The host validates AI proposals.
- **Integrations:** Google Calendar, remote AI providers, and cloud sync are optional future work.

See [architecture](ARCHITECTURE.md), [IPC specification](IPC_SPECIFICATION.md), [database schema](DATABASE_SCHEMA.md), and [architecture decisions](docs/decisions/README.md).

## Repository layout

```text
src/Desktop/        .NET application, domain, infrastructure, and platform scaffolds
src/Integrations/   Optional integration project scaffolds
src/AI/             Isolated Python package scaffold
tests/              Foundation checks
docs/decisions/     Architecture decision records
.github/workflows/  Windows, Linux, and macOS CI configuration
```

## Getting started

### Requirements

- .NET 10 SDK, selected by [global.json](global.json).
- Python 3.12; CI selects Python 3.12.16 on Ubuntu and 3.12.1 on Windows and macOS.
- Git and an internet connection for SDK and dependency installation.

### Build and verify

From the repository root:

If the SDK is installed only in `.tools/dotnet`, use `.\.tools\dotnet\dotnet.exe` instead of `dotnet` in the Windows commands below. `.tools` is ignored by Git and is not part of the repository.

```shell
dotnet restore Assistant.slnx
dotnet build Assistant.slnx --no-restore --configuration Release
dotnet test Assistant.slnx --no-build --configuration Release
python -m unittest discover -s tests -v
python -m compileall -q src/AI/assistant_ai
```

There are currently no .NET test projects; `dotnet test` alone does not demonstrate application behavior. The Python foundation checks validate project boundaries and solution references, not product features.

### Python environment

Create a virtual environment if installing the Python package or adding dependencies:

```shell
python -m venv .venv
```

On Windows use `.venv\Scripts\python`; on Linux or macOS use `.venv/bin/python`. For example, install the package with `.venv\Scripts\python -m pip install -e src/AI` on Windows. Installation may require network access to resolve build dependencies.

There is no runnable UI or AI service yet. CI is configured for three operating systems; support claims require successful runs and later native capability testing.

## Roadmap

1. Complete foundation, SDK validation, and CI.
2. Implement domain models, local persistence, and core operations.
3. Add the desktop shell and durable reminders.
4. Introduce the isolated Python process and validated IPC.
5. Add text AI, then voice and optional integrations.

See [IMPLEMENTATION_ROADMAP.md](IMPLEMENTATION_ROADMAP.md) for milestone gates, testing requirements, and platform limitations.

## Contributing

Read [CONTRIBUTING.md](CONTRIBUTING.md) before making changes. Keep product state in C#, isolate Python from the database, test behavior and failure paths, and document platform limitations. See [SECURITY.md](SECURITY.md) for the current security reporting status.

## Versioning and license

Versions use `MAJOR.MINOR.PATCH` with prerelease identifiers for incomplete milestones. See [CHANGELOG.md](CHANGELOG.md). Aether is distributed under the [MIT License](LICENSE). Third-party models, voices, fonts, and datasets require separate licensing review.

## فارسی

ایتر (Aether) پروژه‌ای در حال آماده‌سازی برای ساخت یک دستیار شخصی دسکتاپ است. هدف آن مدیریت محلی وظایف، تقویم و یادآورها با پشتیبانی اختیاری از هوش مصنوعی و صدا است. پشتیبانی از زبان فارسی و رابط راست‌به‌چپ در برنامه پروژه قرار دارد.

**وضعیت فعلی:** فقط ساختار اولیه، مستندات و تنظیمات ساخته شده‌اند؛ برنامه دسکتاپ و قابلیت‌های کاربردی هنوز آماده استفاده نیستند. برای نصب پیش‌نیازها و اجرای بررسی‌ها بخش [Getting started](#getting-started) را ببینید.
