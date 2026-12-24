---
status: accepted
---

# Dual-Mode Studio Host with Named Pipe Daemon and Stateless Per-Call Script Scope

`XiaoheiPetStudio.Host` is packaged as a single executable supporting both an MCP stdio server and CLI commands backed by an auto-started background Named Pipe daemon (with an idle timeout and a `--no-daemon` flag for CI/one-shot runs). While open `Studio Project` workspaces, decoded bitmaps, and recent bake results stay warm in host memory by handle ID, each Roslyn `execute_code` invocation runs with a fresh local variable scope so repeated AI iterations never fail from stale or redeclared REPL variables.

## Considered Options

- **Stateless CLI with disk reload per invocation**: Rejected because reloading and re-cleaning bitmaps on every CLI step slows agent loops compared to MCP.
- **True persistent Roslyn REPL scope**: Rejected because agent retries frequently redeclare identifiers (`var gait = ...`) and accumulate hidden side-effects across turns.

## Consequences

- Agents interact with warm memory through explicit workspace handles (`Studio.Open(path)`, `Studio.Get(id)`) rather than implicit global script variables.
- Every `execute_code` call enforces a configurable execution timeout and restricted assembly reference list suitable for trusted local automation.
