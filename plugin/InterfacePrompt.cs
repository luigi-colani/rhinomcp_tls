using System.Collections.Generic;
using Eto.Drawing;
using Eto.Forms;

namespace RhinoMCPPlugin
{
    /// <summary>
    /// Small Eto dialog shown at interactive mcpstart to choose which network
    /// interface the TCP listener binds to. Returns false if the user cancels.
    /// </summary>
    public static class InterfacePrompt
    {
        public static bool TryGetHost(string defaultHost, IReadOnlyList<BindHostOption> options, out string chosenHost)
        {
            var T = RhinoUiLanguage.Strings();
            chosenHost = defaultHost;

            var dropDown = new DropDown { Width = 300 };
            int selected = 0;
            for (int i = 0; i < options.Count; i++)
            {
                dropDown.Items.Add(options[i].Label);
                if (options[i].Host == defaultHost)
                    selected = i;
            }
            if (options.Count > 0)
                dropDown.SelectedIndex = selected;

            var dialog = new Dialog<bool>
            {
                Title = T.InterfaceTitle,
                Padding = new Padding(14),
                Resizable = false,
            };

            var ok = new Button { Text = T.Ok };
            var cancel = new Button { Text = T.Cancel };
            dialog.DefaultButton = ok;
            dialog.AbortButton = cancel;
            ok.Click += (s, e) => dialog.Close(true);
            cancel.Click += (s, e) => dialog.Close(false);

            var layout = new DynamicLayout { Spacing = new Size(8, 10) };
            layout.AddRow(new Label { Text = T.InterfaceLabel });
            layout.AddRow(dropDown);
            layout.AddRow(new TableLayout(new TableRow(null, cancel, ok)));
            dialog.Content = layout;

            bool confirmed = dialog.ShowModal();
            if (confirmed && dropDown.SelectedIndex >= 0 && dropDown.SelectedIndex < options.Count)
            {
                chosenHost = options[dropDown.SelectedIndex].Host;
                return true;
            }
            return false;
        }
    }
}
