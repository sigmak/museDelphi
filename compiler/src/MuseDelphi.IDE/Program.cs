using System;
using System.Windows.Forms;
using MuseDelphi.IDE.Core;

namespace MuseDelphi.IDE
{
    /// <summary>
    /// Minimal IDE shell: open a .dpr path, show its units and the
    /// musedelphic build command. Editor/designer integration is
    /// roadmap stage 4.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            var form = new Form();
            form.Text = "museDelphi IDE (skeleton)";
            form.Width = 900;
            form.Height = 600;

            var pathBox = new TextBox();
            pathBox.Dock = DockStyle.Top;
            pathBox.Text = args.Length > 0 ? args[0] : "";

            var output = new TextBox();
            output.Dock = DockStyle.Fill;
            output.Multiline = true;
            output.ReadOnly = true;
            output.ScrollBars = ScrollBars.Vertical;
            output.Text = "Enter a .dpr path above and press Enter.";

            pathBox.KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode != Keys.Enter) return;
                e.SuppressKeyPress = true;
                try
                {
                    ProjectModel project = ProjectModel.Open(pathBox.Text.Trim());
                    var lines = new System.Collections.Generic.List<string>();
                    lines.Add("Project: " + project.Name);
                    lines.Add("Console: " + project.Dpr.IsConsole);
                    lines.Add("Units:");
                    foreach (string unit in project.UnitFiles())
                        lines.Add("  " + unit);
                    lines.Add("");
                    lines.Add("Build command:");
                    lines.Add(BuildCommandBuilder.BuildCommand(
                        "musedelphic", project.ProjectPath, "out"));
                    output.Text = string.Join("\r\n", lines);
                }
                catch (Exception ex)
                {
                    output.Text = "error: " + ex.Message;
                }
            };

            form.Controls.Add(output);
            form.Controls.Add(pathBox);
            Application.Run(form);
        }
    }
}
