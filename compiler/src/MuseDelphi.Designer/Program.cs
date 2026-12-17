using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;
using MuseDelphi.Designer.UI;

namespace MuseDelphi.Designer
{
    /// <summary>
    /// Designer shell (roadmap stage 3, first batch): open a .dfm
    /// (text or binary), edit it on the canvas with palette and
    /// Object Inspector, save back as text DFM. With no argument it
    /// starts from a blank form; with a .dfm path it opens that
    /// file. Event-handler stubs and .pas linking are the next
    /// batch.
    /// </summary>
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new DesignerForm(
                args.Length > 0 ? args[0] : null));
        }
    }

    internal class DesignerForm : Form
    {
        private DesignerSession _session;
        private string _filePath;
        private readonly DesignCanvas _canvas = new DesignCanvas();
        private readonly ComponentPalette _palette =
            new ComponentPalette();
        private readonly ObjectInspector _inspector =
            new ObjectInspector();

        public DesignerForm(string path)
        {
            Width = 1100;
            Height = 700;
            MinimumSize = new System.Drawing.Size(720, 480);

            var toolbar = new ToolStrip();
            var openButton = new ToolStripButton("Open...");
            var saveButton = new ToolStripButton("Save");
            var saveAsButton = new ToolStripButton("Save As...");
            var snapButton = new ToolStripButton("Snap 8px");
            snapButton.CheckOnClick = true;
            snapButton.Checked = true;
            openButton.Click += delegate { OpenFile(); };
            saveButton.Click += delegate { SaveFile(false); };
            saveAsButton.Click += delegate { SaveFile(true); };
            snapButton.CheckedChanged += delegate
            {
                if (_session != null)
                    _session.SnapEnabled = snapButton.Checked;
            };
            toolbar.Items.Add(openButton);
            toolbar.Items.Add(saveButton);
            toolbar.Items.Add(saveAsButton);
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(snapButton);

            var split = new SplitContainer();
            split.Size = new System.Drawing.Size(1100, 660);
            split.Dock = DockStyle.Fill;
            split.Panel1MinSize = 160;
            split.Panel2MinSize = 200;
            _palette.Dock = DockStyle.Fill;
            split.Panel1.Controls.Add(_palette);

            var rightSplit = new SplitContainer();
            rightSplit.Size = new System.Drawing.Size(900, 660);
            rightSplit.Dock = DockStyle.Fill;
            rightSplit.Panel1MinSize = 200;
            rightSplit.Panel2MinSize = 220;
            _canvas.Dock = DockStyle.Fill;
            _inspector.Dock = DockStyle.Fill;
            rightSplit.Panel1.Controls.Add(_canvas);
            rightSplit.Panel2.Controls.Add(_inspector);
            split.Panel2.Controls.Add(rightSplit);

            Controls.Add(split);
            Controls.Add(toolbar);

            _palette.ClassPicked += delegate(object sender, string className)
            {
                _canvas.PendingClass = className;
                _canvas.Focus();
            };
            _canvas.SelectionChanged += delegate
            {
                _inspector.ShowNode(_session.Selected);
            };
            _canvas.ModelChanged += delegate
            {
                _palette.ClearPick();
                _inspector.ShowNode(_session.Selected);
                UpdateTitle();
            };
            _inspector.PropertyEdited +=
                delegate(object sender, PropertyEditEventArgs e)
                {
                    _session.SetSelectedProperty(e.Name, e.RawValue);
                    _canvas.Rebuild();
                    _inspector.ShowNode(_session.Selected);
                    UpdateTitle();
                };
            _inspector.NameEdited += delegate(object sender, string name)
            {
                if (!_session.RenameSelected(name))
                    MessageBox.Show(this,
                        "Name is empty or already in use: " + name,
                        "museDelphi Designer");
                _canvas.Rebuild();
                _inspector.ShowNode(_session.Selected);
                UpdateTitle();
            };

            if (path != null && File.Exists(path))
                LoadFile(path);
            else
                SetSession(DesignerSession.NewForm(), null);

            Shown += delegate
            {
                split.SplitterDistance = 200;
                rightSplit.SplitterDistance =
                    Math.Max(200, rightSplit.Width - 300);
            };
        }

        private void SetSession(DesignerSession session, string path)
        {
            _session = session;
            _filePath = path;
            _canvas.PendingClass = null;
            _canvas.SetSession(session);
            _inspector.ShowNode(session.Selected);
            UpdateTitle();
        }

        private void UpdateTitle()
        {
            string name = _filePath != null
                ? Path.GetFileName(_filePath) : "(new form)";
            Text = "museDelphi Designer - " + name +
                (_session != null && _session.Modified ? " *" : "");
        }

        private void OpenFile()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = "Delphi form (*.dfm)|*.dfm|All files|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                LoadFile(dialog.FileName);
            }
        }

        private void LoadFile(string path)
        {
            try
            {
                // Bytes, so binary (TPF0) DFM opens too. Saving
                // writes text DFM (see DesignerSession.Save).
                DesignerSession session = DesignerSession.OpenBytes(
                    File.ReadAllBytes(path));
                SetSession(session, path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not open DFM:\r\n" +
                    ex.Message, "museDelphi Designer");
            }
        }

        private void SaveFile(bool saveAs)
        {
            string path = _filePath;
            if (saveAs || path == null)
            {
                using (var dialog = new SaveFileDialog())
                {
                    dialog.Filter =
                        "Delphi form (*.dfm)|*.dfm|All files|*.*";
                    dialog.DefaultExt = "dfm";
                    if (path != null) dialog.FileName = path;
                    if (dialog.ShowDialog(this) != DialogResult.OK)
                        return;
                    path = dialog.FileName;
                }
            }
            try
            {
                File.WriteAllText(path, _session.Save(),
                    new UTF8Encoding(false));
                _filePath = path;
                UpdateTitle();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save DFM:\r\n" +
                    ex.Message, "museDelphi Designer");
            }
        }
    }
}
