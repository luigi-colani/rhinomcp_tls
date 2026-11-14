# TLS + Token Authentication Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add an opt-in, global TLS-encrypted + token-authenticated mode between the Python bridge and the Rhino plugin, managed with a new `mcpsetup` command, with an explicit unencrypted-mode warning.

**Architecture:** Each tier keeps its security decisions in a pure, dependency-free module that is unit-tested off-Rhino/off-network (token compare, fingerprint, auth-file JSON, mode/gate resolution). The Rhino/Eto/OS and socket glue consumes those modules; the handshake and its security properties are proven by integration tests against a TLS mock. Plaintext mode is byte-identical to today.

**Tech Stack:** C# / .NET 8, RhinoCommon 8, Eto.Forms, `SslStream`, `System.Security.Cryptography.X509Certificates`; Python, `ssl`, pytest, xUnit.

**Spec:** `docs/superpowers/specs/2026-11-14-tls-token-auth-design.md`

## Global Constraints

- **Shared wire contract (both tiers must match exactly):**
  - Export file `rhinomcp-auth.json`: `{ "version": 1, "token": "<hex, 64 chars>", "fingerprint": "sha256:<hex>" }`.
  - Auth frame (client→plugin, the first framed message in TLS mode): `{ "type": "auth", "token": "<hex>" }`.
  - Auth result (plugin→client, before any command): `{ "type": "auth_result", "ok": true }` or `{ "type": "auth_result", "ok": false, "message": "<reason>" }`, then disconnect on `ok:false`.
  - Per-instance status JSON gains `"tls": <bool>`.
- **Security invariants (never violate):** token is sent only inside TLS; TLS mode is framed-only (legacy bare-JSON rejected); no plaintext served while TLS is on (fail-closed if no material); client aborts on fingerprint mismatch; TLS 1.2 floor, 0-RTT off; constant-time token compare.
- **Compatibility:** plaintext mode does not change the wire protocol; an unmodified upstream bridge must still work against the plugin in plaintext mode.
- **Cross-platform:** Windows + macOS. Key at rest protected by filesystem permissions only (owner-only); no DPAPI/Keychain. Warning surface: Rhino command line on all platforms, plus the Windows tray.
- **Env var:** `RHINO_MCP_AUTH_FILE` (path to the copied `rhinomcp-auth.json`); its presence selects TLS mode on the bridge.

## Review Focus

- **Fingerprint mismatch (client):** a server presenting any other cert must abort the connection, not proceed — Task 8 integration test.
- **Plaintext while TLS on (plugin):** a non-TLS connection must be rejected when `TlsEnabled` — Task 4 (+ Task 8) test.
- **TLS on with no cert/token (plugin):** `mcpstart` must fail-closed, never serve plaintext — Task 4 test.
- **Bad/rotated token (bridge):** must be a fatal, non-retryable error, not an auto-reconnect loop with a transient error — Task 8 test.
- **Plaintext mode unchanged (both):** no token sent in plaintext; upstream bridge still connects — Task 8 test + plaintext path left untouched.

---

## Tier 1 — Plugin (C#)

### Task 1: Pure auth helpers + unit tests

**Files:**
- Create: `plugin/Auth/AuthMaterial.cs`, `plugin/Auth/TokenUtil.cs`
- Create: `tests/RhinoMCP.Auth.Tests/RhinoMCP.Auth.Tests.csproj`, `tests/RhinoMCP.Auth.Tests/AuthHelpersTests.cs`

**Interfaces (Produces):**
- `record AuthMaterial(int Version, string Token, string Fingerprint)` with `string ToJson()` and `static AuthMaterial FromJson(string)` (Newtonsoft), `static AuthMaterial Current(string token, string fingerprint)` (Version=1).
- `static class TokenUtil`: `string NewToken()` (32 random bytes → hex, `RandomNumberGenerator`); `bool ConstantTimeEquals(string a, string b)` (`CryptographicOperations.FixedTimeEquals` over UTF-8 bytes); `string Sha256Fingerprint(byte[] derCert)` → `"sha256:" + hex`.

- [ ] **Step 1:** Test project (`net8.0`, xUnit 2.9.2 / runner 2.8.2 / Test.Sdk 17.11.1), `<Compile Include="..\..\plugin\Auth\AuthMaterial.cs" />` and `TokenUtil.cs`.
- [ ] **Step 2:** Write failing tests: `AuthMaterial_round_trips_json`; `AuthMaterial_rejects_wrong_version`; `NewToken_is_64_hex_chars_and_unique`; `ConstantTimeEquals_true_for_equal_false_for_diff_and_length`; `Sha256Fingerprint_is_stable_and_prefixed`.
- [ ] **Step 3:** Run tests, verify fail (`dotnet test tests/RhinoMCP.Auth.Tests`).
- [ ] **Step 4:** Implement the two files per the Interfaces.
- [ ] **Step 5:** Run tests, verify pass.
- [ ] **Step 6:** Commit — `feat(auth): pure token/fingerprint/auth-file helpers (tested)`.

### Task 2: Self-signed certificate generation + key storage

**Files:**
- Create: `plugin/Auth/TlsCertificate.cs`
- Test: add `TlsCertificateTests.cs` to the Auth test project (+ `<Compile Include>` the file).

**Interfaces (Produces):**
- `static class TlsCertificate`:
  - `X509Certificate2 Generate()` — ECDSA P-256 self-signed, 10-year validity, subject `CN=RhinoMCP`, with private key.
  - `void Save(X509Certificate2 cert, string pfxPath)` — writes PKCS#12 and sets owner-only permissions (Unix `chmod 600` via `File.SetUnixFileMode`; Windows restrictive ACL via `FileSystemAclExtensions`).
  - `X509Certificate2 Load(string pfxPath)`.
  - Reuse `TokenUtil.Sha256Fingerprint(cert.RawData)` for the fingerprint.

**Interfaces (Consumes):** `TokenUtil` (Task 1).

- [ ] **Step 1:** Write failing tests: `Generate_has_private_key_and_cn`; `Save_then_Load_round_trips_and_fingerprint_stable`; `Save_sets_owner_only_permissions` (assert Unix mode 600 when `OperatingSystem.IsWindows()` is false; skip/assert-ACL otherwise).
- [ ] **Step 2:** Run, verify fail.
- [ ] **Step 3:** Implement `TlsCertificate.cs`.
- [ ] **Step 4:** Run, verify pass.
- [ ] **Step 5:** Commit — `feat(auth): self-signed cert generation and owner-only key storage`.

### Task 3: Auth state (settings, generate/rotate/clear, export, fail-closed gate)

**Files:**
- Create: `plugin/Auth/AuthState.cs`
- Test: add `AuthStateTests.cs` (pure parts only).

**Interfaces (Produces):**
- `static class AuthState`:
  - props from plugin settings: `bool TlsEnabled { get; set; }` (key `TlsEnabled`), token (`AuthToken`), cert pfx under `LocalApplicationData/RhinoMCP/auth/server.pfx`.
  - `bool HasMaterial()` — token non-empty AND cert file loads.
  - `(string token, string fingerprint) GenerateOrRotate()` — new token + new cert, persisted; returns values.
  - `void Clear()` — deletes token + cert and **sets `TlsEnabled=false`**.
  - `string ExportTo(string directory)` — writes `rhinomcp-auth.json` (via `AuthMaterial`) into `directory`, returns full path.
  - `string ValidateForStart()` — returns null when OK, or an error string when `TlsEnabled && !HasMaterial()` (fail-closed).

**Interfaces (Consumes):** `TlsCertificate`, `TokenUtil`, `AuthMaterial`; `RhinoMCPPlugin.Instance.Settings`.

- [ ] **Step 1:** Failing tests for the pure/injectable parts: `ExportTo_writes_valid_auth_json` (point at a temp dir, parse back with `AuthMaterial.FromJson`); `ValidateForStart_fails_when_tls_on_without_material`; `ValidateForStart_ok_when_tls_off`. (Settings-backed props are build-verified; factor the export/validate logic to take token+fingerprint+flag args so they are testable without Rhino settings.)
- [ ] **Step 2:** Run, verify fail.
- [ ] **Step 3:** Implement `AuthState.cs`.
- [ ] **Step 4:** Run tests (pure) pass; `dotnet build plugin/rhinomcp.csproj -c Release` succeeds.
- [ ] **Step 5:** Commit — `feat(auth): plugin auth state, export, and fail-closed start gate`.

### Task 4: TLS listener + auth handshake in the server

**Files:**
- Modify: `plugin/RhinoMCPServer.cs`, `plugin/RhinoMCPServerController.cs`
- Test: add `AuthHandshakeTests.cs` for the pure frame logic.

**Interfaces:**
- Consumes: `AuthState`, `TokenUtil`, `AuthMaterial` (Tasks 1–3), existing `StartResult`.
- Produces (new pure helpers on the server, testable): `static bool IsAuthFrame(JObject, out string token)`; `static JObject AuthResult(bool ok, string message = null)`.
- Server behavior: `RhinoMCPServer` gains a TLS mode (constructed with the cert + a token validator, or reads `AuthState`). In `HandleClient`, when TLS is on: wrap the stream in `SslStream` and `AuthenticateAsServer(cert, clientCertificateRequired:false, SslProtocols.Tls12|Tls13, checkCertificateRevocation:false)`; then require the first framed message to be a valid auth frame (constant-time token compare) within a short timeout, reply `auth_result`, and disconnect on failure. Legacy bare-JSON sniff is **disabled** in TLS mode. When TLS is off: unchanged.
- `RhinoMCPServerController.StartServer`: before starting, call `AuthState.ValidateForStart()`; on error, **do not start** (fail-closed) and `WriteLine` the reason. Pass TLS material to the server when `TlsEnabled`.

- [ ] **Step 1:** Failing tests: `IsAuthFrame_accepts_type_auth_with_token`; `IsAuthFrame_rejects_other_frames`; `AuthResult_shapes_ok_and_error`.
- [ ] **Step 2:** Run, verify fail.
- [ ] **Step 3:** Implement the frame helpers.
- [ ] **Step 4:** Implement the `SslStream` wrap, framed-only TLS path, auth handshake, and the fail-closed gate in the controller. Adapt the read-readiness check (the current `DataAvailable`/`Poll` polling) to work over `SslStream` (blocking read with the socket timeout).
- [ ] **Step 5:** `dotnet build plugin/rhinomcp.csproj -c Release` succeeds; frame tests pass.
- [ ] **Step 6:** Commit — `feat(auth): TLS listener, framed-only auth handshake, fail-closed start`.

### Task 5: `mcpsetup` command + Eto dialog

**Files:**
- Create: `plugin/Commands/MCPSetupCommand.cs`, `plugin/Auth/SetupDialog.cs`

**Interfaces (Consumes):** `AuthState`.

- [ ] **Step 1:** Implement `mcpsetup` (EnglishName `mcpsetup`) opening an Eto `Dialog` with: a **TLS on/off** checkbox (bound to `AuthState.TlsEnabled`); read-only fingerprint + token fields with copy buttons; **Generate/Rotate** (calls `GenerateOrRotate`), **Export…** (folder picker → `AuthState.ExportTo`), **Clear** (calls `Clear`, which also unticks TLS); a note that rotating/toggling applies on the next `mcpstart` and the bridge must be restarted.
- [ ] **Step 2:** `dotnet build` succeeds.
- [ ] **Step 3:** Manual verify in Rhino (after deploy): `mcpsetup` generates, shows fingerprint+token, exports a valid `rhinomcp-auth.json` to a chosen folder; `Clear` unticks TLS. Record results.
- [ ] **Step 4:** Commit — `feat(auth): mcpsetup command and management dialog`.

### Task 6: Status flag + unencrypted-mode warning (command line + tray)

**Files:**
- Modify: `plugin/InstanceStatusFile.cs` (add `"tls"`), `plugin/Commands/MCPStatusCommand.cs`, `plugin/RhinoMCPServerController.cs` (warn at `mcpstart` when TLS off), `tray/Instances.cs` + `tray/StatusPopup.cs` (parse `tls`, show warning when false).

- [ ] **Step 1:** Add `"tls"` to the status JSON from the running server's mode.
- [ ] **Step 2:** `mcpstart` prints a prominent warning line when TLS is off (stronger when host is non-loopback); `mcpstatus` shows encrypted/plaintext + fingerprint when on, and the same warning when off.
- [ ] **Step 3:** Tray reads `tls` and renders a visible warning for any instance running unencrypted.
- [ ] **Step 4:** `dotnet build rhinomcp.sln -c Release` (plugin + tray) succeeds.
- [ ] **Step 5:** Manual verify: tray shows the warning for a plaintext instance; console warnings appear. Record results.
- [ ] **Step 6:** Commit — `feat(auth): surface TLS state and warn on unencrypted transport`.

---

## Tier 2 — Bridge (Python)

### Task 7: Pure auth module + unit tests

**Files:**
- Create: `server/src/rhinomcp/auth.py`
- Test: `server/tests/test_auth.py`

**Interfaces (Produces):**
- `load_auth_file(path) -> AuthConfig|None` — parse+validate `rhinomcp-auth.json` (version==1, token hex, fingerprint `sha256:` prefix); raise a clear error on malformed.
- `fingerprint_matches(der_cert: bytes, pinned: str) -> bool` — SHA-256 of DER vs pinned, case-insensitive, constant-time.
- `resolve_mode(env) -> ("tls"|"plain", AuthConfig|None)` — `RHINO_MCP_AUTH_FILE` present ⇒ TLS.
- `remote_allowed(host, tls_mode, allow_remote_env) -> bool` — non-loopback allowed when `tls_mode`, else requires `RHINO_MCP_ALLOW_REMOTE`.

- [ ] **Step 1:** Write failing tests: valid file loads; wrong version / bad token / missing fingerprint raise; `fingerprint_matches` true/false incl. case; `resolve_mode` picks tls iff env set; `remote_allowed` matrix (loopback always; non-loopback needs tls or allow_remote).
- [ ] **Step 2:** `pytest server/tests/test_auth.py` → fail.
- [ ] **Step 3:** Implement `auth.py`.
- [ ] **Step 4:** `pytest server/tests/test_auth.py` → pass.
- [ ] **Step 5:** Commit — `feat(auth): bridge pure auth module (tested)`.

### Task 8: Bridge TLS connect + pinning + auth frame + fatal-on-reject

**Files:**
- Modify: `server/src/rhinomcp/server.py` (`connect()`, the import-time host gate, error classes)
- Test: `server/tests/test_tls_integration.py` (+ a TLS mock, extending `server/tests/mock_rhino_server.py`)

**Interfaces:**
- Consumes: `auth.py` (Task 7); existing framing (`sendall(header+json)` / length-prefixed recv), `TransientRhinoConnectionError`.
- Produces: a new `RhinoAuthError` (fatal, **not** a subclass of the transient error) raised on fingerprint mismatch or `auth_result.ok==false`; `connect()` in TLS mode wraps the socket (`ssl.SSLContext(PROTOCOL_TLS_CLIENT)`, `check_hostname=False`, `verify_mode=CERT_NONE`, minimum_version TLS 1.2), verifies `fingerprint_matches(getpeercert(binary_form=True), pinned)` and aborts on mismatch, sends the auth frame, reads `auth_result`, and raises `RhinoAuthError` on failure. The reconnect/retry path (`get_rhino_connection`, the transient handler) must treat `RhinoAuthError` as terminal (surface it, do not auto-reconnect/loop). The import-time gate uses `auth.remote_allowed(...)` so TLS mode no longer demands `RHINO_MCP_ALLOW_REMOTE`, with an updated message.

- [ ] **Step 1:** Add a TLS mock plugin server (self-signed cert, framed protocol, configurable: require auth frame, accept/reject token) and write failing tests: `happy_path_tls_auth`; `fingerprint_mismatch_aborts`; `plaintext_rejected_when_tls_on` (mock requires TLS; plain connect fails); `no_token_sent_in_plaintext_mode`; `rejected_token_is_fatal_not_retried` (assert `RhinoAuthError` and that the connection is not re-attempted in a loop).
- [ ] **Step 2:** `pytest server/tests/test_tls_integration.py` → fail.
- [ ] **Step 3:** Implement the `connect()` TLS path, `RhinoAuthError`, the terminal handling in the reconnect path, and the gate update.
- [ ] **Step 4:** `pytest server/tests/test_tls_integration.py` and the existing suite → pass (plaintext tests unaffected).
- [ ] **Step 5:** Commit — `feat(auth): bridge TLS connect, fingerprint pinning, token auth, fatal reject`.

### Task 9: Wire-contract schema + end-to-end verification

**Files:**
- Create: `contracts/auth-frame.schema.json`, `contracts/auth-result.schema.json`, `contracts/auth-file.schema.json` (match the Global Constraints shapes).
- Modify: `README.md` (a short "Authentication (TLS + token)" section + a `RHINO_MCP_AUTH_FILE` row in the operator-switches table).

- [ ] **Step 1:** Add the three JSON Schemas and the README section.
- [ ] **Step 2:** Build the plugin + run both test suites green.
- [ ] **Step 3:** Manual end-to-end on the Rhino machine + bridge: `mcpsetup` → enable TLS → generate → export → copy to the Server → set `RHINO_MCP_AUTH_FILE` → restart bridge → confirm `describe_capabilities` works over TLS; flip the token (rotate) and confirm the bridge fails fatally with the actionable message; turn TLS off and confirm the tray/console warning. Record results.
- [ ] **Step 4:** Commit — `docs(auth): wire-contract schemas and README authentication section`.
