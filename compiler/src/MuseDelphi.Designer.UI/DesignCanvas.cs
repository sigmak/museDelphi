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
    /// Mouse state machine, kept deliberately explicit:
    /// MouseDown decides the mode (place / move group / resize via
    /// one of 8 handles / rubber-band / toggle-select), MouseMove
    /// updates the dragged controls live, MouseUp commits to the
    /// session inside one undo transaction. Handlers are attached
    /// to every rendered control, so clicking a child selects it
    /// even inside a container. Shift/Ctrl-click toggles selection,
    /// dragging empty form area rubber-band selects, right-click
    /// opens the editing context menu.
    ///
    /// Keyboard: Ctrl+Z/Y undo/redo, Ctrl+C/X/V copy/cut/paste,
    /// Ctrl+D duplicate, Ctrl+A select all, Delete, arrow keys
    /// nudge the selection by one grid step (Shift: 1px).
    /// </summary>
    public class DesignCanvas : UserControl
    {
        private const int TitleBarHeight = 30;

        private DesignerSession _session;
        private Panel _surface;
        private readonly Dictionary<Control, DfmNode> _nodes =
            new Dictionary<Control, DfmNode>();
        private readonly Dictionary<DfmNode, Control> _controls =
            new Dictionary<DfmNode, Control>();

        private enum DragMode { None, Move, Resize, RubberBand }
        private DragMode _mode = DragMode.None;
        private Control _dragControl;
        private Control _captureControl;
        private Point _dragStartScreen;
        private Rectangle _dragStartBounds;
        private readonly Dictionary<Control, Rectangle> _groupStart =
            new Dictionary<Control, Rectangle>();
        private int _handle; // 0..7 = NW,N,NE,E,SE,S,SW,W
        private Point _bandStartSurface;
        private Rectangle _bandScreen;
        private bool _bandDrawn;

        /// <summary>Palette class waiting for a placement click.</summary>
        public string PendingClass;

        /// <summary>Draw the 8px grid dots on the form surface.</summary>
        public bool ShowGrid = true;

        /// <summary>Selection changed (inspector should refresh).</summary>
        public event EventHandler SelectionChanged;
        /// <summary>Model edited (title/inspector should refresh).</summary>
        public event EventHandler ModelChanged;
        /// <summary>Mouse moved; argument is surface coordinates.</summary>
        public event EventHandler<Point> MousePositionChanged;

        public DesignCanvas()
        {
            BackColor = Theme.Backdrop;
            Font = Theme.UiFont;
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
            _mode = DragMode.None;
            if (_session == null) return;

            DfmNode root = _session.Root;
            _surface = new Panel();
            // Offset leaves room for the fake title bar painted
            // above the surface; DFM coordinates stay untouched.
            _surface.Location = new Point(24, 24 + TitleBarHeight);
            _surface.Size = new Size(
                IntProp(root, "Width", 400), IntProp(root, "Height", 300));
            _surface.BackColor = Theme.Surface;
            _surface.BorderStyle = BorderStyle.None;
            Register(_surface, root);
            _surface.Paint += OnSurfacePaint;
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
                control.ForeColor = Theme.Locked;
            if (BoolProp(node, "Enabled", true) == false &&
                !(control is Panel))
                control.ForeColor = Theme.Locked;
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
                case "TButton":
                    {
                        var button = new Button();
                        button.FlatStyle = FlatStyle.Flat;
                        button.FlatAppearance.BorderColor = Theme.Border;
                        button.BackColor = Theme.Surface;
                        button.ForeColor = Theme.Text;
                        return button;
                    }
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
                    return FlatPanel();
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
                            BorderStyle = BorderStyle.None,
                            BackColor = Theme.PanelBack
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
                    return FlatPanel();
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

        private static Panel FlatPanel()
        {
            var panel = new Panel();
            panel.BorderStyle = BorderStyle.None;
            panel.BackColor = Theme.PanelBack;
            panel.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0,
                        panel.Width - 1, panel.Height - 1);
            };
            return panel;
        }

        private static Label NamePlate(string text)
        {
            var plate = new Label
            {
                Text = text,
                BorderStyle = BorderStyle.None,
                BackColor = Theme.NamePlateBack,
                ForeColor = Theme.MutedText,
                Font = Theme.UiFontSmall,
                TextAlign = ContentAlignment.MiddleCenter,
                AutoEllipsis = true
            };
            plate.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0,
                        plate.Width - 1, plate.Height - 1);
            };
            return plate;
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
            if (_session == null) return;
            var control = (Control)sender;
            DfmNode node;
            if (!_nodes.TryGetValue(control, out node)) return;
            Focus();
            ReportMouse(control, e.Location);

            if (e.Button == MouseButtons.Right)
            {
                if (!_session.IsSelected(node) && node != _session.Root)
                {
                    _session.SelectNode(node);
                    RaiseSelection();
                    InvalidateSelection();
                }
                ShowContextMenu(control, e.Location);
                return;
            }
            if (e.Button != MouseButtons.Left) return;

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

            bool additive = (ModifierKeys & (Keys.Shift | Keys.Control)) != 0;
            if (additive && node != _session.Root)
            {
                _session.ToggleSelection(node);
                RaiseSelection();
                InvalidateSelection();
                return;
            }

            if (node == _session.Root && additive)
            {
                // Shift-drag on empty form area: additive band,
                // keep the current selection.
                _mode = DragMode.RubberBand;
                _dragControl = control;
                _bandStartSurface = e.Location;
                _bandDrawn = false;
                control.Capture = true;
                _captureControl = control;
                return;
            }
            // Resize handles of the current primary selection win
            // over whatever control received the click: the drawn
            // handles sit outside the control bounds, so the
            // click lands on the surface or a neighbour.
            int primaryHandle = HitPrimaryHandle(control, e.Location);
            if (primaryHandle >= 0)
            {
                StartResize(primaryHandle, control, e.Location);
                return;
            }
            if (!_session.IsSelected(node) || node == _session.Root)
                _session.SelectNode(node);
            else
                _session.AddToSelection(node); // make it primary
            RaiseSelection();
            InvalidateSelection();
            // First click on a handle of the newly selected
            // control resizes instead of moving.
            int handle = node == _session.Selected
                ? HitPrimaryHandle(control, e.Location) : -1;

            if (node == _session.Root && handle < 0)
            {
                // Dragging empty form area: rubber-band selection.
                _mode = DragMode.RubberBand;
                _dragControl = control;
                _bandStartSurface = e.Location;
                _bandDrawn = false;
                control.Capture = true;
                _captureControl = control;
                return;
            }
            if (_session.IsLocked(node)) return;

            _dragControl = control;
            _dragStartScreen = control.PointToScreen(e.Location);
            _dragStartBounds = control.Bounds;
            _groupStart.Clear();
            foreach (DfmNode selected in _session.EffectiveSelection())
            {
                Control selectedControl;
                if (_controls.TryGetValue(selected, out selectedControl))
                    _groupStart[selectedControl] = selectedControl.Bounds;
            }
            _handle = handle;
            _mode = handle >= 0 ? DragMode.Resize : DragMode.Move;
            _session.BeginTransaction();
            control.Capture = true;
            _captureControl = control;
        }

        /// <summary>
        /// Which resize handle of the primary selection the point
        /// (in the receiving control's coordinates) hits, or -1.
        /// Tested in surface coordinates against the drawn handle
        /// centers with a generous tolerance, so clicks on the
        /// part of a handle outside the control still resize.
        /// </summary>
        private int HitPrimaryHandle(Control from, Point at)
        {
            if (_session == null || _surface == null) return -1;
            DfmNode primary = _session.Selected;
            if (primary == null || _session.IsLocked(primary))
                return -1;
            Control primaryControl;
            if (!_controls.TryGetValue(primary, out primaryControl))
                return -1;
            Point screen = from.PointToScreen(at);
            if (primary == _session.Root)
            {
                Point inCanvas = PointToClient(screen);
                Rectangle b = _surface.Bounds;
                return HandleHitTest.Hit(b.X, b.Y, b.Width,
                    b.Height, inCanvas.X, inCanvas.Y);
            }
            Point inSurface = _surface.PointToClient(screen);
            Rectangle bounds = _surface.RectangleToClient(
                primaryControl.RectangleToScreen(
                    primaryControl.ClientRectangle));
            return HandleHitTest.Hit(bounds.X, bounds.Y,
                bounds.Width, bounds.Height,
                inSurface.X, inSurface.Y);
        }

        private void StartResize(int handle, Control capture,
            Point at)
        {
            DfmNode primary = _session.Selected;
            Control primaryControl;
            if (!_controls.TryGetValue(primary, out primaryControl))
                return;
            _dragControl = primaryControl;
            _dragStartScreen = capture.PointToScreen(at);
            _dragStartBounds = primaryControl.Bounds;
            _groupStart.Clear();
            _handle = handle;
            _mode = DragMode.Resize;
            _session.BeginTransaction();
            capture.Capture = true;
            _captureControl = capture;
        }

        private static bool IsResizeCursor(Cursor cursor)
        {
            return cursor == Cursors.SizeNWSE ||
                cursor == Cursors.SizeNESW ||
                cursor == Cursors.SizeNS ||
                cursor == Cursors.SizeWE;
        }

        private static Cursor CursorForHandle(int handle)
        {
            switch (handle)
            {
                case 0:
                case 4: return Cursors.SizeNWSE;
                case 2:
                case 6: return Cursors.SizeNESW;
                case 1:
                case 5: return Cursors.SizeNS;
                case 3:
                case 7: return Cursors.SizeWE;
                default: return Cursors.Default;
            }
        }

        private void OnControlMouseMove(object sender, MouseEventArgs e)
        {
            var control = (Control)sender;
            ReportMouse(control, e.Location);
            if (_mode == DragMode.None)
            {
                int hover = PendingClass == null
                    ? HitPrimaryHandle(control, e.Location) : -1;
                if (hover >= 0)
                    control.Cursor = CursorForHandle(hover);
                else if (IsResizeCursor(control.Cursor))
                    control.Cursor = Cursors.Default;
                return;
            }
            if (_dragControl == null) return;
            Point now = control.PointToScreen(e.Location);

            if (_mode == DragMode.RubberBand)
            {
                Point current = _surface.PointToClient(now);
                var rect = Rectangle.FromLTRB(
                    Math.Min(_bandStartSurface.X, current.X),
                    Math.Min(_bandStartSurface.Y, current.Y),
                    Math.Max(_bandStartSurface.X, current.X),
                    Math.Max(_bandStartSurface.Y, current.Y));
                DrawBand(rect);
                return;
            }

            int dx = now.X - _dragStartScreen.X;
            int dy = now.Y - _dragStartScreen.Y;
            if (_mode == DragMode.Move)
            {
                // Snap by the primary, move the group together.
                int snappedDx = _session.Snap(_dragStartBounds.X + dx) -
                    _dragStartBounds.X;
                int snappedDy = _session.Snap(_dragStartBounds.Y + dy) -
                    _dragStartBounds.Y;
                foreach (KeyValuePair<Control, Rectangle> entry
                         in _groupStart)
                {
                    DfmNode node;
                    if (_nodes.TryGetValue(entry.Key, out node) &&
                        _session.IsLocked(node)) continue;
                    entry.Key.Location = new Point(
                        Math.Max(0, entry.Value.X + snappedDx),
                        Math.Max(0, entry.Value.Y + snappedDy));
                }
            }
            else if (_dragControl == _surface)
            {
                // Root form: keep the surface anchored, change
                // size only (Left/Top of the form are not the
                // surface offset).
                _surface.Size = ResizedRootSize(dx, dy);
            }
            else
            {
                _dragControl.Bounds = ResizedBounds(dx, dy);
            }
            InvalidateSelection();
        }

        private Size ResizedRootSize(int dx, int dy)
        {
            int width = _dragStartBounds.Width;
            int height = _dragStartBounds.Height;
            if (_handle == 2 || _handle == 3 || _handle == 4)
                width = _session.Snap(width + dx);
            if (_handle == 0 || _handle == 6 || _handle == 7)
                width = _session.Snap(width - dx);
            if (_handle == 4 || _handle == 5 || _handle == 6)
                height = _session.Snap(height + dy);
            if (_handle == 0 || _handle == 1 || _handle == 2)
                height = _session.Snap(height - dy);
            return new Size(
                Math.Max(DesignerSession.GridSize, width),
                Math.Max(DesignerSession.GridSize, height));
        }

        private Rectangle ResizedBounds(int dx, int dy)
        {
            Rectangle b = _dragStartBounds;
            int left = b.Left, top = b.Top;
            int right = b.Right, bottom = b.Bottom;
            bool moveLeft = _handle == 0 || _handle == 6 || _handle == 7;
            bool moveRight = _handle == 2 || _handle == 3 || _handle == 4;
            bool moveTop = _handle == 0 || _handle == 1 || _handle == 2;
            bool moveBottom = _handle == 4 || _handle == 5 || _handle == 6;
            if (moveLeft) left = _session.Snap(b.Left + dx);
            if (moveRight) right = _session.Snap(b.Right + dx);
            if (moveTop) top = _session.Snap(b.Top + dy);
            if (moveBottom) bottom = _session.Snap(b.Bottom + dy);
            if (right - left < DesignerSession.GridSize)
            {
                if (moveLeft) left = right - DesignerSession.GridSize;
                else right = left + DesignerSession.GridSize;
            }
            if (bottom - top < DesignerSession.GridSize)
            {
                if (moveTop) top = bottom - DesignerSession.GridSize;
                else bottom = top + DesignerSession.GridSize;
            }
            return Rectangle.FromLTRB(
                Math.Max(0, left), Math.Max(0, top), right, bottom);
        }

        private void OnControlMouseUp(object sender, MouseEventArgs e)
        {
            if (_mode == DragMode.None || _dragControl == null) return;
            var control = (Control)sender;

            if (_mode == DragMode.RubberBand)
            {
                EraseBand();
                Point current = _surface.PointToClient(
                    control.PointToScreen(e.Location));
                var rect = Rectangle.FromLTRB(
                    Math.Min(_bandStartSurface.X, current.X),
                    Math.Min(_bandStartSurface.Y, current.Y),
                    Math.Max(_bandStartSurface.X, current.X),
                    Math.Max(_bandStartSurface.Y, current.Y));
                bool additive =
                    (ModifierKeys & (Keys.Shift | Keys.Control)) != 0;
                if (rect.Width < 4 && rect.Height < 4)
                    _session.SelectNode(_session.Root);
                else
                    _session.SelectInRectangle(_session.Root,
                        rect.X, rect.Y, rect.Width, rect.Height,
                        additive);
                _mode = DragMode.None;
                ReleaseCapture();
                _dragControl = null;
                RaiseSelection();
                InvalidateSelection();
                return;
            }

            if (_mode == DragMode.Move)
            {
                int dx = _dragControl.Left - _dragStartBounds.X;
                int dy = _dragControl.Top - _dragStartBounds.Y;
                bool snap = _session.SnapEnabled;
                _session.SnapEnabled = false; // already snapped live
                _session.MoveSelectionBy(dx, dy);
                _session.SnapEnabled = snap;
            }
            else
            {
                bool snap = _session.SnapEnabled;
                _session.SnapEnabled = false;
                _session.SetSelectedBounds(_dragControl.Left,
                    _dragControl.Top, _dragControl.Width,
                    _dragControl.Height);
                _session.SnapEnabled = snap;
            }
            _session.EndTransaction();
            _mode = DragMode.None;
            ReleaseCapture();
            _dragControl = null;
            Rebuild();
            RaiseSelection();
            RaiseModel();
        }

        private void ReleaseCapture()
        {
            if (_captureControl != null)
            {
                _captureControl.Capture = false;
                _captureControl = null;
            }
        }

        private void DrawBand(Rectangle surfaceRect)
        {
            EraseBand();
            _bandScreen = _surface.RectangleToScreen(surfaceRect);
            ControlPaint.DrawReversibleFrame(_bandScreen,
                Theme.Accent, FrameStyle.Dashed);
            _bandDrawn = true;
        }

        private void EraseBand()
        {
            if (!_bandDrawn) return;
            ControlPaint.DrawReversibleFrame(_bandScreen,
                Theme.Accent, FrameStyle.Dashed);
            _bandDrawn = false;
        }

        private void ReportMouse(Control control, Point at)
        {
            if (MousePositionChanged == null || _surface == null) return;
            MousePositionChanged(this, _surface.PointToClient(
                control.PointToScreen(at)));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            if (_session == null || e.Button != MouseButtons.Left)
                return;
            // Clicks just outside the form surface land here;
            // the root form's handles live in that margin.
            if (PendingClass == null)
            {
                int handle = HitPrimaryHandle(this, e.Location);
                if (handle >= 0)
                {
                    StartResize(handle, this, e.Location);
                    return;
                }
                _session.SelectNode(_session.Root);
                RaiseSelection();
                InvalidateSelection();
                // Selecting the root may reveal handles under
                // the cursor; a second press resizes.
                handle = HitPrimaryHandle(this, e.Location);
                if (handle >= 0)
                    StartResize(handle, this, e.Location);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (MousePositionChanged != null && _surface != null)
                MousePositionChanged(this,
                    _surface.PointToClient(PointToScreen(e.Location)));
            if (_mode != DragMode.None && _captureControl == this)
                OnControlMouseMove(this, e);
            else if (_mode == DragMode.None &&
                     PendingClass == null && _session != null)
            {
                int hover = HitPrimaryHandle(this, e.Location);
                if (hover >= 0)
                    Cursor = CursorForHandle(hover);
                else if (IsResizeCursor(Cursor))
                    Cursor = Cursors.Default;
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_mode != DragMode.None && _captureControl == this)
                OnControlMouseUp(this, e);
        }

        // ---- keyboard ----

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
            if (_session == null) return;
            bool ctrl = (e.Modifiers & Keys.Control) != 0;

            if (ctrl)
            {
                bool handled = true;
                switch (e.KeyCode)
                {
                    case Keys.Z: Undo(); break;
                    case Keys.Y: Redo(); break;
                    case Keys.C: CopyToClipboard(false); break;
                    case Keys.X: CopyToClipboard(true); break;
                    case Keys.V: PasteFromClipboard(); break;
                    case Keys.D: Duplicate(); break;
                    case Keys.A:
                        _session.SelectAll();
                        RaiseSelection();
                        InvalidateSelection();
                        break;
                    default: handled = false; break;
                }
                if (handled) e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.Delete)
            {
                if (_session.DeleteSelected()) RefreshAfterEdit();
                e.Handled = true;
                return;
            }
            int step = e.Shift ? 1 : DesignerSession.GridSize;
            int dx = 0, dy = 0;
            switch (e.KeyCode)
            {
                case Keys.Left: dx = -step; break;
                case Keys.Right: dx = step; break;
                case Keys.Up: dy = -step; break;
                case Keys.Down: dy = step; break;
                default: return;
            }
            bool snap = _session.SnapEnabled;
            if (e.Shift) _session.SnapEnabled = false;
            _session.MoveSelectionBy(dx, dy);
            _session.SnapEnabled = snap;
            Rebuild();
            RaiseSelection();
            RaiseModel();
            e.Handled = true;
        }

        // ---- editing commands (keyboard, menu, toolbar) ----

        public void Undo()
        {
            if (_session != null && _session.Undo()) RefreshAfterEdit();
        }

        public void Redo()
        {
            if (_session != null && _session.Redo()) RefreshAfterEdit();
        }

        public void CopyToClipboard(bool cut)
        {
            if (_session == null) return;
            string text = cut
                ? _session.CutSelection() : _session.CopySelection();
            if (text != null)
            {
                try { Clipboard.SetText(text); }
                catch { /* clipboard busy; ignore */ }
            }
            if (cut) RefreshAfterEdit();
        }

        public void PasteFromClipboard()
        {
            if (_session == null) return;
            string text = null;
            try
            {
                if (Clipboard.ContainsText()) text = Clipboard.GetText();
            }
            catch { /* clipboard busy; ignore */ }
            if (text != null && _session.Paste(text) > 0)
                RefreshAfterEdit();
        }

        public void Duplicate()
        {
            if (_session != null && _session.DuplicateSelection())
                RefreshAfterEdit();
        }

        public void Align(AlignMode mode)
        {
            if (_session != null && _session.AlignSelection(mode))
                RefreshAfterEdit();
        }

        public void MakeSameSize(bool width, bool height)
        {
            if (_session != null &&
                _session.MakeSameSize(width, height))
                RefreshAfterEdit();
        }

        public void Distribute(bool horizontal)
        {
            if (_session != null &&
                _session.DistributeSelection(horizontal))
                RefreshAfterEdit();
        }

        private void RefreshAfterEdit()
        {
            Rebuild();
            RaiseSelection();
            RaiseModel();
        }

        private void ShowContextMenu(Control control, Point at)
        {
            var menu = new ContextMenuStrip();
            menu.Renderer = Theme.StripRenderer();
            menu.Font = Theme.UiFont;
            menu.BackColor = Theme.Surface;
            menu.ForeColor = Theme.Text;
            bool hasSelection =
                _session.EffectiveSelection().Count > 0;
            AddItem(menu, "Copy\tCtrl+C", hasSelection,
                delegate { CopyToClipboard(false); });
            AddItem(menu, "Cut\tCtrl+X", hasSelection,
                delegate { CopyToClipboard(true); });
            AddItem(menu, "Paste\tCtrl+V", true,
                delegate { PasteFromClipboard(); });
            AddItem(menu, "Duplicate\tCtrl+D", hasSelection,
                delegate { Duplicate(); });
            AddItem(menu, "Delete\tDel", hasSelection, delegate
            {
                if (_session.DeleteSelected()) RefreshAfterEdit();
            });
            menu.Items.Add(new ToolStripSeparator());

            var align = new ToolStripMenuItem("Align");
            align.Enabled = hasSelection;
            AddSubItem(align, "Left",
                delegate { Align(AlignMode.Left); });
            AddSubItem(align, "Center",
                delegate { Align(AlignMode.Center); });
            AddSubItem(align, "Right",
                delegate { Align(AlignMode.Right); });
            AddSubItem(align, "Top",
                delegate { Align(AlignMode.Top); });
            AddSubItem(align, "Middle",
                delegate { Align(AlignMode.Middle); });
            AddSubItem(align, "Bottom",
                delegate { Align(AlignMode.Bottom); });
            menu.Items.Add(align);

            var size = new ToolStripMenuItem("Make Same Size");
            size.Enabled = hasSelection;
            AddSubItem(size, "Width",
                delegate { MakeSameSize(true, false); });
            AddSubItem(size, "Height",
                delegate { MakeSameSize(false, true); });
            AddSubItem(size, "Both",
                delegate { MakeSameSize(true, true); });
            menu.Items.Add(size);

            var distribute = new ToolStripMenuItem("Distribute");
            distribute.Enabled = hasSelection;
            AddSubItem(distribute, "Horizontally",
                delegate { Distribute(true); });
            AddSubItem(distribute, "Vertically",
                delegate { Distribute(false); });
            menu.Items.Add(distribute);
            menu.Items.Add(new ToolStripSeparator());

            AddItem(menu, "Bring to Front", hasSelection, delegate
            {
                if (_session.BringSelectionToFront())
                    RefreshAfterEdit();
            });
            AddItem(menu, "Send to Back", hasSelection, delegate
            {
                if (_session.SendSelectionToBack())
                    RefreshAfterEdit();
            });
            AddItem(menu, "Lock / Unlock", hasSelection, delegate
            {
                if (_session.ToggleLockSelection())
                    RefreshAfterEdit();
            });
            menu.Items.Add(new ToolStripSeparator());
            AddItem(menu, "Select All\tCtrl+A", true, delegate
            {
                _session.SelectAll();
                RaiseSelection();
                InvalidateSelection();
            });
            menu.Show(control, at);
        }

        private static void AddItem(ContextMenuStrip menu, string text,
            bool enabled, EventHandler handler)
        {
            var item = new ToolStripMenuItem(text);
            item.Enabled = enabled;
            item.Click += handler;
            menu.Items.Add(item);
        }

        private static void AddSubItem(ToolStripMenuItem parent,
            string text, EventHandler handler)
        {
            var item = new ToolStripMenuItem(text);
            item.Click += handler;
            parent.DropDownItems.Add(item);
        }

        // ---- selection drawing ----

        private void OnSurfacePaint(object sender, PaintEventArgs e)
        {
            if (ShowGrid) DrawGridDots(e.Graphics);
            DrawSelection(e.Graphics, _surface);
        }

        private void DrawGridDots(Graphics graphics)
        {
            using (var brush = new SolidBrush(Theme.GridDot))
            {
                for (int x = DesignerSession.GridSize;
                     x < _surface.Width; x += DesignerSession.GridSize)
                    for (int y = DesignerSession.GridSize;
                         y < _surface.Height;
                         y += DesignerSession.GridSize)
                        graphics.FillRectangle(brush, x, y, 1, 1);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (_surface != null && _session != null)
                DrawFormChrome(e.Graphics);
            // Only the root form border is visible from the canvas;
            // child borders are painted by the surface itself.
            if (_session != null && _session.Selected == _session.Root)
                DrawSelection(e.Graphics, this);
        }

        /// <summary>
        /// Fake window chrome around the form surface: soft shadow,
        /// dark title bar with the form caption and window buttons.
        /// Painted on the canvas, so DFM coordinates are unaffected.
        /// </summary>
        private void DrawFormChrome(Graphics graphics)
        {
            Rectangle surface = _surface.Bounds;
            var card = new Rectangle(surface.X,
                surface.Y - TitleBarHeight, surface.Width,
                surface.Height + TitleBarHeight);
            using (var shadow = new SolidBrush(Theme.Shadow))
            {
                graphics.FillRectangle(shadow, card.X + 3,
                    card.Y + 5, card.Width, card.Height);
            }
            using (var title = new SolidBrush(Theme.TitleBarBack))
                graphics.FillRectangle(title, card.X, card.Y,
                    card.Width, TitleBarHeight);
            using (var border = new Pen(Theme.Border))
                graphics.DrawRectangle(border, card.X, card.Y,
                    card.Width - 1, card.Height - 1);
            string caption = StringProp(_session.Root, "Caption");
            if (string.IsNullOrEmpty(caption))
                caption = _session.Root.Name;
            TextRenderer.DrawText(graphics, caption, Theme.UiFont,
                new Rectangle(card.X + 12, card.Y,
                    Math.Max(0, card.Width - 120), TitleBarHeight),
                Theme.TitleBarText,
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.Left |
                TextFormatFlags.EndEllipsis);
            // Minimize / maximize / close glyphs (decorative).
            int glyphY = card.Y + TitleBarHeight / 2;
            using (var pen = new Pen(Theme.TitleBarText))
            {
                int closeX = card.Right - 24;
                graphics.DrawLine(pen, closeX - 4, glyphY - 4,
                    closeX + 4, glyphY + 4);
                graphics.DrawLine(pen, closeX - 4, glyphY + 4,
                    closeX + 4, glyphY - 4);
                graphics.DrawRectangle(pen, card.Right - 52,
                    glyphY - 4, 8, 8);
                graphics.DrawLine(pen, card.Right - 80, glyphY + 4,
                    card.Right - 72, glyphY + 4);
            }
        }

        private void DrawSelection(Graphics graphics, Control host)
        {
            if (_session == null) return;
            foreach (DfmNode node in _session.Selection)
            {
                Control control;
                if (!_controls.TryGetValue(node, out control)) continue;
                if (host == _surface && control == _surface) continue;
                if (host != _surface && control != _surface) continue;
                Rectangle bounds = host.RectangleToClient(
                    control.RectangleToScreen(control.ClientRectangle));
                bounds.Inflate(3, 3);
                bool primary = node == _session.Selected;
                bool locked = _session.IsLocked(node);
                Color color = locked ? Theme.Locked : Theme.Accent;
                using (var pen = new Pen(color, primary ? 2 : 1))
                {
                    if (!primary)
                        pen.DashStyle =
                            System.Drawing.Drawing2D.DashStyle.Dash;
                    graphics.DrawRectangle(pen, bounds);
                }
                if (primary)
                {
                    foreach (Rectangle handle in HandleRects(bounds))
                    {
                        graphics.FillRectangle(Brushes.White, handle);
                        using (var handlePen = new Pen(color))
                            graphics.DrawRectangle(handlePen,
                                handle.X, handle.Y,
                                handle.Width - 1, handle.Height - 1);
                    }
                }
                if (locked)
                {
                    graphics.DrawString("Locked",
                        Theme.UiFontSmall,
                        new SolidBrush(Theme.Locked),
                        bounds.Left, bounds.Top - 13);
                }
            }
        }

        private static Rectangle[] HandleRects(Rectangle b)
        {
            int midX = (b.Left + b.Right) / 2;
            int midY = (b.Top + b.Bottom) / 2;
            return new[]
            {
                new Rectangle(b.Left - 3, b.Top - 3, 7, 7),
                new Rectangle(midX - 3, b.Top - 3, 7, 7),
                new Rectangle(b.Right - 4, b.Top - 3, 7, 7),
                new Rectangle(b.Right - 4, midY - 3, 7, 7),
                new Rectangle(b.Right - 4, b.Bottom - 4, 7, 7),
                new Rectangle(midX - 3, b.Bottom - 4, 7, 7),
                new Rectangle(b.Left - 3, b.Bottom - 4, 7, 7),
                new Rectangle(b.Left - 3, midY - 3, 7, 7)
            };
        }

        private void InvalidateSelection()
        {
            Invalidate();
            if (_surface != null) _surface.Invalidate();
        }

        /// <summary>Redraw after a grid/snap toggle.</summary>
        public void RefreshCanvas()
        {
            InvalidateSelection();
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
