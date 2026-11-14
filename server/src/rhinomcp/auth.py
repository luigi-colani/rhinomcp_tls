"""Pure authentication helpers for the Python bridge.

No sockets or TLS here — just loading/validating the exported auth file,
pinning comparison, and the mode/remote-exposure decisions. This keeps the
security logic unit-testable off the network; the socket wiring lives in
``server.py``.
"""

from __future__ import annotations

import hashlib
import hmac
import json
import os
from dataclasses import dataclass
from typing import Mapping, Optional, Tuple

_LOOPBACK = ("127.0.0.1", "::1", "localhost")


@dataclass(frozen=True)
class AuthConfig:
    """The token and pinned certificate fingerprint from rhinomcp-auth.json."""

    token: str
    fingerprint: str  # "sha256:<hex>"


def load_auth_file(path: str) -> AuthConfig:
    """Parse and validate rhinomcp-auth.json. Raises ValueError on anything off."""
    with open(path, "r", encoding="utf-8") as f:
        data = json.load(f)

    version = data.get("version")
    if version != 1:
        raise ValueError(f"rhinomcp-auth.json: unsupported version {version!r} (expected 1)")

    token = data.get("token")
    if not isinstance(token, str) or not token:
        raise ValueError("rhinomcp-auth.json: missing or empty 'token'")

    fingerprint = data.get("fingerprint")
    if not isinstance(fingerprint, str) or not fingerprint.startswith("sha256:"):
        raise ValueError("rhinomcp-auth.json: missing or malformed 'fingerprint' (expected 'sha256:...')")

    return AuthConfig(token=token, fingerprint=fingerprint)


def fingerprint_matches(der_cert: bytes, pinned: str) -> bool:
    """True when SHA-256 of the DER cert equals the pinned fingerprint (case-insensitive)."""
    digest = "sha256:" + hashlib.sha256(der_cert).hexdigest()
    return hmac.compare_digest(digest.lower(), (pinned or "").lower())


def resolve_mode(env: Optional[Mapping[str, str]] = None) -> Tuple[str, Optional[AuthConfig]]:
    """('tls', AuthConfig) when RHINO_MCP_AUTH_FILE is set, else ('plain', None)."""
    env = os.environ if env is None else env
    path = env.get("RHINO_MCP_AUTH_FILE")
    if path:
        return ("tls", load_auth_file(path))
    return ("plain", None)


def remote_allowed(host: str, tls_mode: bool, allow_remote: bool) -> bool:
    """Loopback is always allowed; a non-loopback host needs TLS mode or the
    explicit RHINO_MCP_ALLOW_REMOTE acknowledgement."""
    if host in _LOOPBACK:
        return True
    return tls_mode or allow_remote
