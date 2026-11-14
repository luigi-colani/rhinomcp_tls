using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using System.ComponentModel;
using System.Threading.Tasks;

namespace RhinoMCPPlugin.Commands
{
    public class MCPStartCommand : Command
    {
        public MCPStartCommand()
        {
            // Rhino only creates one instance of each command class defined in a
            // plug-in, so it is safe to store a refence in a static property.
            Instance = this;
        }

        ///<summary>The only instance of this command.</summary>
        public static MCPStartCommand Instance { get; private set; }

        

        public override string EnglishName => "mcpstart";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // Plain "mcpstart" never prompts, so it keeps working from startup
            // scripts (/runscript="_mcpstart"). The dashed form asks for a port:
            //   _-mcpstart 2000      or      _-mcpstart _Port=2000 _Enter
            // 0 (the default) means RHINO_MCP_PORT, else the first free port
            // from 1999.
            int port = 0;
            if (mode == RunMode.Scripted)
            {
                // Scripted / startup use (dashed -mcpstart): ask for the port on
                // the command line, never pop a dialog, and resolve the bind host
                // silently inside StartServer (RHINOMCP_HOST, then remembered,
                // then 0.0.0.0).
                var portOption = new OptionInteger(0, 0, 65535);
                var go = new GetOption();
                go.SetCommandPrompt("RhinoMCP port (0 = automatic)");
                go.AcceptNothing(true);
                go.AcceptNumber(true, true);
                go.AddOptionInteger("Port", ref portOption);
                while (true)
                {
                    GetResult res = go.Get();
                    if (res == GetResult.Option)
                    {
                        continue;
                    }
                    if (res == GetResult.Number)
                    {
                        double number = go.Number();
                        if (number < 0 || number > 65535 || number != Math.Floor(number))
                        {
                            RhinoApp.WriteLine($"{number} is not a valid port.");
                            return Result.Failure;
                        }
                        port = (int)number;
                        break;
                    }
                    if (res == GetResult.Nothing)
                    {
                        port = portOption.CurrentValue;
                        break;
                    }
                    return Result.Cancel;
                }

                return RhinoMCPServerController.StartServer(port) ? Result.Success : Result.Failure;
            }

            // Interactive mcpstart: pop up an interface picker. The default
            // selection is the remembered choice, else RHINOMCP_HOST, else all
            // interfaces; the chosen host is remembered for next time.
            var nics = NetworkInterfaces.Ipv4();
            string def = BindHost.ResolveHost(
                BindHostSettings.GetRemembered(),
                Environment.GetEnvironmentVariable("RHINOMCP_HOST"));
            var options = BindHost.BuildOptions(nics, def);

            if (!InterfacePrompt.TryGetHost(def, options, out string host))
            {
                RhinoApp.WriteLine("mcpstart abgebrochen.");
                return Result.Cancel;
            }

            bool started = RhinoMCPServerController.StartServer(port, host);
            if (started)
                BindHostSettings.Remember(host);
            return started ? Result.Success : Result.Failure;
        }

    }
}
