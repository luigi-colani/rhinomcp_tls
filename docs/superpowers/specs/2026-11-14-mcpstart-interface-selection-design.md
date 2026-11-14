# mcpstart Interface Selection — Design

**Status:** Approved (short design, small change)
**Date:** 2026-11-14

## Intent & Why

The RhinoMCP server must be reachable from another machine on the LAN (a
remote MCP bridge on a Raspberry Pi), not only from localhost. Upstream
0.5.1 hardcodes the bind host to `127.0.0.1`. A prior patch made the host
an environment variable (`RHINOMCP_HOST`, default `0.0.0.0`). The user
wants a friendlier, discoverable way to pick the interface: a small popup
when `mcpstart` is run by hand, the last choice remembered, and the active
interface shown by `mcpstatus`.

## Goals

- Interactive `mcpstart` shows a popup to choose the bind interface.
- The chosen interface is remembered across Rhino restarts (per user).
- `mcpstatus` shows which interface is bound (running) or which the next
  start will use (stopped), in human-readable form.

## Non-Goals / Anti-Goals

- No status-tray control or tray→plugin channel (explicitly dropped).
- No live re-bind of a running server.
- No new persistence beyond the single remembered host.
- Scripted / startup-script `mcpstart` MUST NOT pop a dialog (would block
  automation) — it resolves the host silently.

## Constraints

- C# Rhino 8 plugin (`net8.0`, output `.rhp`), built on a .NET 8 machine
  (the build laptop, via SSH). No test infrastructure exists in the repo.
- UI uses Eto.Forms (already a dependency).
- Persistence via Rhino `PlugIn.Settings` (PersistentSettings).

## Approaches considered

1. **Env var only (status quo).** Already works but not discoverable; no
   UI, no memory. Rejected: user wants a picker.
2. **Rhino command-line option `mcpstart Host=`.** Scriptable, low effort,
   but not the "popup" the user asked for. Rejected as the primary.
3. **Status-tray dropdown with live re-bind.** Needs a new tray→plugin
   control channel and live listener restart; largest effort and extra
   security surface. Rejected by the user as too much.
4. **Eto popup at interactive `mcpstart` (chosen).** Fits the existing
   command + Eto stack, no new channel, local change.

## How (decided)

- **Popup:** interactive `mcpstart` (`RunMode.Interactive`) shows an Eto
  dialog with a dropdown: `Alle Interfaces (0.0.0.0)`, `Nur dieser Rechner
  (127.0.0.1)`, then one entry per up, non-loopback IPv4 NIC
  (`<name> — <ip>`), plus OK / Abbrechen. Cancel → server does not start.
- **Default selection (interactive):** first non-blank of
  [remembered, `RHINOMCP_HOST`, `0.0.0.0`]. If that host is not among the
  current NIC options, it is still added so it can be preselected.
- **Scripted host (no popup):** first non-blank of
  [`RHINOMCP_HOST`, remembered, `0.0.0.0`].
- **Remember:** only a successful interactive popup choice writes the
  remembered host (`PlugIn.Settings`, key `LastBindHost`).
- **mcpstatus (Rhino console, unchanged medium):**
  - Running: `listening on <described>:<port>` where `0.0.0.0` reads as
    "alle Interfaces (0.0.0.0)", `127.0.0.1` as "nur dieser Rechner
    (127.0.0.1)", a NIC IP as "<name> — <ip>", otherwise the raw host.
  - Stopped: add a line "Nächster mcpstart bindet: <described>" using the
    scripted-resolution host.
- **Port:** untouched (auto-port / `RHINO_MCP_PORT` as in 0.5.1).

## Left to the builder

- Idiomatic Eto dialog construction and layout.
- Exact NIC filtering details (up state, IPv4, skip loopback/link-local).
