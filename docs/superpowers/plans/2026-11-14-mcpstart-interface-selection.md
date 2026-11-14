# mcpstart Interface Selection Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a user pick the RhinoMCP bind interface from a popup at interactive `mcpstart`, remember the choice, and show the active interface in `mcpstatus`.

**Architecture:** All decision logic (host precedence, option list, display label) lives in one Rhino-free static helper (`BindHost`) that is unit-tested off-Rhino. Thin Rhino/Eto/OS-coupled glue (NIC enumeration, persistent settings, the Eto dialog, command wiring) consumes it and is verified by compiling and running in Rhino.

**Tech Stack:** C# / .NET 8, RhinoCommon 8, Eto.Forms, xUnit (new, pure-helper tests only).

**Spec:** `docs/superpowers/specs/2026-11-14-mcpstart-interface-selection-design.md`

## Global Constraints

- Target `net8.0`, plugin output `.rhp`; built on the .NET 8 build laptop via SSH.
- Scripted `mcpstart` (`RunMode.Scripted`) MUST NOT show any dialog.
- Persistence key is exactly `LastBindHost` in `RhinoMCPPlugin.Instance.Settings`.
- Default host when nothing else resolves is exactly `0.0.0.0`.
- UI/label strings are German, matching the spec verbatim: `Alle Interfaces (0.0.0.0)`, `Nur dieser Rechner (127.0.0.1)`, `<name> — <ip>`.

## Review Focus

- Scripted/startup `mcpstart` reaching the Eto dialog — would hang automation; wiring must gate the dialog on `RunMode.Interactive` (Task 4).
- No non-loopback NIC present (e.g. offline laptop) — option list must still offer `0.0.0.0` and `127.0.0.1` (Task 1 test).
- Remembered host no longer matches any current NIC (network changed) — it must still appear and be preselectable, not silently lost (Task 1 test).
- Blank/whitespace `RHINOMCP_HOST` or remembered value — treated as unset, not bound literally (Task 1 test).
- Settings read before the plugin instance exists — `GetRemembered()` returns null without throwing (Task 2, guarded `?.`).

---

### Task 1: Pure `BindHost` helper + unit tests

**Files:**
- Create: `plugin/BindHost.cs`
- Create: `tests/RhinoMCP.BindHost.Tests/RhinoMCP.BindHost.Tests.csproj`
- Test: `tests/RhinoMCP.BindHost.Tests/BindHostTests.cs`

**Interfaces:**
- Produces:
  - `readonly record struct NicInfo(string Name, string Ip)` in namespace `RhinoMCPPlugin`.
  - `readonly record struct BindHostOption(string Host, string Label)`.
  - `static string BindHost.ResolveHost(params string?[] candidates)` — first non-blank (trimmed) candidate, else `"0.0.0.0"`.
  - `static IReadOnlyList<BindHostOption> BindHost.BuildOptions(IEnumerable<NicInfo> nics, string? ensureHost = null)` — `0.0.0.0` label `Alle Interfaces (0.0.0.0)` first, `127.0.0.1` label `Nur dieser Rechner (127.0.0.1)` second, then each NIC as `{Ip}` / `{Name} — {Ip}`; if `ensureHost` is non-blank and matches no entry, append it as `{ensureHost}` / `{ensureHost}`.
  - `static string BindHost.DescribeHost(string host, IEnumerable<NicInfo> nics)` — `0.0.0.0`→`alle Interfaces (0.0.0.0)`, `127.0.0.1`→`nur dieser Rechner (127.0.0.1)`, NIC-ip match→`{Name} — {Ip}`, else `host`.

- [ ] **Step 1: Create the xUnit test project** referencing the helper file directly so no Rhino assembly is pulled in.
  - `.csproj`: `net8.0`, `<PackageReference Include="xunit" Version="2.9.2" />`, `<PackageReference Include="xunit.runner.visualstudio" Version="2.8.2" />`, `<PackageReference Include="Microsoft.NET.Test.Sdk" Version="17.11.1" />`, and `<Compile Include="..\..\plugin\BindHost.cs" />`.

- [ ] **Step 2: Write the failing tests** in `BindHostTests.cs`:
```csharp
[Fact] void ResolveHost_prefers_first_nonblank();          // ("", " ", "127.0.0.1") => "127.0.0.1"
[Fact] void ResolveHost_defaults_to_all_interfaces();      // () or all blank => "0.0.0.0"
[Fact] void BuildOptions_has_all_then_loopback_first();    // [0]=0.0.0.0, [1]=127.0.0.1
[Fact] void BuildOptions_with_no_nics_still_offers_two();  // count == 2
[Fact] void BuildOptions_lists_nics_as_name_dash_ip();     // NicInfo("Ethernet","192.168.1.10") => label "Ethernet — 192.168.1.10"
[Fact] void BuildOptions_appends_ensureHost_when_absent(); // ensureHost "10.0.0.5" absent => present once
[Fact] void BuildOptions_does_not_duplicate_ensureHost();  // ensureHost equal to a NIC ip => no dup
[Fact] void DescribeHost_maps_wildcard_loopback_nic_and_passthrough();
```

- [ ] **Step 3: Run tests, verify they fail** — `dotnet test tests/RhinoMCP.BindHost.Tests` → compile error / FAIL (BindHost missing).

- [ ] **Step 4: Implement `plugin/BindHost.cs`** with the signatures in Interfaces. Pure; no `using Rhino`/`Eto`. `ResolveHost` trims and skips null/whitespace.

- [ ] **Step 5: Run tests, verify pass** — `dotnet test tests/RhinoMCP.BindHost.Tests` → PASS.

- [ ] **Step 6: Commit** — `feat(bt): BindHost helper for interface selection (pure, tested)`.

---

### Task 2: NIC enumeration + remembered-host settings (glue)

**Files:**
- Create: `plugin/NetworkInterfaces.cs`
- Create: `plugin/BindHostSettings.cs`

**Interfaces:**
- Consumes: `NicInfo` (Task 1).
- Produces:
  - `static IReadOnlyList<NicInfo> NetworkInterfaces.Ipv4()` — up, non-loopback, non-link-local IPv4 addresses via `System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()`, each as `NicInfo(nic.Name, address)`.
  - `static string? BindHostSettings.GetRemembered()` — `RhinoMCPPlugin.Instance?.Settings.GetString("LastBindHost", null)`, null-safe.
  - `static void BindHostSettings.Remember(string host)` — `RhinoMCPPlugin.Instance?.Settings.SetString("LastBindHost", host)`.

- [ ] **Step 1: Implement both files** per the signatures above. No unit test (OS/Rhino-coupled, non-deterministic); covered by compile + manual run.
- [ ] **Step 2: Verify compile** — build the plugin on the laptop: `dotnet build plugin/rhinomcp.csproj -c Release` → success.
- [ ] **Step 3: Commit** — `feat(bt): NIC enumeration and remembered-host settings`.

---

### Task 3: Thread chosen host through `StartServer`

**Files:**
- Modify: `plugin/RhinoMCPServerController.cs`

**Interfaces:**
- Consumes: `BindHost.ResolveHost` (Task 1), `BindHostSettings.GetRemembered` (Task 2).
- Produces: `static bool RhinoMCPServerController.StartServer(int requestedPort = 0, string? host = null)`. When `host` is null (scripted path), resolve it as `BindHost.ResolveHost(Environment.GetEnvironmentVariable("RHINOMCP_HOST"), BindHostSettings.GetRemembered())`. Server is constructed `new RhinoMCPServer(effectiveHost, port)` and all `RhinoApp.WriteLine` host references use `effectiveHost`.

- [ ] **Step 1: Replace the earlier env-patch block** (`static readonly DefaultHost = ResolveHost()` / `ResolveHost()`) with the host-parameter flow: add the `host` param, compute `effectiveHost`, pass it to the `RhinoMCPServer` constructor, and use it in the start/failure log lines (drop `DefaultHost`).
- [ ] **Step 2: Verify compile** — `dotnet build plugin/rhinomcp.csproj -c Release` → success.
- [ ] **Step 3: Commit** — `feat(bt): StartServer accepts an explicit bind host`.

---

### Task 4: Interface popup + `mcpstart` wiring + remember

**Files:**
- Create: `plugin/InterfacePrompt.cs`
- Modify: `plugin/Commands/MCPStartCommand.cs`

**Interfaces:**
- Consumes: `BindHost` (Task 1), `NetworkInterfaces.Ipv4`, `BindHostSettings` (Task 2), `StartServer(port, host)` (Task 3).
- Produces: `static bool InterfacePrompt.TryGetHost(string defaultHost, IReadOnlyList<BindHostOption> options, out string chosenHost)` — Eto `Dialog<bool>` with a `DropDown` (items = option labels, selected = the option whose `Host == defaultHost`) and OK / Abbrechen; returns false on cancel.

- [ ] **Step 1: Implement `InterfacePrompt.cs`** — idiomatic Eto `Dialog<bool>`; DefaultButton OK, AbortButton Abbrechen; map selected index back to `options[i].Host`.
- [ ] **Step 2: Wire `MCPStartCommand.RunCommand`** — only when `mode == RunMode.Interactive`: `var nics = NetworkInterfaces.Ipv4(); var def = BindHost.ResolveHost(BindHostSettings.GetRemembered(), Environment.GetEnvironmentVariable("RHINOMCP_HOST")); var options = BindHost.BuildOptions(nics, def);` then `TryGetHost`; cancel → `return Result.Cancel`; on chosen host, `StartServer(port, host)` and on success `BindHostSettings.Remember(host)`. Scripted path unchanged: `StartServer(port)` (host null).
- [ ] **Step 3: Verify compile** — `dotnet build plugin/rhinomcp.csproj -c Release` → success.
- [ ] **Step 4: Manual verification in Rhino** (after deploy): run `mcpstart` → popup appears, default preselected; choose `127.0.0.1`, OK → `mcpstatus`/console shows loopback bind; restart Rhino, `mcpstart` → `127.0.0.1` preselected (remembered). Run `_mcpstart` scripted (no dialog). Record results.
- [ ] **Step 5: Commit** — `feat(bt): interface-selection popup at interactive mcpstart`.

---

### Task 5: `mcpstatus` interface display

**Files:**
- Modify: `plugin/Commands/MCPStatusCommand.cs`

**Interfaces:**
- Consumes: `BindHost.DescribeHost`, `NetworkInterfaces.Ipv4`, `BindHostSettings.GetRemembered`, `BindHost.ResolveHost`.

- [ ] **Step 1: Running branch** — change the `listening on {server.Host}:{server.Port}` line to describe the host: `listening on {BindHost.DescribeHost(server.Host, nics)}:{server.Port}`.
- [ ] **Step 2: Stopped branch** — after the "server not running" line, add `RhinoApp.WriteLine($"  Nächster mcpstart bindet: {BindHost.DescribeHost(scriptedHost, nics)}")` where `scriptedHost = BindHost.ResolveHost(Environment.GetEnvironmentVariable("RHINOMCP_HOST"), BindHostSettings.GetRemembered())`.
- [ ] **Step 3: Verify compile** — `dotnet build plugin/rhinomcp.csproj -c Release` → success.
- [ ] **Step 4: Manual verification in Rhino** (after deploy): `mcpstatus` while stopped shows the "Nächster mcpstart bindet" line; while running on `0.0.0.0` shows "alle Interfaces (0.0.0.0)". Record results.
- [ ] **Step 5: Commit** — `feat(bt): mcpstatus shows the bound interface`.
