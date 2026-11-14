using System.IO;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// Pure, Rhino-free parts of auth state: writing the export file and the
    /// fail-closed start gate. Kept separate from <see cref="AuthState"/> so it
    /// is unit-tested off-Rhino.
    /// </summary>
    public static class AuthExport
    {
        public const string FileName = "rhinomcp-auth.json";

        /// <summary>Write `rhinomcp-auth.json` into <paramref name="directory"/>; returns its path.</summary>
        public static string Write(string directory, string token, string fingerprint)
        {
            Directory.CreateDirectory(directory);
            var path = Path.Combine(directory, FileName);
            File.WriteAllText(path, AuthMaterial.Current(token, fingerprint).ToJson());
            return path;
        }

        /// <summary>Null when OK to start; an error message when TLS is on without material (fail-closed).</summary>
        public static string ValidateForStart(bool tlsEnabled, bool hasMaterial)
        {
            if (tlsEnabled && !hasMaterial)
                return "TLS is enabled but no certificate/token exists. Run mcpsetup to generate and export, or disable TLS.";
            return null;
        }
    }
}
