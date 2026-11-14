using System;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using RootPlugin = RhinoMCPPlugin.RhinoMCPPlugin;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// Rhino-coupled auth state: the TLS toggle and token live in the plugin's
    /// per-user settings; the certificate lives as a PKCS#12 under the RhinoMCP
    /// app-data dir. Generate/rotate/clear, export, and the fail-closed start
    /// gate. Pure parts delegate to <see cref="AuthExport"/>.
    /// </summary>
    public static class AuthState
    {
        private const string TlsEnabledKey = "TlsEnabled";
        private const string TokenKey = "AuthToken";

        public static string AuthDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RhinoMCP", "auth");

        public static string CertPath => Path.Combine(AuthDir, "server.pfx");

        private static Rhino.PersistentSettings Settings => RootPlugin.Instance?.Settings;

        public static bool TlsEnabled
        {
            get { var s = Settings; return s != null && s.GetBool(TlsEnabledKey, false); }
            set { Settings?.SetBool(TlsEnabledKey, value); }
        }

        private static string Token
        {
            get { return Settings?.GetString(TokenKey, null); }
            set { Settings?.SetString(TokenKey, value); }
        }

        public static bool HasMaterial()
            => !string.IsNullOrEmpty(Token) && File.Exists(CertPath);

        /// <summary>The current token, for the handshake validator (null if none).</summary>
        public static string CurrentToken => Token;

        /// <summary>New token + new self-signed cert, persisted. Returns the values to show.</summary>
        public static (string token, string fingerprint) GenerateOrRotate()
        {
            using var cert = TlsCertificate.Generate();
            TlsCertificate.Save(cert, CertPath);
            var token = TokenUtil.NewToken();
            Token = token;
            return (token, TokenUtil.Sha256Fingerprint(cert.RawData));
        }

        /// <summary>SHA-256 fingerprint of the stored cert, or null if none.</summary>
        public static string Fingerprint()
        {
            if (!File.Exists(CertPath)) return null;
            using var cert = TlsCertificate.Load(CertPath);
            return TokenUtil.Sha256Fingerprint(cert.RawData);
        }

        /// <summary>Delete the cert and token, and turn TLS off (no "on without material").</summary>
        public static void Clear()
        {
            try { if (File.Exists(CertPath)) File.Delete(CertPath); } catch { /* best effort */ }
            Token = null;
            TlsEnabled = false;
        }

        /// <summary>Write rhinomcp-auth.json into <paramref name="directory"/>; returns its path.</summary>
        public static string ExportTo(string directory)
        {
            var token = Token;
            var fp = Fingerprint();
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(fp))
                throw new InvalidOperationException("No auth material to export. Generate it first in mcpsetup.");
            return AuthExport.Write(directory, token, fp);
        }

        /// <summary>Null when OK to start; an error when TLS is on without material.</summary>
        public static string ValidateForStart() => AuthExport.ValidateForStart(TlsEnabled, HasMaterial());

        /// <summary>The server certificate for the TLS listener.</summary>
        public static X509Certificate2 LoadCertificate() => TlsCertificate.Load(CertPath);
    }
}
