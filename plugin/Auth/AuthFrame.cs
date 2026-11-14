using Newtonsoft.Json.Linq;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// The post-TLS authentication handshake frames. Pure JObject shaping so it
    /// is unit-tested; the socket wiring that uses it lives in RhinoMCPServer.
    /// </summary>
    public static class AuthFrame
    {
        /// <summary>True when <paramref name="o"/> is `{type:"auth", token:"..."}` with a non-empty token.</summary>
        public static bool IsAuthFrame(JObject o, out string token)
        {
            token = null;
            if (o == null) return false;
            if ((string)o["type"] != "auth") return false;
            token = (string)o["token"];
            return !string.IsNullOrEmpty(token);
        }

        /// <summary>`{type:"auth_result", ok:<ok>[, message:<message>]}`.</summary>
        public static JObject Result(bool ok, string message = null)
        {
            var o = new JObject { ["type"] = "auth_result", ["ok"] = ok };
            if (!ok && message != null) o["message"] = message;
            return o;
        }
    }
}
