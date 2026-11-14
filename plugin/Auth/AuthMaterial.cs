using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// The exported authentication material (`rhinomcp-auth.json`): the shared
    /// token and the pinned certificate fingerprint. Pure and Rhino-free.
    /// </summary>
    public sealed record AuthMaterial(int Version, string Token, string Fingerprint)
    {
        public const int CurrentVersion = 1;

        public static AuthMaterial Current(string token, string fingerprint)
            => new AuthMaterial(CurrentVersion, token, fingerprint);

        public string ToJson()
        {
            var o = new JObject
            {
                ["version"] = Version,
                ["token"] = Token,
                ["fingerprint"] = Fingerprint,
            };
            return o.ToString(Formatting.Indented);
        }

        public static AuthMaterial FromJson(string json)
        {
            var o = JObject.Parse(json);
            int? version = o["version"]?.ToObject<int>();
            if (version == null)
                throw new FormatException("auth material: missing 'version'");
            if (version != CurrentVersion)
                throw new FormatException(
                    $"auth material: unsupported version {version} (expected {CurrentVersion})");

            string token = (string)o["token"];
            string fingerprint = (string)o["fingerprint"];
            if (string.IsNullOrWhiteSpace(token))
                throw new FormatException("auth material: missing 'token'");
            if (string.IsNullOrWhiteSpace(fingerprint))
                throw new FormatException("auth material: missing 'fingerprint'");

            return new AuthMaterial(version.Value, token, fingerprint);
        }
    }
}
