namespace RhinoMCPPlugin
{
    /// <summary>
    /// Persists the last interface chosen in the mcpstart picker, in the
    /// plugin's per-user settings (survives Rhino restarts). Only the picker
    /// writes it; scripted starts read it as a fallback.
    /// </summary>
    public static class BindHostSettings
    {
        private const string Key = "LastBindHost";

        /// <summary>The remembered host, or null if none / settings unavailable.</summary>
        public static string GetRemembered()
        {
            var settings = RhinoMCPPlugin.Instance?.Settings;
            return settings == null ? null : settings.GetString(Key, null);
        }

        public static void Remember(string host)
        {
            RhinoMCPPlugin.Instance?.Settings?.SetString(Key, host);
        }
    }
}
