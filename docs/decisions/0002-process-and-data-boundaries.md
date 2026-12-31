# ADR 0002: Process and local data boundaries

- Status: Accepted baseline
- Date: 2026-12-31

## Context

Core scheduling must remain available when AI providers or networks fail.

## Options

Share product persistence with the AI runtime or isolate it behind a versioned contract.

## Decision

C# owns product state and business rules. Python runs as a separate capability provider and never accesses the product database. The local core is independent of optional integrations.

## Consequences

IPC, validation, supervision, and integration failure handling must be implemented and tested in later milestones.
