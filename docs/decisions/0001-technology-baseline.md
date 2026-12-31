# ADR 0001: Technology baseline

- Status: Accepted baseline
- Date: 2026-12-31

## Context

The supplied architecture targets a cross-platform, local-first desktop application.

## Options

Use the documented C#/.NET, Avalonia, and Python stack or select a different stack.

## Decision

Follow the supplied baseline: .NET 10, Avalonia for the future desktop UI, and Python 3.12 for the isolated AI process. The UI and AI runtime are placeholders at this milestone. Pin actual dependencies when introduced.

## Consequences

Development and CI require the selected SDK and Python. Native capabilities require platform-specific validation.
