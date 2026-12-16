using System;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;
using MuseDelphi.Designer.UI;

namespace MuseDelphi.Designer
{
    /// <summary>
    /// Minimal designer shell: palette + inspector over an empty form
    /// model. The design canvas is future work (roadmap stage 3).
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            DesignerSession session;
            if (args.Length > 0 && System.IO.File.Exists(args[0]))
            {
                session = DesignerSession.Open(
                    MuseDelphi.Compiler.Core.SourceText.ReadFile(args[0]));
            }
            else
            {
                session = DesignerSession.Open(
                    "object Form1: TForm1\r\n" +
                    "  Caption = 'Form1'\r\n" +
                    "  Width = 400\r\n" +
                    "  Height = 300\r\n" +
                    "end\r\n");
            }

            var form = new Form();
            form.Text = "museDelphi Designer (skeleton)";
            form.Width = 900;
            form.Height = 600;

            var palette = new ComponentPalette();
            palette.Dock = DockStyle.Left;
            palette.Width = 200;

            var inspector = new ObjectInspector();
            inspector.Dock = DockStyle.Right;
            inspector.Width = 280;
            inspector.ShowNode(session.Selected);

            var canvas = new Label();
            canvas.Dock = DockStyle.Fill;
            canvas.TextAlign = System.Drawing.ContentAlignment.MiddleCenter;
            canvas.Text = "Design canvas is not implemented yet.\r\n" +
                "Double-click a palette item to add it to the DFM model.";

            palette.ControlChosen += delegate(object sender, string className)
            {
                session.AddControl(className);
                inspector.ShowNode(session.Selected);
                canvas.Text = "Added " + session.Selected.Name +
                    " (" + className + ") to " + session.Root.Name;
            };

            form.Controls.Add(canvas);
            form.Controls.Add(inspector);
            form.Controls.Add(palette);
            Application.Run(form);
        }
    }
}
