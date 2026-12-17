using System;
using System.IO;
using System.Text;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;
using MuseDelphi.Designer.UI;

namespace MuseDelphi.Designer
{
    /// <summary>
    /// Designer shell (roadmap stage 3): open a .dfm (text or
    /// binary), edit it on the canvas with palette and Object
    /// Inspector, save back as text DFM. With no argument it
    /// starts from a blank form; with a .dfm path it opens that
    /// file. Editing includes multiple selection, rubber band,
    /// 8-direction handles, undo/redo, alignment, clipboard,
    /// locking, and z-order. The inspector shows the full
    /// per-class property/event catalogs; wiring an event
    /// adds the handler stub to the .pas beside the .dfm.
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
        private ToolStripButton _undoButton;
        private ToolStripButton _redoButton;
        private readonly ToolStripStatusLabel _statusLabel =
            new ToolStripStatusLabel("Ready");
        private System.Drawing.Point _mouseAt;

        public DesignerForm(string path)
        {
            Width = 1100;
            Height = 700;
            BackColor = Theme.PanelBack;
            Font = Theme.UiFont;
            MinimumSize = new System.Drawing.Size(720, 480);

            var toolbar = new ToolStrip();
            toolbar.Renderer = Theme.StripRenderer();
            toolbar.BackColor = Theme.PanelBack;
            toolbar.ForeColor = Theme.Text;
            toolbar.Font = Theme.UiFont;
            toolbar.GripStyle = ToolStripGripStyle.Hidden;
            toolbar.Padding = new Padding(6, 4, 6, 4);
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
            _undoButton = new ToolStripButton("Undo");
            _redoButton = new ToolStripButton("Redo");
            _undoButton.Click += delegate { _canvas.Undo(); };
            _redoButton.Click += delegate { _canvas.Redo(); };
            var gridButton = new ToolStripButton("Grid");
            gridButton.CheckOnClick = true;
            gridButton.Checked = true;
            gridButton.CheckedChanged += delegate
            {
                _canvas.ShowGrid = gridButton.Checked;
                _canvas.RefreshCanvas();
            };
            toolbar.Items.Add(openButton);
            toolbar.Items.Add(saveButton);
            toolbar.Items.Add(saveAsButton);
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(_undoButton);
            toolbar.Items.Add(_redoButton);
            toolbar.Items.Add(new ToolStripSeparator());
            AddAlignButton(toolbar, "Align Left", AlignMode.Left);
            AddAlignButton(toolbar, "Center", AlignMode.Center);
            AddAlignButton(toolbar, "Right", AlignMode.Right);
            AddAlignButton(toolbar, "Top", AlignMode.Top);
            AddAlignButton(toolbar, "Middle", AlignMode.Middle);
            AddAlignButton(toolbar, "Bottom", AlignMode.Bottom);
            toolbar.Items.Add(new ToolStripSeparator());
            toolbar.Items.Add(snapButton);
            toolbar.Items.Add(gridButton);

            var statusStrip = new StatusStrip();
            statusStrip.Renderer = Theme.StripRenderer();
            statusStrip.BackColor = Theme.PanelBack;
            statusStrip.ForeColor = Theme.MutedText;
            statusStrip.Font = Theme.UiFontSmall;
            statusStrip.SizingGrip = false;
            _statusLabel.Spring = true;
            _statusLabel.TextAlign =
                System.Drawing.ContentAlignment.MiddleLeft;
            statusStrip.Items.Add(_statusLabel);

            var split = new SplitContainer();
            split.BackColor = Theme.Border;
            split.SplitterWidth = 1;
            split.Size = new System.Drawing.Size(1100, 660);
            split.Dock = DockStyle.Fill;
            split.Panel1MinSize = 160;
            split.Panel2MinSize = 200;
            split.Panel1.BackColor = Theme.PanelBack;
            split.Panel2.BackColor = Theme.Backdrop;
            _palette.Dock = DockStyle.Fill;
            split.Panel1.Controls.Add(_palette);

            var rightSplit = new SplitContainer();
            rightSplit.BackColor = Theme.Border;
            rightSplit.SplitterWidth = 1;
            rightSplit.Size = new System.Drawing.Size(900, 660);
            rightSplit.Dock = DockStyle.Fill;
            rightSplit.Panel1MinSize = 200;
            rightSplit.Panel2MinSize = 220;
            rightSplit.Panel1.BackColor = Theme.Backdrop;
            rightSplit.Panel2.BackColor = Theme.PanelBack;
            _canvas.Dock = DockStyle.Fill;
            _inspector.Dock = DockStyle.Fill;
            rightSplit.Panel1.Controls.Add(_canvas);
            rightSplit.Panel2.Controls.Add(_inspector);
            split.Panel2.Controls.Add(rightSplit);

            Controls.Add(split);
            Controls.Add(statusStrip);
            Controls.Add(toolbar);

            _palette.ClassPicked += delegate(object sender, string className)
            {
                _canvas.PendingClass = className;
                _canvas.Focus();
            };
            _canvas.SelectionChanged += delegate
            {
                _inspector.ShowNodes(_session.Selection, _session.Root);
                UpdateStatus();
            };
            _canvas.ModelChanged += delegate
            {
                _palette.ClearPick();
                _inspector.ShowNodes(_session.Selection, _session.Root);
                UpdateTitle();
                UpdateStatus();
            };
            _canvas.MousePositionChanged +=
                delegate(object sender, System.Drawing.Point at)
                {
                    _mouseAt = at;
                    UpdateStatus();
                };
            _inspector.PropertyEdited +=
                delegate(object sender, PropertyEditEventArgs e)
                {
                    if (e.RawValue == null)
                        _session.RemovePropertyForSelection(e.Name);
                    else
                        _session.SetPropertyForSelection(
                            e.Name, e.RawValue);
                    _canvas.Rebuild();
                    RefreshInspector();
                    UpdateTitle();
                    UpdateStatus();
                };
            _inspector.EventEdited +=
                delegate(object sender, EventEditEventArgs e)
                {
                    if (!_session.SetEventHandler(
                            e.EventName, e.HandlerName))
                    {
                        _statusLabel.Text =
                            "Invalid handler name: " +
                            e.HandlerName;
                        RefreshInspector();
                        return;
                    }
                    string note = e.HandlerName.Length == 0
                        ? e.EventName + " unwired."
                        : PasLinker.EnsureHandler(_filePath,
                            e.HandlerName, e.Signature);
                    RefreshInspector();
                    UpdateTitle();
                    UpdateStatus();
                    _statusLabel.Text = note + "    " +
                        _statusLabel.Text;
                };
            _inspector.NameEdited += delegate(object sender, string name)
            {
                if (!_session.RenameSelected(name))
                    MessageBox.Show(this,
                        "Name is empty or already in use: " + name,
                        "museDelphi Designer");
                _canvas.Rebuild();
                RefreshInspector();
                UpdateTitle();
                UpdateStatus();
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

        /// <summary>
        /// Rebuild the inspector after the current grid edit
        /// finishes (clearing rows inside CellEndEdit can throw).
        /// </summary>
        private void RefreshInspector()
        {
            if (!IsHandleCreated)
            {
                _inspector.ShowNodes(_session.Selection,
                    _session.Root);
                return;
            }
            BeginInvoke((MethodInvoker)delegate
            {
                _inspector.ShowNodes(_session.Selection,
                    _session.Root);
            });
        }

        private void SetSession(DesignerSession session, string path)
        {
            _session = session;
            _filePath = path;
            _canvas.PendingClass = null;
            _canvas.SetSession(session);
            _inspector.ShowNodes(session.Selection, session.Root);
            UpdateTitle();
            UpdateStatus();
        }

        private void AddAlignButton(ToolStrip toolbar, string text,
            AlignMode mode)
        {
            var button = new ToolStripButton(text);
            button.Click += delegate { _canvas.Align(mode); };
            toolbar.Items.Add(button);
        }

        private void UpdateStatus()
        {
            if (_session == null) return;
            if (_undoButton != null)
                _undoButton.Enabled = _session.CanUndo;
            if (_redoButton != null)
                _redoButton.Enabled = _session.CanRedo;
            string selection;
            if (_session.SelectionCount > 1)
            {
                selection = _session.SelectionCount + " selected";
            }
            else if (_session.Selected != null)
            {
                var node = _session.Selected;
                selection = node.Name + ": " + node.ClassName +
                    "  Left=" + Prop(node, "Left") +
                    " Top=" + Prop(node, "Top") +
                    " Width=" + Prop(node, "Width") +
                    " Height=" + Prop(node, "Height") +
                    (_session.IsLocked(node) ? "  (locked)" : "");
            }
            else
            {
                selection = "No selection";
            }
            _statusLabel.Text = selection +
                "    Mouse: " + _mouseAt.X + ", " + _mouseAt.Y;
        }

        private static string Prop(
            MuseDelphi.Compiler.Core.DfmNode node, string name)
        {
            return node.GetProperty(name) ?? "-";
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
