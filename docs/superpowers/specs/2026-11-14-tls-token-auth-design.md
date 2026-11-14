# TLS + Token Authentication — Design

**Status:** In review (full design, project size)
**Date:** 2026-11-14

## Intent & Why

RhinoMCP's two tiers (Python bridge ↔ Rhino plugin) talk over an
**unauthenticated, unencrypted** TCP link. The interface picker now makes it
easy to bind that listener to all interfaces / a LAN address, which exposes an
open code-execution surface (`run_command`, `execute_rhinoscript_python_code`,
`execute_rhinocommon_csharp_code`) to the network. We want an **opt-in**,
encrypted, authenticated mode so the bridge can safely reach Rhino across a
network, while the current zero-config local setup keeps working untouched.

## Goals

- **Encrypted transport** (TLS) between bridge and plugin.
- **Token authentication** of the client, carried **only inside TLS**.
- The plugin **generates and manages** the token and TLS certificate via a new
  **`mcpsetup`** Rhino command (popup): generate, view/copy, rotate, clear,
  toggle TLS on/off, and **export** `{token, fingerprint}` as a `.json` into a
  **user-chosen directory** on the Rhino machine.
- The exported file is **manually copied** to the Server (the Pi running the
  Python bridge); the bridge reads it to present the token and **pin** the
  self-signed certificate's fingerprint.
- TLS is **optional, global**: when on, it applies to **all** connections;
  when off, behavior is byte-identical to today.
- When transport is **unencrypted**, the **status-tray app warns explicitly**.
- **Cross-platform** (Windows and macOS), so it stays upstream-mergeable.

## Non-Goals

- No CA / PKI; the certificate is self-signed and pinned by fingerprint.
- No mutual-TLS client certificates — the client authenticates with the token,
  not a client cert.
- No per-message nonce / challenge-response — TLS already provides replay
  protection (see Security assumptions).
- No automatic key distribution — the copy to the Server is manual by design.
- No platform-specific secret store (DPAPI / Keychain); key-at-rest protection
  is **filesystem permissions**, the consequence of the cross-platform choice.

## Anti-Goals (would make this a failure even if it "works")

- **Rolling our own crypto.** Use `SslStream` (.NET) and the `ssl` module
  (Python) with standard TLS 1.2+/1.3; never a hand-made cipher/MAC.
- **A plaintext downgrade path in TLS mode.** If TLS is on, a plaintext
  connection must be rejected — never served — or an attacker bypasses TLS by
  simply not using it.
- **The token ever crossing a plaintext link.** In plaintext mode no token is
  sent at all.
- **Accept-any-certificate on the client.** A fingerprint mismatch must abort
  the connection; silently trusting any cert reintroduces MITM/replay.

## Security assumptions (the threat model this rests on)

- **Replay:** In TLS mode the design is replay-safe — TLS record sequence
  numbers stop intra-connection replay, and fresh handshake randoms + ephemeral
  key exchange stop whole-session replay. The static token is safe because it
  lives only inside the encrypted, server-authenticated channel. **This holds
  only if** (a) the client strictly verifies the pinned fingerprint and aborts
  on mismatch, and (b) **TLS 1.3 0-RTT / early data stays disabled** (it is
  replayable by design; standard setups leave it off). In **plaintext mode the
  design is explicitly not secure** (no confidentiality, no auth, replayable) —
  hence the tray warning; that mode is "trusted loopback only."
- **Key at rest:** the plugin's private key sits in a file readable only by the
  owning OS user (restrictive permissions / ACL). Not encrypted at rest (no
  portable keystore); a local attacker with the user's account is out of scope.
- **Token leak:** mitigated by **rotation** via `mcpsetup`, which invalidates
  the old token and requires re-export + re-copy.

## Constraints

- Plugin: C# / RhinoCommon 8, `net8.0`, Eto.Forms for UI. `SslStream`,
  `System.Security.Cryptography.X509Certificates.CertificateRequest` for
  in-process self-signed cert generation (cross-platform in .NET 8).
- Bridge: Python, `server/src/rhinomcp/server.py`; the only socket setup is in
  `RhinoConnection.connect()` (`socket.socket(...).connect(...)`), framing is
  `sendall(4-byte header + json)` / length-prefixed `recv`. TLS wraps the socket
  there; framing is unchanged.
- Must not change the wire protocol in plaintext mode (upstream-bridge compat).

## Approaches considered

1. **Challenge-response / HMAC over plaintext (no TLS).** Rejected: gives no
   confidentiality, and without a per-message MAC the command stream stays
   forgeable/replayable — i.e. rolling our own authenticated encryption.
2. **TLS with a CA or user-supplied certificate.** Rejected: contradicts
   "`mcpsetup` generates it"; adds PKI/ops burden with no benefit on a trusted
   private network.
3. **Windows-only (DPAPI-protected key), one project.** Rejected by the user in
   favor of cross-platform.
4. **Cross-platform, one project (CHOSEN).** `SslStream` ↔ Python `ssl`,
   self-signed cert generated in-plugin and pinned by SHA-256 fingerprint,
   token in a post-handshake auth frame, portable key storage via filesystem
   permissions. One project, plugin tier first then bridge tier, end-to-end
   integration test last.
5. **Phased (management UI first, enforcement later).** Considered; the user
   chose one coherent project instead.

## How (decided)

### Connection mode
- A plugin setting `TlsEnabled` (bool), toggled in `mcpsetup`, is the **global
  mode**. The listener is either all-TLS or all-plaintext; no per-connection
  sniffing, no fallback.
- Bridge side: presence of auth material (env `RHINO_MCP_AUTH_FILE` pointing at
  the copied `.json`) selects TLS mode; absence = plaintext. The user keeps the
  two sides consistent by generating → exporting → copying.

### Certificate & token (plugin)
- On first `mcpsetup` "generate" (or rotate): create a self-signed cert
  (ECDSA P-256) via `CertificateRequest`, long-lived (e.g. 10 years). Persist
  the cert+key as a PKCS#12 (PFX) file in a RhinoMCP app-data dir
  (`SpecialFolder.LocalApplicationData/RhinoMCP/auth/`), with
  owner-only permissions (Unix `chmod 600`; Windows ACL limited to the user).
- Generate a 256-bit random token (hex). Store it beside the cert.
- Compute the cert's **SHA-256 fingerprint** (hex) for export and pinning.

### mcpsetup (Eto popup)
- Shows: TLS on/off toggle; current fingerprint and token (with copy buttons);
  buttons **Generate/Rotate**, **Export…** (folder picker → writes
  `rhinomcp-auth.json`), **Clear**.
- `rhinomcp-auth.json` schema (versioned): `{ "version": 1, "token": "<hex>",
  "fingerprint": "sha256:<hex>" }`.

### Handshake (both tiers)
- TLS mode: plugin wraps each accepted socket in `SslStream` and
  `AuthenticateAsServer(cert)`. Client builds an `ssl` context with
  `check_hostname=False`, `verify_mode=CERT_NONE`, connects, then **verifies the
  peer cert fingerprint** against the pinned value and aborts on mismatch.
- After the handshake the client sends one **auth frame**
  `{ "type": "auth", "token": "<hex>" }` as the first framed message; the plugin
  compares in constant time and either proceeds or sends an error and
  disconnects. A short timeout bounds a client that never authenticates.
- Plaintext mode: unchanged — no TLS, no auth frame, original framed/legacy
  protocol.

### Status & tray
- The per-instance status JSON gains `"tls": <bool>` (alongside the existing
  `host`). `mcpstatus` prints whether the link is encrypted and the fingerprint
  when TLS is on.
- The tray shows a **prominent warning** when `tls` is false — stronger when
  `host` is non-loopback (unencrypted + network-reachable).

### Testing
- Pure, off-network unit tests both sides: constant-time token compare,
  fingerprint computation, `rhinomcp-auth.json` (de)serialization + schema
  version, mode resolution (auth-file present ⇒ TLS; `TlsEnabled` toggle).
- Integration (Python, against a TLS mock): happy path; **reject on fingerprint
  mismatch**; **reject plaintext when TLS is on**; **no token sent in plaintext
  mode**. These three are mandatory security tests.

## Resolved in review (builder check)

These were settled from the goals/anti-goals; they are decisions, not open
questions:

1. **TLS on but no usable cert/token → fail-closed.** If `TlsEnabled` is true
   but no valid cert+token exists (never generated, or after `Clear`),
   `mcpstart` **refuses to start** and says why; it never serves plaintext.
   `Clear` also sets `TlsEnabled=false`, so "TLS on, no material" is
   unreachable.
2. **Network-exposure gate.** In TLS mode (auth file present) the bridge allows
   a non-loopback `RHINO_MCP_HOST` **without** `RHINO_MCP_ALLOW_REMOTE` — the
   link is now authenticated + encrypted — and the import-time guard's condition
   and message are updated accordingly. `RHINO_MCP_ALLOW_REMOTE` stays required
   only for the **TLS-off + non-loopback** case. The plugin's interface-picker
   warning is unchanged.
3. **Auth contract (no reconnect loop).** The plugin answers the auth frame with
   an explicit result — `{ "type":"auth_result","ok":true }` before any command,
   or `{ "type":"auth_result","ok":false,"message":… }` then disconnect. The
   bridge treats an auth failure as a **fatal, non-retryable** error (distinct
   from `TransientRhinoConnectionError`, so no auto-reconnect loop) and surfaces
   an actionable message ("token rejected — re-export and re-copy
   rhinomcp-auth.json"). Auth-OK must precede the first real command.
4. **Rotation / toggle lifecycle.** Toggling `TlsEnabled` or rotating takes
   effect on the **next `mcpstart`**; it does not mutate a running listener or
   live connections. The bridge reads its config at startup, so the re-key
   procedure is: rotate in `mcpsetup` → export → copy to the Server → **restart
   the bridge** (MCP client reconnect). Hot reload / re-keying live connections
   is out of scope.
5. **Legacy protocol in TLS mode.** TLS mode is **framed-only**: the legacy
   bare-JSON path is disabled and any connection that does not present a valid
   auth frame as its first framed message is rejected. Plaintext mode keeps the
   legacy sniff for upstream compatibility.

6. **Unencrypted-warning surface (cross-platform).** The warning is delivered
   portably through the **Rhino command line** (`RhinoApp.WriteLine`) on all
   platforms: a prominent warning at `mcpstart` when TLS is off, and a warning
   line in `mcpstatus` whenever `tls` is false (stronger wording when `host` is
   non-loopback). On **Windows**, the tray additionally shows its persistent
   visual warning. No separate macOS GUI is built.

## Left to the builder

- Idiomatic Eto layout of the `mcpsetup` dialog and the folder picker.
- Exact cross-platform permission-setting (Unix mode bits vs Windows ACL) on the
  key file.
- Precise placement of the auth frame within the existing framing drain loop and
  the authentication timeout value.
- `SslStream` / `ssl` option details (protocol floor TLS 1.2, 0-RTT left off).
