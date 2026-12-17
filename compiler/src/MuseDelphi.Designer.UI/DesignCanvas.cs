using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MuseDelphi.Compiler.Core;
using MuseDelphi.Designer.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Design canvas: renders the DFM model as real WinForms
    /// controls (approximations; non-visual and unknown components
    /// become name-plate boxes) and edits it through DesignerSession.
    ///
    /// Mouse state machine, kept deliberately simple:
    /// MouseDown decides the mode (place / move / resize / select),
    /// MouseMove updates the dragged control live, MouseUp commits
    /// the final bounds to the session. Handlers are attached to
    /// every rendered control, so clicking a child selects it even
    /// inside a container. Delete removes the selection, arrow
    /// keys nudge it by one grid step (Shift: 1px).
    /// </summary>
    public class DesignCanvas : UserControl
    {
        private DesignerSession _session;
        private Panel _surface;
        private readonly Dictionary<Control, DfmNode> _nodes =
            new Dictionary<Control, DfmNode>();
        private readonly Dictionary<DfmNode, Control> _controls =
            new Dictionary<DfmNode, Control>();

        private enum DragMode { None, Move, Resize }
        private DragMode _mode = DragMode.None;
        private Control _dragControl;
        private Point _dragStartScreen;
        private Rectangle _dragStartBounds;

        /// <summary>Palette class waiting for a placement click.</summary>
        public string PendingClass;

        /// <summary>Selection changed (inspector should refresh).</summary>
        public event EventHandler SelectionChanged;
        /// <summary>Model edited (title/inspector should refresh).</summary>
        public event EventHandler ModelChanged;

        public DesignCanvas()
        {
            BackColor = SystemColors.AppWorkspace;
            AutoScroll = true;
            TabStop = true;
            DoubleBuffered = true;
        }

        public void SetSession(DesignerSession session)
        {
            _session = session;
            Rebuild();
        }

        /// <summary>Re-render the whole model (after open/edit).</summary>
        public void Rebuild()
        {
            Controls.Clear();
            _nodes.Clear();
            _controls.Clear();
            _surface = null;
            if (_session == null) return;

            DfmNode root = _session.Root;
            _surface = new Panel();
            _surface.Location = new Point(16, 16);
            _surface.Size = new Size(
                IntProp(root, "Width", 400), IntProp(root, "Height", 300));
            _surface.BackColor = SystemColors.Control;
            _surface.BorderStyle = BorderStyle.FixedSingle;
            Register(_surface, root);
            _surface.Paint += delegate(object sender, PaintEventArgs e)
            {
                DrawSelection(e.Graphics, _surface);
            };
            foreach (DfmNode child in root.Children)
                _surface.Controls.Add(RenderNode(child));
            Controls.Add(_surface);
            Invalidate();
        }

        private Control RenderNode(DfmNode node)
        {
            Control control = CreateApproximation(node);
            ControlInfo info = ControlCatalog.Find(node.ClassName);
            control.Location = new Point(
                IntProp(node, "Left", 16), IntProp(node, "Top", 16));
            control.Size = new Size(
                IntProp(node, "Width", info != null ? info.DefaultWidth : 75),
                IntProp(node, "Height", info != null ? info.DefaultHeight : 25));
            string text = StringProp(node, "Caption");
            if (text == null) text = StringProp(node, "Text");
            if (text != null && !(control is Panel))
                control.Text = text;
            // Invisible components stay visible on the canvas (grayed)
            // so they can still be selected and edited.
            if (BoolProp(node, "Visible", true) == false)
                control.ForeColor = SystemColors.GrayText;
            if (BoolProp(node, "Enabled", true) == false &&
                !(control is Panel))
                control.ForeColor = SystemColors.GrayText;
            Register(control, node);
            if (IsContainer(node.ClassName))
            {
                foreach (DfmNode child in node.Children)
                    control.Controls.Add(RenderNode(child));
            }
            return control;
        }

        private static bool IsContainer(string className)
        {
            return className == "TPanel" || className == "TGroupBox" ||
                className == "TPageControl" || className == "TTabSheet" ||
                className == "TFrame" || className == "TScrollBox";
        }

        private static bool IsNonVisual(string className)
        {
            return className == "TTimer" || className == "TMainMenu" ||
                className == "TPopupMenu" || className == "TMenuItem" ||
                className == "TOpenDialog" || className == "TSaveDialog" ||
                className == "TDataSource" ||
                className.EndsWith("DataSet") ||
                className.EndsWith("Connection") ||
                className.EndsWith("Query") ||
                className.EndsWith("Table");
        }

        private Control CreateApproximation(DfmNode node)
        {
            switch (node.ClassName)
            {
                case "TButton": return new Button();
                case "TEdit":
                case "TDBEdit":
                    return new TextBox { ReadOnly = true };
                case "TMemo":
                    return new TextBox { Multiline = true, ReadOnly = true };
                case "TLabel":
                case "TStaticText":
                case "TDBText":
                    return new Label();
                case "TCheckBox":
                    return new CheckBox { Checked = BoolProp(node, "Checked", false) };
                case "TRadioButton":
                    return new RadioButton { Checked = BoolProp(node, "Checked", false) };
                case "TPanel":
                case "TFrame":
                case "TScrollBox":
                    return new Panel { BorderStyle = BorderStyle.FixedSingle };
                case "TGroupBox":
                    {
                        var box = new GroupBox();
                        box.Text = StringProp(node, "Caption") ?? node.Name;
                        return box;
                    }
                case "TPageControl":
                case "TTabSheet":
                    {
                        var panel = new Panel
                        {
                            BorderStyle = BorderStyle.FixedSingle,
                            BackColor = SystemColors.Window
                        };
                        return panel;
                    }
                case "TComboBox": return new ComboBox();
                case "TListBox": return new ListBox();
                case "TProgressBar":
                    {
                        var bar = new ProgressBar();
                        bar.Maximum = Math.Max(1, IntProp(node, "Max", 100));
                        bar.Value = Math.Min(bar.Maximum,
                            Math.Max(0, IntProp(node, "Position", 0)));
                        return bar;
                    }
                case "TTrackBar": return new TrackBar();
                case "TUpDown": return new NumericUpDown();
                case "TDateTimePicker": return new DateTimePicker();
                case "TImage":
                case "TShape":
                case "TBevel":
                    return new Panel { BorderStyle = BorderStyle.FixedSingle };
                case "TStringGrid":
                case "TDrawGrid":
                case "TDBGrid":
                    return new DataGridView { ReadOnly = true };
                case "TTreeView": return new TreeView();
                case "TListView": return new ListView();
                case "TDBNavigator":
                    return NamePlate(node.Name);
                default:
                    return NamePlate(IsNonVisual(node.ClassName)
                        ? node.Name : node.Name + " (" + node.ClassName + ")");
            }
        }

        private static Label NamePlate(string text)
        {
            return new Label
            {
                Text = text,
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = SystemColors.Info,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };
        }

        private void Register(Control control, DfmNode node)
        {
            _nodes[control] = node;
            _controls[node] = control;
            control.MouseDown += OnControlMouseDown;
            control.MouseMove += OnControlMouseMove;
            control.MouseUp += OnControlMouseUp;
            // Approximation controls must not react to typing/clicks
            // as if the form were running.
            control.TabStop = false;
        }

        // ---- mouse editing ----

        private void OnControlMouseDown(object sender, MouseEventArgs e)
        {
            if (_session == null || e.Button != MouseButtons.Left) return;
            var control = (Control)sender;
            DfmNode node;
            if (!_nodes.TryGetValue(control, out node)) return;
            Focus();

            if (PendingClass != null)
            {
                // Place into the clicked container (or the form).
                DfmNode parent = IsContainer(node.ClassName) ||
                    node == _session.Root ? node : _session.ParentOf(node);
                if (parent == null) parent = _session.Root;
                Point at = e.Location;
                if (parent != node)
                {
                    Control parentControl;
                    if (_controls.TryGetValue(parent, out parentControl))
                        at = parentControl.PointToClient(
                            control.PointToScreen(e.Location));
                }
                _session.AddControl(parent, PendingClass, at.X, at.Y);
                PendingClass = null;
                Rebuild();
                RaiseSelection();
                RaiseModel();
                return;
            }

            _session.SelectNode(node);
            RaiseSelection();
            InvalidateSelection();
            bool nearCorner =
                e.X >= control.Width - 10 && e.Y >= control.Height - 10;
            if (node == _session.Root && !nearCorner) return;

            _dragControl = control;
            _dragStartScreen = control.PointToScreen(e.Location);
            _dragStartBounds = control.Bounds;
            _mode = nearCorner ? DragMode.Resize : DragMode.Move;
            control.Capture = true;
        }

        private void OnControlMouseMove(object sender, MouseEventArgs e)
        {
            if (_mode == DragMode.None || _dragControl == null) return;
            var control = (Control)sender;
            Point now = control.PointToScreen(e.Location);
            int dx = now.X - _dragStartScreen.X;
            int dy = now.Y - _dragStartScreen.Y;
            if (_mode == DragMode.Move)
            {
                _dragControl.Location = new Point(
                    Math.Max(0, _session.Snap(_dragStartBounds.X + dx)),
                    Math.Max(0, _session.Snap(_dragStartBounds.Y + dy)));
            }
            else
            {
                _dragControl.Size = new Size(
                    Math.Max(DesignerSession.GridSize,
                        _session.Snap(_dragStartBounds.Width + dx)),
                    Math.Max(DesignerSession.GridSize,
                        _session.Snap(_dragStartBounds.Height + dy)));
            }
            InvalidateSelection();
        }

        private void OnControlMouseUp(object sender, MouseEventArgs e)
        {
            if (_mode == DragMode.None || _dragControl == null) return;
            if (_mode == DragMode.Move)
                _session.MoveSelected(
                    _dragControl.Left, _dragControl.Top);
            else
                _session.ResizeSelected(
                    _dragControl.Width, _dragControl.Height);
            _mode = DragMode.None;
            _dragControl.Capture = false;
            _dragControl = null;
            InvalidateSelection();
            RaiseModel();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (_session != null && PendingClass == null)
            {
                _session.SelectNode(_session.Root);
                RaiseSelection();
                InvalidateSelection();
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys key = keyData & Keys.KeyCode;
            if (key == Keys.Delete || key == Keys.Left ||
                key == Keys.Right || key == Keys.Up || key == Keys.Down)
                return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (_session == null || _session.Selected == null) return;
            DfmNode node = _session.Selected;
            if (e.KeyCode == Keys.Delete)
            {
                if (_session.DeleteSelected())
                {
                    Rebuild();
                    RaiseSelection();
                    RaiseModel();
                }
                e.Handled = true;
                return;
            }
            if (node == _session.Root) return;
            int step = e.Shift ? 1 : DesignerSession.GridSize;
            int left = IntProp(node, "Left", 0);
            int top = IntProp(node, "Top", 0);
            bool moved = true;
            switch (e.KeyCode)
            {
                case Keys.Left: left -= step; break;
                case Keys.Right: left += step; break;
                case Keys.Up: top -= step; break;
                case Keys.Down: top += step; break;
                default: moved = false; break;
            }
            if (!moved) return;
            bool snap = _session.SnapEnabled;
            if (e.Shift) _session.SnapEnabled = false;
            _session.MoveSelected(Math.Max(0, left), Math.Max(0, top));
            _session.SnapEnabled = snap;
            Control control;
            if (_controls.TryGetValue(node, out control))
                control.Location = new Point(
                    IntProp(node, "Left", 0), IntProp(node, "Top", 0));
            InvalidateSelection();
            RaiseModel();
            e.Handled = true;
        }

        // ---- selection drawing ----

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            // Only the root form border is visible from the canvas;
            // child borders are painted by the surface itself.
            if (_session != null && _session.Selected == _session.Root)
                DrawSelection(e.Graphics, this);
        }

        private void DrawSelection(Graphics graphics, Control host)
        {
            if (_session == null || _session.Selected == null) return;
            Control control;
            if (!_controls.TryGetValue(_session.Selected, out control))
                return;
            if (host == _surface && control == _surface) return;
            Rectangle bounds = host.RectangleToClient(
                control.RectangleToScreen(control.ClientRectangle));
            bounds.Inflate(3, 3);
            using (var pen = new Pen(Color.DodgerBlue, 2))
                graphics.DrawRectangle(pen, bounds);
            // South-east resize handle.
            var handle = new Rectangle(
                bounds.Right - 4, bounds.Bottom - 4, 8, 8);
            graphics.FillRectangle(Brushes.DodgerBlue, handle);
        }

        private void InvalidateSelection()
        {
            Invalidate();
            if (_surface != null) _surface.Invalidate();
        }

        private void RaiseSelection()
        {
            if (SelectionChanged != null)
                SelectionChanged(this, EventArgs.Empty);
        }

        private void RaiseModel()
        {
            if (ModelChanged != null)
                ModelChanged(this, EventArgs.Empty);
        }

        // ---- DFM property helpers ----

        internal static int IntProp(DfmNode node, string name, int fallback)
        {
            string raw = node.GetProperty(name);
            int value;
            return raw != null && int.TryParse(raw.Trim(), out value)
                ? value : fallback;
        }

        internal static bool BoolProp(DfmNode node, string name, bool fallback)
        {
            string raw = node.GetProperty(name);
            if (raw == null) return fallback;
            return string.Equals(raw.Trim(), "True",
                StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Unquote a Delphi string literal ('it''s' -> it's).</summary>
        internal static string StringProp(DfmNode node, string name)
        {
            string raw = node.GetProperty(name);
            if (raw == null) return null;
            raw = raw.Trim();
            if (raw.Length >= 2 && raw[0] == '\'' &&
                raw[raw.Length - 1] == '\'')
                return raw.Substring(1, raw.Length - 2).Replace("''", "'");
            return raw;
        }
    }
}
