using Rhino;
using Rhino.Commands;
using RhinoMCPPlugin.Auth;

namespace RhinoMCPPlugin.Commands
{
    public class MCPSetupCommand : Command
    {
        public MCPSetupCommand()
        {
            Instance = this;
        }

        public static MCPSetupCommand Instance { get; private set; }

        public override string EnglishName => "mcpsetup";

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            // Interactive-only: the popup manages the token + certificate. In
            // scripted mode there is nothing to do.
            if (mode == RunMode.Scripted)
            {
                RhinoApp.WriteLine("mcpsetup opens an interactive dialog; run it without the dash.");
                return Result.Nothing;
            }

            SetupDialog.Show();
            return Result.Success;
        }
    }
}
