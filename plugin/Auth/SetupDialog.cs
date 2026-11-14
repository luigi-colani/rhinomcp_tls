using System;
using Eto.Drawing;
using Eto.Forms;
using Rhino;

namespace RhinoMCPPlugin.Auth
{
    /// <summary>
    /// The mcpsetup popup: toggle TLS, generate/rotate the token + certificate,
    /// export the auth file for the server, and clear. Values are read-only and
    /// selectable (copy with Ctrl+C).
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
                Text = "TLS aktivieren (verschlüsselt + Token-Auth, für alle Verbindungen)",
                Checked = AuthState.TlsEnabled,
            };
            var fingerprintBox = new TextBox { ReadOnly = true, Width = 440 };
            var tokenBox = new TextBox { ReadOnly = true, Width = 440 };

            var generateBtn = new Button { Text = "Generieren / Rotieren" };
            var exportBtn = new Button { Text = "Exportieren…" };
            var clearBtn = new Button { Text = "Löschen" };
            var closeBtn = new Button { Text = "Schließen" };

            void Refresh()
            {
                fingerprintBox.Text = AuthState.Fingerprint() ?? "(kein Zertifikat)";
                tokenBox.Text = AuthState.CurrentToken ?? "(kein Token)";
                tlsCheck.Checked = AuthState.TlsEnabled;
            }

            tlsCheck.CheckedChanged += (s, e) => AuthState.TlsEnabled = tlsCheck.Checked == true;

            generateBtn.Click += (s, e) =>
            {
                AuthState.GenerateOrRotate();
                Refresh();
                RhinoApp.WriteLine("RhinoMCP: new token + certificate generated. Export, copy to the server, then restart the bridge.");
            };

            exportBtn.Click += (s, e) =>
            {
                var fd = new SelectFolderDialog { Title = "Zielverzeichnis für rhinomcp-auth.json" };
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
                RhinoApp.WriteLine("RhinoMCP: token + certificate cleared; TLS disabled.");
            };

            closeBtn.Click += (s, e) => dialog.Close();
            dialog.DefaultButton = closeBtn;
            dialog.AbortButton = closeBtn;

            Refresh();

            var layout = new DynamicLayout { Spacing = new Size(8, 8) };
            layout.AddRow(tlsCheck);
            layout.AddRow(new Label { Text = "Fingerprint (auf den Server exportieren):" });
            layout.AddRow(fingerprintBox);
            layout.AddRow(new Label { Text = "Token:" });
            layout.AddRow(tokenBox);
            layout.AddRow(new TableLayout(new TableRow(generateBtn, exportBtn, clearBtn, null)));
            layout.AddRow(new Label
            {
                Text = "Rotation/Umschalten greift beim nächsten mcpstart; danach die Bridge neu starten.",
            });
            layout.AddRow(new TableLayout(new TableRow(null, closeBtn)));
            dialog.Content = layout;

            dialog.ShowModal();
        }
    }
}
