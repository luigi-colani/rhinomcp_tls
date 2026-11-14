using System;
using System.Collections.Generic;

namespace RhinoMCPPlugin
{
    /// <summary>One usable IPv4 interface: adapter name and dotted address.</summary>
    public readonly record struct NicInfo(string Name, string Ip);

    /// <summary>A pickable bind target: the host to bind and its display label.</summary>
    public readonly record struct BindHostOption(string Host, string Label);

    /// <summary>
    /// Pure, Rhino-free decision logic for choosing the TCP bind interface:
    /// host precedence, the labeled option list for the picker, and a
    /// human-readable description for status output. No Rhino / Eto / OS
    /// dependencies, so it is unit-tested off-Rhino.
    /// </summary>
    public static class BindHost
    {
        public const string AllInterfaces = "0.0.0.0";
        public const string Loopback = "127.0.0.1";
        public const string AllInterfacesLabel = "Alle Interfaces (0.0.0.0)";
        public const string LoopbackLabel = "Nur dieser Rechner (127.0.0.1)";

        /// <summary>First non-blank (trimmed) candidate, else "0.0.0.0".</summary>
        public static string ResolveHost(params string[] candidates)
        {
            if (candidates != null)
            {
                foreach (var c in candidates)
                {
                    if (!string.IsNullOrWhiteSpace(c))
                        return c.Trim();
                }
            }
            return AllInterfaces;
        }

        /// <summary>
        /// Picker options: all-interfaces first, loopback second, then each
        /// NIC as "&lt;name&gt; — &lt;ip&gt;". If <paramref name="ensureHost"/> is
        /// non-blank and matches no entry, it is appended so it can still be
        /// preselected (e.g. a remembered host whose NIC is gone).
        /// </summary>
        public static IReadOnlyList<BindHostOption> BuildOptions(IEnumerable<NicInfo> nics, string ensureHost = null)
        {
            var options = new List<BindHostOption>
            {
                new BindHostOption(AllInterfaces, AllInterfacesLabel),
                new BindHostOption(Loopback, LoopbackLabel),
            };

            if (nics != null)
            {
                foreach (var nic in nics)
                {
                    if (string.IsNullOrWhiteSpace(nic.Ip))
                        continue;
                    options.Add(new BindHostOption(nic.Ip, $"{nic.Name} — {nic.Ip}"));
                }
            }

            if (!string.IsNullOrWhiteSpace(ensureHost))
            {
                var host = ensureHost.Trim();
                bool present = false;
                foreach (var o in options)
                {
                    if (string.Equals(o.Host, host, StringComparison.OrdinalIgnoreCase))
                    {
                        present = true;
                        break;
                    }
                }
                if (!present)
                    options.Add(new BindHostOption(host, host));
            }

            return options;
        }

        /// <summary>Human-readable description of a bound host for status output.</summary>
        public static string DescribeHost(string host, IEnumerable<NicInfo> nics)
        {
            if (string.IsNullOrWhiteSpace(host))
                return AllInterfaces;

            var h = host.Trim();
            if (h == AllInterfaces) return "alle Interfaces (0.0.0.0)";
            if (h == Loopback) return "nur dieser Rechner (127.0.0.1)";

            if (nics != null)
            {
                foreach (var nic in nics)
                {
                    if (string.Equals(nic.Ip, h, StringComparison.OrdinalIgnoreCase))
                        return $"{nic.Name} — {nic.Ip}";
                }
            }
            return h;
        }
    }
}
