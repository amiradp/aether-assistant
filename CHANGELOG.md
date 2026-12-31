# Changelog

## Unreleased

- No changes yet.

## 0.1.0-alpha.5

- Display automatic in-window notifications while Aether is running.
- Persist one-time delivery state and advance recurring reminders after notification, including missed occurrences.
- Test notification retries, restart recovery, cancellation, and recurring schedules.

## 0.1.0-alpha.4

- Add local all-day events and daily or weekly recurring reminders with explicit time-zone rules.
- Migrate existing databases to schema 2 after creating a verified recovery backup.
- Add an experimental desktop interface for local manual testing and backup/restore.

## 0.1.0-alpha.3

- Add validated SQLite online backup and recovery to a new database.
- Test live snapshots, restoration, invalid backups, schema compatibility, and overwrite protection.

## 0.1.0-alpha.2

- Add validated task, calendar event, and reminder domain models and application services.
- Add transactional SQLite core migration, persistence, and optimistic concurrency.
- Add domain and SQLite integration tests, including reminder recovery and migration rollback.

## 0.1.0-alpha.1 (continued)

- Name the project Aether.
- Enable and document GitHub private vulnerability reporting.
- Adopt the MIT license.
- Fix Python setup on the Ubuntu CI runner.

## 0.1.0-alpha.1

- Establish the initial solution, Python package, documentation, and CI skeleton.
- Add foundation checks, development instructions, and prerelease versioning.
