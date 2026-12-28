---
status: accepted
---

# Unified Local Companion Server (Command Hook Relay + Streamable HTTP MCP)

**Companion Session** tracking runs on a single local C# HTTP server bound exclusively to `127.0.0.1` (default port `27420`). Agents report through a **command hook relay**, `XiaoheiDesktopPet.exe --hook --source <agent>`, which reads the hook payload from stdin and forwards a minimal status event to the server. A Streamable HTTP MCP endpoint on the same server follows after the relay ships.

## Considered Options

- **Native HTTP hooks as the main route**: Rejected because of the five supported agents only Claude Code offers HTTP hooks, and even there `SessionStart` accepts only `command` and `mcp_tool`. All five support command hooks.
- **Hooks only, no MCP**: Rejected because some agents or workflows benefit from active MCP tool calls (e.g., setting pet mood or posting a short milestone note).
- **Separate Stdio MCP binary**: Rejected to avoid spawning extra sidecar processes.
- **Kestrel**: Rejected because it brings in ASP.NET Core only to gain ephemeral port 0 in tests. `HttpListener` with a test-chosen free port is enough.

## Consequences

- Hooks consume zero LLM tokens.
- The relay always exits with code 0 within 2 seconds and writes nothing to stdout (for Antigravity, on the three events it is installed on, an empty JSON object, which approves and denies nothing), so a stopped or slow pet can never block an agent or approve or deny anything on the user's behalf. Agents otherwise wait up to 600 seconds for a hook.
- The relay forwards only source, session id, event, and project folder name. Prompts, commands, file contents, and tool arguments are dropped before sending.
- Binding to `127.0.0.1` does not stop web pages from calling the server. Every route therefore checks an allowed `Host`, rejects any request with an `Origin` header, requires JSON, caps the body size, and requires a per-install local token.
- Each agent has its own event mapping. Cursor and Antigravity document no approval event, so approval alerts are not offered for them.
- MCP supports revision 2026-07-28 and the last `initialize`-based revision before it, since the two are incompatible and clients will be mixed.
- KuroCat uses the same default port. A busy port is reported in settings and never silently replaced by another port.
- In Dual Stage mode, Companion Session overlays render on one priority stage (defaulting to Desk Stage when open) to prevent visual duplication.

Evidence: `docs/research/kurocat-dual-stage-migration-gaps.md`, sections A3, A4, A5, C6.
