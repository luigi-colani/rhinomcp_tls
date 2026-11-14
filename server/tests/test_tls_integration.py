"""TLS + token auth integration tests for the bridge, against a mock plugin.

The mock is a tiny framed TCP server (optionally TLS) generated with a
self-signed certificate, so these exercise the real connect() path: the TLS
wrap, fingerprint pinning, the auth frame, and the fatal-on-reject behavior.
"""

import datetime
import hashlib
import json
import socket
import ssl
import threading

import pytest

import rhinomcp.server as srv
from rhinomcp.auth import AuthConfig
from rhinomcp.server import RhinoAuthError, TransientRhinoConnectionError

FRAME = 4


def _write_frame(sock, obj):
    data = json.dumps(obj).encode("utf-8")
    sock.sendall(len(data).to_bytes(FRAME, "big") + data)


def _read_frame(sock):
    header = b""
    while len(header) < FRAME:
        header += sock.recv(FRAME - len(header))
    length = int.from_bytes(header, "big")
    payload = b""
    while len(payload) < length:
        payload += sock.recv(length - len(payload))
    return json.loads(payload.decode("utf-8"))


def _make_cert(tmp_path):
    from cryptography import x509
    from cryptography.x509.oid import NameOID
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import ec

    key = ec.generate_private_key(ec.SECP256R1())
    name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "RhinoMCP-Test")])
    now = datetime.datetime.now(datetime.timezone.utc)
    cert = (
        x509.CertificateBuilder()
        .subject_name(name)
        .issuer_name(name)
        .public_key(key.public_key())
        .serial_number(x509.random_serial_number())
        .not_valid_before(now - datetime.timedelta(days=1))
        .not_valid_after(now + datetime.timedelta(days=3650))
        .sign(key, hashes.SHA256())
    )
    cert_pem = tmp_path / "cert.pem"
    key_pem = tmp_path / "key.pem"
    cert_pem.write_bytes(cert.public_bytes(serialization.Encoding.PEM))
    key_pem.write_bytes(
        key.private_bytes(
            serialization.Encoding.PEM,
            serialization.PrivateFormat.TraditionalOpenSSL,
            serialization.NoEncryption(),
        )
    )
    der = cert.public_bytes(serialization.Encoding.DER)
    fingerprint = "sha256:" + hashlib.sha256(der).hexdigest()
    return str(cert_pem), str(key_pem), fingerprint


class MockPlugin:
    """One-shot framed server. use_tls wraps in TLS; reply_ok/token drive auth."""

    def __init__(self, cert_pem=None, key_pem=None, use_tls=True, token="good", reply_ok=True):
        self.cert_pem = cert_pem
        self.key_pem = key_pem
        self.use_tls = use_tls
        self.token = token
        self.reply_ok = reply_ok
        self.first_frame = None  # what the client sent first (auth frame, or a command)
        self._srv = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self._srv.bind(("127.0.0.1", 0))
        self._srv.listen(1)
        self.port = self._srv.getsockname()[1]
        self._thread = threading.Thread(target=self._serve, daemon=True)
        self._thread.start()

    def _serve(self):
        try:
            raw, _ = self._srv.accept()
        except OSError:
            return
        conn = raw
        if self.use_tls:
            ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
            ctx.load_cert_chain(self.cert_pem, self.key_pem)
            try:
                conn = ctx.wrap_socket(raw, server_side=True)
            except Exception:
                raw.close()
                return
        try:
            msg = _read_frame(conn)
            self.first_frame = msg
            if msg.get("type") == "auth":
                ok = self.reply_ok and msg.get("token") == self.token
                reply = {"type": "auth_result", "ok": ok}
                if not ok:
                    reply["message"] = "bad token"
                _write_frame(conn, reply)
                if not ok:
                    return
                cmd = _read_frame(conn)
                _write_frame(conn, {"status": "success", "result": {"echo": cmd.get("type")}})
            else:
                # Plaintext path: first frame is a command, not an auth frame.
                _write_frame(conn, {"status": "success", "result": {"echo": msg.get("type")}})
        except Exception:
            pass
        finally:
            try:
                conn.close()
            except Exception:
                pass

    def stop(self):
        try:
            self._srv.close()
        except Exception:
            pass


def _tls_mode(monkeypatch, token, fingerprint):
    monkeypatch.setattr(srv, "RHINO_TLS", True)
    monkeypatch.setattr(srv, "RHINO_AUTH", AuthConfig(token=token, fingerprint=fingerprint))


def test_happy_path_tls_auth(monkeypatch, tmp_path):
    cert, key, fp = _make_cert(tmp_path)
    mock = MockPlugin(cert, key, use_tls=True, token="good", reply_ok=True)
    _tls_mode(monkeypatch, token="good", fingerprint=fp)
    conn = srv.RhinoConnection(host="127.0.0.1", port=mock.port)
    try:
        assert conn.connect() is True
        assert conn.sock is not None
        assert mock.first_frame == {"type": "auth", "token": "good"}
    finally:
        conn.disconnect()
        mock.stop()


def test_fingerprint_mismatch_aborts(monkeypatch, tmp_path):
    cert, key, _fp = _make_cert(tmp_path)
    mock = MockPlugin(cert, key, use_tls=True, token="good", reply_ok=True)
    _tls_mode(monkeypatch, token="good", fingerprint="sha256:" + "00" * 32)
    conn = srv.RhinoConnection(host="127.0.0.1", port=mock.port)
    try:
        with pytest.raises(RhinoAuthError):
            conn.connect()
        assert conn.sock is None
    finally:
        mock.stop()


def test_rejected_token_is_fatal_not_transient(monkeypatch, tmp_path):
    cert, key, fp = _make_cert(tmp_path)
    mock = MockPlugin(cert, key, use_tls=True, token="good", reply_ok=False)
    _tls_mode(monkeypatch, token="good", fingerprint=fp)
    conn = srv.RhinoConnection(host="127.0.0.1", port=mock.port)
    try:
        with pytest.raises(RhinoAuthError) as exc:
            conn.connect()
        # Must NOT be a transient error, or the retry loop would reconnect forever.
        assert not isinstance(exc.value, TransientRhinoConnectionError)
        assert conn.sock is None
    finally:
        mock.stop()


def test_no_token_sent_in_plaintext_mode(monkeypatch, tmp_path):
    mock = MockPlugin(use_tls=False)
    monkeypatch.setattr(srv, "RHINO_TLS", False)
    monkeypatch.setattr(srv, "RHINO_AUTH", None)
    conn = srv.RhinoConnection(host="127.0.0.1", port=mock.port)
    try:
        # _send_command_once unwraps to the "result" payload.
        resp = conn._send_command_once("ping", {})
        assert resp == {"echo": "ping"}
        # The first thing the client sent must be the command, never an auth frame.
        assert mock.first_frame.get("type") == "ping"
        assert "token" not in mock.first_frame
    finally:
        conn.disconnect()
        mock.stop()
