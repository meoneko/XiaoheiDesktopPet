---
status: accepted
---

# Long-lived Roslyn C# Script Host over Shared Studio Core

To let an AI agent iterate on animation quality without paying cold-compile costs or burning dozens of LLM turns on fine-grained tool calls, we extract headless processing into `XiaoheiPetStudio.Core` (`net8.0`) and expose a long-lived `Studio Host` powered by Roslyn `CSharpScript` alongside built-in commands over both CLI and thin MCP stdio interfaces. Keeping decoded bitmaps and workspaces warm in RAM allows sub-second optimization and preview loops while preserving full C# expressiveness when custom logic is needed.

## Considered Options

- **.NET 10 file-based C# scripts (`dotnet run tune.cs`)**: Rejected as the primary loop because each run pays cold-compile latency, reloads bitmaps from disk, and splits the solution across `net8.0` and `net10.0`.
- **Fixed fine-grained MCP/CLI tools only**: Rejected because multi-step experimentation and custom scoring loops would require excessive LLM round-trips or push complex logic into shell scripts.
- **Live IPC into the WPF Studio window**: Rejected because requiring an open WPF UI thread blocks fast, deterministic headless agent loops.

## Consequences

- Scripts run in-process with the host; local-trust guardrails (execution timeout, cancellation, restricted assembly references) are required rather than an OS-level sandbox.
- Both `XiaoheiPetStudio` (WPF GUI) and the AI connector share `XiaoheiPetStudio.Core` so GUI previews and headless renders cannot drift.
