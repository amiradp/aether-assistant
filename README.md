# Personal Assistant

A planned local-first desktop assistant. The current milestone provides a buildable project skeleton, not a working desktop application.

Read [ARCHITECTURE.md](ARCHITECTURE.md) and [IMPLEMENTATION_ROADMAP.md](IMPLEMENTATION_ROADMAP.md) for the boundaries and delivery plan.

## Development prerequisites

- .NET 10 SDK, selected by `global.json`.
- Python 3.12 (CI uses 3.12.1).
- Git.

```powershell
dotnet restore Assistant.slnx
dotnet build Assistant.slnx --no-restore
python -m venv .venv
.\.venv\Scripts\python -m pip install -e src/AI
```

On Linux or macOS, use `.venv/bin/python` instead. CI also checks that the Python package compiles. The project has no behavior or automated test suite yet; tests are added alongside implemented behavior.

The project license has not yet been selected. No license is granted by this repository until the owner makes that decision. Third-party dependencies and assets must be reviewed before inclusion.
