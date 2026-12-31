# Aether

**A local-first desktop assistant for tasks, calendars, and reminders.**

[فارسی](#فارسی) · [Getting started](#getting-started) · [Architecture](#architecture) · [Roadmap](#roadmap) · [Contributing](#contributing)

> **Status: early development (`0.1.0-alpha.5`).** An experimental local desktop interface supports tasks, events, reminders, in-window reminder notifications, and database backup and recovery. The AI runtime is not implemented.

## Vision

Aether aims to provide a cross-platform desktop workspace for tasks, calendar events, and reminders, with optional text and voice assistance. The core is designed to work locally without a cloud account or a running AI service. Persian and English, including right-to-left layouts, are initial localization goals.

These are planned capabilities, not completed features. The [implementation roadmap](IMPLEMENTATION_ROADMAP.md) defines their order and acceptance criteria.

## Architecture

- **.NET / C#:** owns application state, business rules, persistence, and scheduling.
- **Avalonia:** experimental cross-platform desktop interface for manual testing.
- **SQLite:** local core storage, owned exclusively by the C# application.
- **Python:** a separate AI capability process; it cannot access product persistence or commit operations.
- **IPC:** planned versioned local communication through Windows named pipes or Unix domain sockets. The host validates AI proposals.
- **Integrations:** Google Calendar, remote AI providers, and cloud sync are optional future work.

See [architecture](ARCHITECTURE.md), [IPC specification](IPC_SPECIFICATION.md), [database schema](DATABASE_SCHEMA.md), and [architecture decisions](docs/decisions/README.md).

## Repository layout

```text
src/Desktop/        .NET application, domain, infrastructure, and platform scaffolds
src/Integrations/   Optional integration project scaffolds
src/AI/             Isolated Python package scaffold
tests/              .NET core tests and Python foundation checks
docs/decisions/     Architecture decision records
.github/workflows/  Windows, Linux, and macOS CI configuration
```

## Getting started

### Requirements

- .NET 10 SDK, selected by [global.json](global.json).
- Python 3.12; CI selects Python 3.12.16 on Ubuntu and 3.12.1 on Windows and macOS.
- Git and an internet connection for SDK and dependency installation.

### Run the experimental desktop app

On Windows, double-click `run-aether.cmd` in the repository root. It uses the local `.tools/dotnet` SDK if present, otherwise the `dotnet` on your PATH, and builds the app when needed. The first run may require an internet connection to restore packages. For other platforms, run `dotnet run --project src/Desktop/Assistant.App --configuration Release` in a graphical desktop session.

The Windows launcher stores data in `.tools\Aether-data\aether.db` in the project. Set `AETHER_DATA_DIR` before launching to use a different directory. When starting the app directly without that variable, its data is stored in the user's local application data directory. When upgrading an existing schema 1 database, Aether creates a verified `.pre-v2-*.backup` alongside it before migrating. The backup and restore controls create a backup in the data directory and restore to a separate file; restoring does not switch the active database.

Enter dates as `yyyy-MM-dd` for all-day events and `yyyy-MM-dd HH:mm` for timed events and reminders. The all-day end date is exclusive: use the next day for a one-day event. Use an IANA time zone such as `Asia/Tehran`. While the app is open, due reminders appear inside its window; checks run every five seconds and process one reminder at a time. One-time reminders remain in the list until completed or cancelled. Daily and weekly reminders advance automatically after notification; when several occurrences were missed, one notice is shown and the next future occurrence is scheduled. Overdue reminders are checked on startup. See [time-zone and recurrence rules](docs/decisions/0003-all-day-and-recurrence.md).

### Build and verify

From the repository root:

If the SDK is installed only in `.tools/dotnet`, use `.\.tools\dotnet\dotnet.exe` instead of `dotnet` in the Windows commands below. `.tools` is ignored by Git and is not part of the repository.

```shell
dotnet restore Assistant.slnx --locked-mode
dotnet build Assistant.slnx --no-restore --configuration Release
dotnet test Assistant.slnx --no-build --configuration Release
python -m unittest discover -s tests -v
python -m compileall -q src/AI/assistant_ai
```

The .NET tests exercise domain rules, SQLite migration and recovery, persistence, and concurrency. The Python foundation checks validate project boundaries and solution references.

### Python environment

Create a virtual environment if installing the Python package or adding dependencies:

```shell
python -m venv .venv
```

On Windows use `.venv\Scripts\python`; on Linux or macOS use `.venv/bin/python`. For example, install the package with `.venv\Scripts\python -m pip install -e src/AI` on Windows. Installation may require network access to resolve build dependencies.

The interface is an early manual-testing preview: notifications appear only inside the running application's window, not as operating-system notifications, and are not delivered while it is closed. A notification may repeat if the app exits after showing it but before recording delivery; multiple app instances are not coordinated. There is no AI service or integration yet. Backups are unencrypted. See [backup and recovery](docs/database/backup-and-recovery.md). CI is configured for three operating systems; GUI and native capability support require separate platform testing.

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

ایتر (Aether) یک دستیار شخصی دسکتاپ در مراحل اولیه توسعه است. نسخه آزمایشی آن مدیریت محلی وظایف، رویدادها و یادآورها را با رابط فارسی فراهم می‌کند.

**اجرای ویندوز:** روی `run-aether.cmd` دوبار کلیک کنید؛ داده‌ها به‌صورت پیش‌فرض در `.tools\Aether-data` داخل پروژه ذخیره می‌شوند. برای رویداد تمام‌روز تاریخ شروع و پایان را با قالب `yyyy-MM-dd` وارد کنید؛ تاریخ پایان روز بعد از آخرین روز رویداد است. برای یادآور روزانه یا هفتگی زمان محلی را با قالب `yyyy-MM-dd HH:mm` وارد کنید. هنگام باز بودن برنامه، اعلان در پنجره آن نمایش داده می‌شود و یادآور تکرارشونده به نوبت بعدی می‌رود. اعلان سیستم‌عامل، اجرای پس‌زمینه و هوش مصنوعی هنوز پیاده‌سازی نشده‌اند. فایل‌های پشتیبان رمزگذاری نشده‌اند و بازیابی در فایل جداگانه انجام می‌شود.
