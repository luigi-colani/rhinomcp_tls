using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading.Tasks;
using Rhino;
using RhinoMCPPlugin.Auth;

namespace RhinoMCPPlugin
{
    class RhinoMCPServerController
    {
        // Without an explicit port, mcpstart takes the first free port in
        // DefaultPort .. DefaultPort + AutoPortCount - 1 (1999-2008), so several
        // Rhino instances can each run a server. The first one still gets 1999,
        // which is what an MCP client without RHINO_MCP_PORT talks to.
        public const int DefaultPort = 1999;
        public const int AutoPortCount = 10;
        // Same variable the Python MCP server reads, so one value can drive both
        // sides when Rhino is launched from a script.
        public const string PortEnvironmentVariable = "RHINO_MCP_PORT";

        private static RhinoMCPServer server;

        /// <summary>How the port of the running server was chosen, for mcpstatus.</summary>
        public static string PortSource { get; private set; }

        public static RhinoMCPServer Server => IsServerRunning() ? server : null;

        /// <param name="requestedPort">Port from the command line, or 0 to use
        /// RHINO_MCP_PORT, or failing that the first free automatic port.</param>
        /// <param name="host">Bind interface. Null (scripted path) resolves to
        /// RHINOMCP_HOST, then the remembered picker choice, then all interfaces
        /// (0.0.0.0). The interactive picker passes an explicit host.</param>
        public static bool StartServer(int requestedPort = 0, string host = null)
        {
            if (IsServerRunning())
            {
                RhinoApp.WriteLine($"RhinoMCP server is already running on {server.Host}:{server.Port}. Run mcpstop first to change port.");
                return true;
            }

            // Fail-closed: TLS enabled but no cert/token must never fall back to
            // plaintext. Refuse to start and say why.
            string gate = AuthState.ValidateForStart();
            if (gate != null)
            {
                RhinoApp.WriteLine($"RhinoMCP server not started: {gate}");
                return false;
            }

            X509Certificate2 tlsCert = null;
            string expectedToken = null;
            if (AuthState.TlsEnabled)
            {
                tlsCert = AuthState.LoadCertificate();
                expectedToken = AuthState.CurrentToken;
            }

            string effectiveHost = host ?? BindHost.ResolveHost(
                Environment.GetEnvironmentVariable("RHINOMCP_HOST"),
                BindHostSettings.GetRemembered());

            int[] candidates;
            string source;
            if (requestedPort > 0)
            {
                candidates = new[] { requestedPort };
                source = "Port option";
            }
            else if (TryGetEnvironmentPort(out int environmentPort))
            {
                candidates = new[] { environmentPort };
                source = PortEnvironmentVariable;
            }
            else
            {
                candidates = Enumerable.Range(DefaultPort, AutoPortCount).ToArray();
                source = "automatic";
            }

            var busy = new List<int>();
            foreach (int port in candidates)
            {
                var candidate = new RhinoMCPServer(effectiveHost, port, tlsCert, expectedToken);
                switch (candidate.Start(out string error))
                {
                    case RhinoMCPServer.StartResult.Started:
                        server = candidate;
                        PortSource = source;
                        WindowTitleTag.Show($"MCP:{port}");
                        InstanceStatusFile.Start();
                        StatusTray.Launch(showWindow: false);
                        RhinoApp.WriteLine($"RhinoMCP server started on {effectiveHost}:{port} ({source}).");
                        if (!candidate.Tls)
                            RhinoApp.WriteLine("  ⚠ Unencrypted: no TLS, no authentication. Run mcpsetup to enable TLS before exposing beyond localhost.");
                        if (port != DefaultPort)
                        {
                            RhinoApp.WriteLine($"MCP clients must set {PortEnvironmentVariable}={port} to talk to this Rhino.");
                        }
                        return true;

                    case RhinoMCPServer.StartResult.PortUnavailable when candidates.Length > 1:
                        busy.Add(port);
                        continue;

                    case RhinoMCPServer.StartResult.PortUnavailable:
                        RhinoApp.WriteLine($"RhinoMCP server not started: port {port} ({source}) is already in use, probably by another Rhino. " +
                                           $"Run mcpstatus there, or choose another port with: -mcpstart Port=<n>");
                        return false;

                    default:
                        RhinoApp.WriteLine($"RhinoMCP server not started on {effectiveHost}:{port}: {error}");
                        return false;
                }
            }

            RhinoApp.WriteLine($"RhinoMCP server not started: ports {busy.First()}-{busy.Last()} are all in use. " +
                               $"Stop a server with mcpstop in another Rhino, or choose a port with: -mcpstart Port=<n>");
            return false;
        }

        /// <summary>If a server is running, stop it and start it again on the same
        /// host and port, so an authentication change made in mcpsetup (TLS toggled,
        /// token rotated or cleared) takes effect without a manual mcpstart. Returns
        /// true when a running server was restarted and came back up.</summary>
        public static bool RestartIfRunning()
        {
            if (!IsServerRunning())
                return false;
            string host = server.Host;
            int port = server.Port;
            StopServer();
            return StartServer(port, host);
        }

        public static void StopServer()
        {
            if (server == null)
            {
                RhinoApp.WriteLine("RhinoMCP server is not running.");
                return;
            }

            int port = server.Port;
            server.Stop();
            server = null;
            PortSource = null;
            WindowTitleTag.Clear();
            InstanceStatusFile.Stop();
            RhinoApp.WriteLine($"RhinoMCP server on port {port} stopped.");
        }

        public static bool IsServerRunning()
        {
            // Used by mcpversion / status — must reflect actual state, not just
            // whether the controller has ever started a server. A Stop() leaves
            // server null, but a server that failed mid-start may have running=false
            // while server is non-null.
            return server != null && server.IsRunning();
        }

        private static bool TryGetEnvironmentPort(out int port)
        {
            port = 0;
            string value = Environment.GetEnvironmentVariable(PortEnvironmentVariable);
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }
            if (int.TryParse(value.Trim(), out port) && port > 0 && port <= 65535)
            {
                return true;
            }
            RhinoApp.WriteLine($"Ignoring {PortEnvironmentVariable}={value}: not a port number.");
            return false;
        }
    }
}
