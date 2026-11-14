import hashlib
import json

import pytest

from rhinomcp.auth import (
    load_auth_file,
    fingerprint_matches,
    resolve_mode,
    remote_allowed,
)


def _write(tmp_path, obj):
    p = tmp_path / "rhinomcp-auth.json"
    p.write_text(json.dumps(obj))
    return str(p)


def test_load_valid_file(tmp_path):
    p = _write(tmp_path, {"version": 1, "token": "abc", "fingerprint": "sha256:deadbeef"})
    cfg = load_auth_file(p)
    assert cfg.token == "abc"
    assert cfg.fingerprint == "sha256:deadbeef"


def test_load_rejects_wrong_version(tmp_path):
    p = _write(tmp_path, {"version": 2, "token": "abc", "fingerprint": "sha256:x"})
    with pytest.raises(ValueError):
        load_auth_file(p)


def test_load_rejects_missing_token(tmp_path):
    p = _write(tmp_path, {"version": 1, "fingerprint": "sha256:x"})
    with pytest.raises(ValueError):
        load_auth_file(p)


def test_load_rejects_bad_fingerprint(tmp_path):
    p = _write(tmp_path, {"version": 1, "token": "abc", "fingerprint": "deadbeef"})
    with pytest.raises(ValueError):
        load_auth_file(p)


def test_fingerprint_matches_true_false_and_case():
    der = bytes([1, 2, 3, 4])
    good = "sha256:" + hashlib.sha256(der).hexdigest()
    assert fingerprint_matches(der, good)
    assert fingerprint_matches(der, good.upper())  # case-insensitive
    assert not fingerprint_matches(der, "sha256:" + "00" * 32)


def test_resolve_mode_tls_iff_env(tmp_path):
    p = _write(tmp_path, {"version": 1, "token": "t", "fingerprint": "sha256:a"})
    mode, cfg = resolve_mode({"RHINO_MCP_AUTH_FILE": p})
    assert mode == "tls" and cfg.token == "t"
    mode, cfg = resolve_mode({})
    assert mode == "plain" and cfg is None


def test_remote_allowed_matrix():
    assert remote_allowed("127.0.0.1", False, False)
    assert remote_allowed("::1", False, False)
    assert remote_allowed("localhost", False, False)
    assert not remote_allowed("192.168.1.10", False, False)
    assert remote_allowed("192.168.1.10", True, False)   # tls satisfies the gate
    assert remote_allowed("192.168.1.10", False, True)   # allow_remote satisfies it
