using System;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// The mcpsetup popup: toggle TLS, generate/rotate the token + certificate,
    /// export the auth file for the server, and clear. Values are read-only and
    /// selectable (copy with Ctrl+C). Changes apply immediately: a running server
    /// is restarted so the new authentication settings take effect at once.
    /// </summary>
    public static class SetupDialog
    {
        public static void Show()
        {
            var dialog = new Dialog
            {
                Title = "RhinoMCP — Authentication",
                Padding = new Padding(14),
                Resizable = false,
                MinimumSize = new Size(480, 0),
            };

            var tlsCheck = new CheckBox
            {
                Text = "Enable TLS (encrypted + token auth, for all connections)",
                Checked = AuthState.TlsEnabled,
            };
            var fingerprintBox = new TextBox { ReadOnly = true, Width = 440 };
            var tokenBox = new TextBox { ReadOnly = true, Width = 440 };

            var generateBtn = new Button { Text = "Generate token" };
            var exportBtn = new Button { Text = "Export…" };
            var clearBtn = new Button { Text = "Clear" };
            var closeBtn = new Button { Text = "Close" };

            void Refresh()
            {
                fingerprintBox.Text = AuthState.Fingerprint() ?? "(no certificate)";
                tokenBox.Text = AuthState.CurrentToken ?? "(no token)";
                tlsCheck.Checked = AuthState.TlsEnabled;
            }

            // Restart a running server so the current auth settings take effect now.
            // If TLS is on but nothing has been generated yet, the start gate would
            // refuse — leave the server as it is and say so instead of stopping it.
            bool pendingRestart = false;
            void ApplyRestart()
            {
                pendingRestart = false;
                if (!RhinoMCPServerController.IsServerRunning())
                    return;
                if (AuthState.TlsEnabled && !AuthState.HasMaterial())
                {
                    RhinoApp.WriteLine("RhinoMCP: TLS is on but no token/certificate exists yet — generate one; the server was left running unchanged.");
                    return;
                }
                if (RhinoMCPServerController.RestartIfRunning())
                    RhinoApp.WriteLine("RhinoMCP: server restarted to apply the authentication change.");
            }

            tlsCheck.CheckedChanged += (s, e) =>
            {
                AuthState.TlsEnabled = tlsCheck.Checked == true;
                ApplyRestart();
            };

            generateBtn.Click += (s, e) =>
            {
                AuthState.GenerateOrRotate();
                Refresh();
                pendingRestart = true;
                RhinoApp.WriteLine("RhinoMCP: new token + certificate generated. Export, copy to the server, then restart the bridge.");
            };

            exportBtn.Click += (s, e) =>
            {
                var fd = new SelectFolderDialog { Title = "Destination folder for rhinomcp-auth.json" };
                if (fd.ShowDialog(dialog) == DialogResult.Ok)
                {
                    try
                    {
                        var path = AuthState.ExportTo(fd.Directory);
                        RhinoApp.WriteLine($"RhinoMCP: exported {path} — copy it to the server (set RHINO_MCP_AUTH_FILE), then restart the bridge.");
                    }
                    catch (Exception ex)
                    {
                        RhinoApp.WriteLine($"RhinoMCP export failed: {ex.Message}");
                    }
                }
            };

            clearBtn.Click += (s, e) =>
            {
                AuthState.Clear();
                Refresh();
                pendingRestart = true;
                RhinoApp.WriteLine("RhinoMCP: token + certificate cleared; TLS disabled.");
            };

            closeBtn.Click += (s, e) => dialog.Close();
            dialog.DefaultButton = closeBtn;
            dialog.AbortButton = closeBtn;
            // Apply a rotation/clear done while the dialog was open when it closes.
            dialog.Closed += (s, e) => { if (pendingRestart) ApplyRestart(); };

            Refresh();

            var layout = new DynamicLayout { Spacing = new Size(8, 8) };
            layout.AddRow(tlsCheck);
            layout.AddRow(new Label { Text = "Fingerprint (export to the server):" });
            layout.AddRow(fingerprintBox);
            layout.AddRow(new Label { Text = "Token:" });
            layout.AddRow(tokenBox);
            layout.AddRow(new TableLayout(new TableRow(generateBtn, exportBtn, clearBtn, null))
            {
                Spacing = new Size(8, 0),
            });
            layout.AddRow(new Label
            {
                Text = "Changes apply immediately — the server restarts automatically. Then copy rhinomcp-auth.json to the server and restart the bridge.",
            });
            layout.AddRow(new TableLayout(new TableRow(null, closeBtn)));
            dialog.Content = layout;

            dialog.ShowModal();
        }
    }
}
