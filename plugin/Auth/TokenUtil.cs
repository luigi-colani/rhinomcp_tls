using System;
using System.Security.Cryptography;
using System.Text;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// Pure, Rhino-free crypto helpers: token generation, constant-time token
    /// comparison, and the SHA-256 certificate fingerprint used for pinning.
    /// </summary>
    public static class TokenUtil
    {
        /// <summary>A 256-bit random token as 64 lowercase hex chars.</summary>
        public static string NewToken()
        {
            byte[] bytes = new byte[32];
            RandomNumberGenerator.Fill(bytes);
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        /// <summary>Length-safe, constant-time string comparison (UTF-8 bytes).</summary>
        public static bool ConstantTimeEquals(string a, string b)
        {
            if (a == null || b == null) return false;
            byte[] ba = Encoding.UTF8.GetBytes(a);
            byte[] bb = Encoding.UTF8.GetBytes(b);
            return CryptographicOperations.FixedTimeEquals(ba, bb);
        }

        /// <summary>`"sha256:" + hex(SHA-256(der))`, lowercase.</summary>
        public static string Sha256Fingerprint(byte[] derCert)
        {
            byte[] hash = SHA256.HashData(derCert);
            return "sha256:" + Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}
