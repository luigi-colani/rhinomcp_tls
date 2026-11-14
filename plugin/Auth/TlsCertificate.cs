using System;
using System.IO;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Security.Principal;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// Self-signed TLS certificate generation and owner-only key storage for
    /// the plugin's TLS listener. The certificate is pinned by the client via
    /// its SHA-256 fingerprint (see <see cref="TokenUtil.Sha256Fingerprint"/>),
    /// so no CA or hostname validation is involved.
    /// </summary>
    public static class TlsCertificate
    {
        /// <summary>A fresh self-signed ECDSA P-256 cert, CN=RhinoMCP, 10 years.</summary>
        public static X509Certificate2 Generate()
        {
            using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var req = new CertificateRequest("CN=RhinoMCP", ecdsa, HashAlgorithmName.SHA256);
            req.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            req.CertificateExtensions.Add(new X509KeyUsageExtension(
                X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
            var now = DateTimeOffset.UtcNow;
            return req.CreateSelfSigned(now.AddDays(-1), now.AddYears(10));
        }

        /// <summary>Persist cert+key as PKCS#12 with owner-only permissions.</summary>
        public static void Save(X509Certificate2 cert, string pfxPath)
        {
            WriteOwnerOnly(pfxPath, cert.Export(X509ContentType.Pkcs12));
        }

        /// <summary>
        /// Write <paramref name="bytes"/> to <paramref name="path"/> readable only
        /// by the owning OS user (Unix mode 600; Windows ACL with inheritance
        /// broken and only the current user granted). Used for both the private
        /// key and the auth token, so the credential gets the same at-rest
        /// protection as the key.
        /// </summary>
        public static void WriteOwnerOnly(string path, byte[] bytes)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllBytes(path, bytes);

            if (OperatingSystem.IsWindows())
                RestrictWindows(path);
            else
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }

        /// <summary>Load a cert+key previously written by <see cref="Save"/>.</summary>
        public static X509Certificate2 Load(string pfxPath)
        {
            byte[] pfx = File.ReadAllBytes(pfxPath);
            // Ephemeral: the private key lives in memory for the lifetime of the
            // returned cert, never persisted to the OS key store. Works with
            // SslStream server auth on modern .NET and avoids store pollution.
            return new X509Certificate2(pfx, (string)null, X509KeyStorageFlags.EphemeralKeySet);
        }

        [SupportedOSPlatform("windows")]
        private static void RestrictWindows(string path)
        {
            var sec = new FileSecurity();
            // Break inheritance and drop inherited rules, then grant only the
            // current user — no Everyone/Users entries survive.
            sec.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            var user = WindowsIdentity.GetCurrent().User;
            sec.AddAccessRule(new FileSystemAccessRule(
                user, FileSystemRights.FullControl, AccessControlType.Allow));
            new FileInfo(path).SetAccessControl(sec);
        }
    }
}
