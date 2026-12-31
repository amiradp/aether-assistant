# Personal Assistant — IPC Specification

> Status: Initial normative contract  
> Protocol: `assistant.ipc`  
> Encoding: UTF-8 JSON  
> Transport: Named Pipes (Windows), Unix Domain Sockets (Linux/macOS)  
> Owner: C# host; Python sidecar implements the peer endpoint.

## 1. Purpose

This document defines the local inter-process communication contract between the .NET desktop application and the Python AI sidecar. It is intended to be implementable independently by both runtimes and testable through shared fixtures.

IPC is a capability boundary, not merely a serialization detail. Python returns suggestions and inference results. C# validates and executes product operations.

## 2. Normative rules

- Every message MUST be a JSON object encoded as UTF-8.
- The initial transport framing is newline-delimited JSON (NDJSON): one complete JSON object per line.
- Newlines inside JSON strings MUST be escaped by the JSON serializer.
- Maximum inbound frame size: 1 MiB by default; configurable only through a reviewed setting.
- Each request MUST have a unique `request_id` (UUID string).
- Each response MUST echo the corresponding `request_id`.
- Unknown required protocol versions MUST fail the handshake.
- Unknown message types MUST return a structured `unsupported_message` error.
- Messages MUST NOT contain secrets unless a future reviewed contract explicitly requires them.
- Both sides MUST validate message shape, field lengths, enums, and payload size.
- No message is allowed to contain arbitrary executable code or shell commands.

## 3. Connection and endpoint

### 3.1 Transport abstraction

C# exposes an application-facing interface similar to:

```csharp
public interface IAITransport : IAsyncDisposable
{
    Task ConnectAsync(CancellationToken cancellationToken);
    Task<AIResponseEnvelope> SendAsync(
        AIRequestEnvelope request,
        CancellationToken cancellationToken);
    IAsyncEnumerable<AIEventEnvelope> ReadEventsAsync(
        CancellationToken cancellationToken);
}
```

This is illustrative. Exact namespaces and implementation details are decided in code, but the semantic contract MUST remain.

### 3.2 Endpoint security

- Windows: use a uniquely named Named Pipe with an ACL restricting access to the current user.
- Linux/macOS: create a Unix socket in a user-private runtime directory with restrictive permissions (normally `0700` directory and `0600` socket).
- Reject remote TCP listeners in production.
- Do not derive endpoint names from untrusted user input.
- Remove stale socket files safely only after verifying ownership and expected location.
- The host MUST authenticate the peer by local OS access control and handshake. A random per-launch session nonce SHOULD be used to bind the session.
- Never expose the IPC endpoint through port forwarding or network interfaces.

## 4. Handshake

The host initiates the handshake after starting or connecting to the sidecar.

### 4.1 Hello request

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "hello",
  "request_id": "8a7f5c3d-1d4c-4f5e-9c1d-8a3a9a9b1c11",
  "session_nonce": "base64-encoded-random-value",
  "host": {
    "app_version": "0.1.0",
    "platform": "windows",
    "architecture": "x64",
    "supported_capabilities": ["nlu", "stt", "tts"]
  }
}
```

### 4.2 Hello response

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "hello_ack",
  "request_id": "8a7f5c3d-1d4c-4f5e-9c1d-8a3a9a9b1c11",
  "session_nonce": "base64-encoded-random-value",
  "sidecar": {
    "version": "0.1.0",
    "python_version": "3.x",
    "ready": true,
    "capabilities": ["nlu", "stt"],
    "providers": [
      {
        "provider_id": "local-default",
        "mode": "local",
        "capabilities": ["nlu"],
        "status": "ready"
      }
    ]
  }
}
```

The nonce MUST match. A mismatch terminates the connection. Capability lists are descriptive; the host still validates every requested operation.

### 4.3 Version compatibility

- `protocol_version` uses `MAJOR.MINOR`.
- A major mismatch is incompatible.
- A minor version may add optional fields or message types only when older peers can safely ignore them.
- Required behavior changes require a major version increment.
- The host MUST refuse an incompatible sidecar and show a useful diagnostic.
- App and sidecar release versions may differ; protocol compatibility is authoritative.

## 5. Envelope formats

### 5.1 Request envelope

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "request",
  "request_id": "uuid",
  "session_id": "uuid",
  "created_at_utc": "2026-12-31T12:00:00Z",
  "deadline_ms": 30000,
  "operation": "nlu.interpret",
  "payload": {}
}
```

### 5.2 Response envelope

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "response",
  "request_id": "uuid",
  "session_id": "uuid",
  "created_at_utc": "2026-12-31T12:00:01Z",
  "status": "ok",
  "payload": {}
}
```

### 5.3 Error response

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "response",
  "request_id": "uuid",
  "session_id": "uuid",
  "created_at_utc": "2026-12-31T12:00:01Z",
  "status": "error",
  "error": {
    "code": "provider_unavailable",
    "message": "No configured provider can handle this request.",
    "retryable": true,
    "details": {}
  }
}
```

Error `message` is safe for diagnostics and MUST NOT contain secrets or raw provider credentials. `details` is optional, bounded, and must not include personal content by default.

## 6. Message types

| Message type | Direction | Purpose |
|---|---|---|
| `hello` / `hello_ack` | Host → sidecar / sidecar → host | Negotiate protocol and capabilities |
| `request` / `response` | Bidirectional request-response | Execute a declared inference capability |
| `event` | Sidecar → host | Progress, provider state, audio state |
| `cancel` | Host → sidecar | Cancel an in-flight request |
| `shutdown` / `shutdown_ack` | Host → sidecar / sidecar → host | Graceful shutdown |
| `ping` / `pong` | Both | Liveness check |

## 7. Initial operations

Only the following operations are in the initial contract. New operations require schema and security review.

### 7.1 `nlu.interpret`

Request:

```json
{
  "input": {
    "text": "فردا ساعت ۹ جلسه با سارا دارم، یادآوری کن.",
    "language": "fa",
    "source": "text"
  },
  "context": {
    "current_time_utc": "2026-12-31T12:00:00Z",
    "time_zone": "Asia/Tehran",
    "locale": "fa-IR",
    "calendar_context": [],
    "conversation_summary": null
  },
  "allowed_tools": [
    "calendar.create_event",
    "reminder.create"
  ]
}
```

Response payload example:

```json
{
  "result_type": "tool_proposal",
  "confidence": 0.91,
  "clarification": null,
  "proposals": [
    {
      "tool": "calendar.create_event",
      "arguments": {
        "title": "جلسه با سارا",
        "start_local": "2027-01-01T09:00:00",
        "time_zone": "Asia/Tehran",
        "duration_minutes": null
      },
      "requires_confirmation": true,
      "reason": "The user asked to create a calendar event."
    },
    {
      "tool": "reminder.create",
      "arguments": {
        "title": "جلسه با سارا",
        "due_local": "2027-01-01T09:00:00",
        "time_zone": "Asia/Tehran"
      },
      "requires_confirmation": true,
      "reason": "The user explicitly requested a reminder."
    }
  ],
  "assistant_message": "برای فردا ساعت ۹، جلسه و یادآوری را ثبت کنم؟"
}
```

The sample is illustrative, not a guarantee that the proposal is correct. C# MUST validate all dates, time zones, permissions, and required fields. If the date is ambiguous or the model cannot reliably resolve it, return `clarification` instead of inventing a value.

Allowed `result_type` values:

- `answer`
- `tool_proposal`
- `clarification`
- `no_match`

### 7.2 `stt.transcribe`

Request payload:

```json
{
  "audio": {
    "encoding": "pcm_s16le",
    "sample_rate_hz": 16000,
    "channels": 1,
    "data_base64": "..."
  },
  "language_hint": "fa-IR"
}
```

Response payload:

```json
{
  "text": "فردا ساعت نه جلسه دارم",
  "language": "fa",
  "confidence": 0.88,
  "segments": []
}
```

Audio payloads are bounded and MUST NOT be logged. Streaming audio is out of scope for protocol 1.0; it may be added in a future version with explicit backpressure and cancellation semantics.

### 7.3 `tts.synthesize`

Request payload:

```json
{
  "text": "یادآوری شما ثبت شد.",
  "language": "fa-IR",
  "voice_id": null,
  "output_format": "wav"
}
```

Response payload:

```json
{
  "audio": {
    "encoding": "wav",
    "sample_rate_hz": 24000,
    "data_base64": "..."
  },
  "provider_id": "local-default"
}
```

### 7.4 `provider.list`

Returns provider IDs, mode, capabilities, readiness, and non-sensitive configuration status. It MUST NOT return API keys, tokens, or secret values.

### 7.5 `health.get`

Returns sidecar health, uptime, active provider, and capability status. It MUST NOT include conversation content.

## 8. Tool proposal contract

A tool proposal is data, not an invocation.

```json
{
  "tool": "task.create",
  "arguments": {
    "title": "ارسال گزارش",
    "description": null,
    "due_at_utc": "2027-01-02T10:00:00Z",
    "time_zone": "Asia/Tehran"
  },
  "requires_confirmation": true,
  "reason": "The user asked to create a task."
}
```

Rules:

- `tool` MUST match a host-side allowlist.
- Arguments MUST validate against the host-side schema, not only the Python schema.
- The host MUST derive the effective permission and confirmation requirement.
- Model-provided `requires_confirmation: false` cannot override host policy.
- No tool may accept arbitrary code, arbitrary paths, or shell command strings.
- Unknown tools are rejected.
- The host assigns an idempotency key before committing a mutation.
- The host records the outcome and returns a safe result to the UI.

Initial host-side tool identifiers:

- `task.create`
- `task.update`
- `task.complete`
- `calendar.create_event`
- `calendar.update_event`
- `calendar.cancel_event`
- `reminder.create`
- `reminder.snooze`
- `reminder.dismiss`
- `memory.search` (read-only and bounded; later phase)

## 9. Events

Event envelope:

```json
{
  "protocol": "assistant.ipc",
  "protocol_version": "1.0",
  "message_type": "event",
  "event_id": "uuid",
  "session_id": "uuid",
  "created_at_utc": "2026-12-31T12:00:00Z",
  "event_type": "provider.status_changed",
  "payload": {
    "provider_id": "local-default",
    "status": "degraded"
  }
}
```

Initial event types:

- `sidecar.ready`
- `sidecar.degraded`
- `provider.status_changed`
- `audio.capture_started`
- `audio.capture_stopped`
- `wakeword.detected`
- `request.progress`

Events are informational. A product mutation MUST NOT be represented solely as an event from Python.

## 10. Cancellation, timeout, and concurrency

- Host request timeout defaults to 30 seconds for NLU and is operation-specific for audio.
- Host sends `cancel` with the original `request_id`.
- Python should cancel cooperatively and return a cancelled response when possible.
- Host treats a disconnected or timed-out request as indeterminate if the sidecar may have completed work; because Python cannot commit product mutations, retrying inference is safe, but host-side commits still use idempotency.
- Multiple requests may be in flight. Responses are correlated by `request_id`.
- Sidecar MUST enforce a configurable concurrency limit and queue bound.
- Audio capture SHOULD be exclusive unless the selected audio backend supports safe multiplexing.

## 11. Error codes

| Code | Meaning | Retryable |
|---|---|---|
| `invalid_envelope` | Invalid JSON or envelope | No |
| `unsupported_protocol` | Incompatible protocol version | No |
| `unsupported_message` | Unknown message type | No |
| `unsupported_operation` | Operation not implemented | No |
| `invalid_payload` | Payload validation failed | No |
| `provider_unavailable` | No provider available | Yes |
| `provider_timeout` | Provider timed out | Yes |
| `provider_rate_limited` | Provider rate limit | Yes, after delay |
| `request_cancelled` | Request cancelled | No |
| `request_expired` | Deadline exceeded | Usually |
| `resource_exhausted` | Queue/memory/concurrency limit | Yes |
| `internal_error` | Unexpected sidecar error | Maybe |

## 12. Privacy and data minimization

- Send only context required for the specific operation.
- Do not send the full database or full conversation history by default.
- Use bounded summaries and selected calendar context.
- Remote-provider requests must be subject to user settings and provider disclosure.
- Raw audio and transcript retention are configurable and default to no persistent retention unless the user explicitly enables history.
- Diagnostics must redact tokens and personal content.

## 13. Shared schemas and contract tests

Store JSON Schema files under `src/Contracts/schemas/` and examples under `tests/Contract/fixtures/`.

Both C# and Python MUST test against the same fixtures:

- valid hello and hello_ack;
- valid request and response;
- malformed envelope;
- unsupported protocol version;
- oversized payload;
- unknown operation;
- invalid tool proposal;
- cancellation;
- provider failure.

Any contract change requires updating schema, examples, C# validation, Python serialization, and compatibility tests in the same pull request.

## 14. Shutdown

1. Host sends `shutdown`.
2. Sidecar stops accepting new requests.
3. Sidecar cancels or drains in-flight work within a bounded grace period.
4. Sidecar responds `shutdown_ack`.
5. Host closes transport and terminates the process if it remains alive beyond the grace period.

The host MUST still enforce process termination after timeout. Shutdown MUST NOT modify product data.

## 15. Open items for future protocol versions

- Streaming audio frames and backpressure.
- Structured incremental NLU output.
- Sidecar-initiated provider installation/update.
- Explicit model download progress.
- Signed sidecar manifest and stronger peer attestation.
- Binary framing for large audio payloads if NDJSON/base64 proves inefficient.

These are not part of protocol 1.0 and MUST NOT be implemented as undocumented extensions.
