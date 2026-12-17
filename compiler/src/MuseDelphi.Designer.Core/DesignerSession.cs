using System;
using System.Collections.Generic;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.Core
{
    /// <summary>Alignment modes for AlignSelection.</summary>
    public enum AlignMode
    {
        Left, Center, Right, Top, Middle, Bottom
    }

    /// <summary>
    /// Headless designer session over a DFM model: single and
    /// multiple selection, add, move, resize, delete, property
    /// editing, alignment/distribution, copy/paste/duplicate,
    /// locking, z-order, undo/redo, save. No WinForms dependency,
    /// so it can be tested anywhere; the canvas in
    /// MuseDelphi.Designer.UI drives this API.
    ///
    /// Selected is the primary (most recently picked) component;
    /// Selection holds the whole set. Editing operations apply to
    /// the effective selection: selected nodes whose ancestor is
    /// not also selected (so a container and its child never move
    /// twice), minus the root and locked components where the
    /// operation is positional.
    ///
    /// Undo/redo use serialized-DFM snapshots. Every mutating call
    /// records one step; wrap a gesture (a drag) in
    /// BeginTransaction/EndTransaction to make it a single step.
    ///
    /// Save() always returns text DFM. A binary DFM opened with
    /// OpenBytes is therefore saved back as text DFM (the model is
    /// the same; binary property data serializes as {hex}).
    /// </summary>
    public class DesignerSession
    {
        /// <summary>Grid snap step in pixels (Delphi default is 8).</summary>
        public const int GridSize = 8;

        /// <summary>Marker line of the designer clipboard format.</summary>
        public const string ClipboardMarker =
            "// museDelphi-designer-clipboard v1";

        private const int MaxUndoSteps = 100;

        public DfmNode Root { get; private set; }
        public DfmNode Selected { get; private set; }
        public bool Modified { get; private set; }
        public bool SnapEnabled = true;

        private readonly List<DfmNode> _selection =
            new List<DfmNode>();

        private class Snapshot
        {
            public string Dfm;
            public List<string> SelectionNames;
            public bool Modified;
        }

        private readonly List<Snapshot> _undo = new List<Snapshot>();
        private readonly List<Snapshot> _redo = new List<Snapshot>();
        private int _transactionDepth;
        private bool _transactionRecorded;

        public DesignerSession(DfmNode root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Selected = root;
            _selection.Add(root);
        }

        public static DesignerSession Open(string dfmText)
        {
            return new DesignerSession(DfmModel.Parse(dfmText));
        }

        /// <summary>Open a .dfm file's bytes (text or binary TPF0).</summary>
        public static DesignerSession OpenBytes(byte[] dfmBytes)
        {
            return new DesignerSession(DfmModel.ParseBytes(dfmBytes));
        }

        /// <summary>A blank form to start designing from scratch.</summary>
        public static DesignerSession NewForm()
        {
            return Open(
                "object Form1: TForm1\r\n" +
                "  Caption = 'Form1'\r\n" +
                "  Left = 0\r\n" +
                "  Top = 0\r\n" +
                "  Width = 400\r\n" +
                "  Height = 300\r\n" +
                "end\r\n");
        }

        /// <summary>
        /// Serialize the model as text DFM and clear the modified
        /// flag. Binary input becomes text output (see class notes).
        /// </summary>
        public string Save()
        {
            Modified = false;
            return DfmModel.Serialize(Root);
        }

        /// <summary>Snap a coordinate to the grid when enabled.</summary>
        public int Snap(int value)
        {
            return SnapEnabled ? SnapToGrid(value) : value;
        }

        /// <summary>Pure grid snap: nearest multiple of GridSize.</summary>
        public static int SnapToGrid(int value)
        {
            int snapped = (int)Math.Round(
                value / (double)GridSize) * GridSize;
            return snapped < 0 ? 0 : snapped;
        }

        // ---- selection ----

        /// <summary>All selected nodes, primary last.</summary>
        public List<DfmNode> Selection
        {
            get { return new List<DfmNode>(_selection); }
        }

        public int SelectionCount
        {
            get { return _selection.Count; }
        }

        public bool IsSelected(DfmNode node)
        {
            return node != null && _selection.Contains(Resolve(node));
        }

        // Undo/redo restore by reparsing, which replaces every node
        // object. A caller may still hold a pre-restore node; map it
        // back to the live node of the same name.
        private DfmNode Resolve(DfmNode node)
        {
            if (node == null || node == Root) return node;
            if (ContainsNode(Root, node)) return node;
            DfmNode live = Root.Find(node.Name);
            return live != null ? live : node;
        }

        private static bool ContainsNode(DfmNode parent, DfmNode node)
        {
            foreach (DfmNode child in parent.Children)
            {
                if (child == node) return true;
                if (ContainsNode(child, node)) return true;
            }
            return false;
        }

        public bool Select(string name)
        {
            DfmNode node = Root.Find(name);
            if (node == null) return false;
            SelectNode(node);
            return true;
        }

        /// <summary>Replace the selection with a single node.</summary>
        public void SelectNode(DfmNode node)
        {
            if (node == null) return;
            node = Resolve(node);
            _selection.Clear();
            _selection.Add(node);
            Selected = node;
        }

        /// <summary>Add a node to the selection (Shift-click).</summary>
        public void AddToSelection(DfmNode node)
        {
            if (node == null || node == Root) return;
            node = Resolve(node);
            if (_selection.Count == 1 && _selection[0] == Root)
                _selection.Clear();
            if (!_selection.Contains(node)) _selection.Add(node);
            Selected = node;
        }

        /// <summary>Toggle a node in the selection (Ctrl-click).</summary>
        public void ToggleSelection(DfmNode node)
        {
            if (node == null || node == Root) return;
            node = Resolve(node);
            if (_selection.Contains(node))
            {
                _selection.Remove(node);
                if (_selection.Count == 0) _selection.Add(Root);
                Selected = _selection[_selection.Count - 1];
            }
            else
            {
                AddToSelection(node);
            }
        }

        /// <summary>Select every component below the root.</summary>
        public void SelectAll()
        {
            _selection.Clear();
            CollectDescendants(Root, _selection);
            if (_selection.Count == 0) _selection.Add(Root);
            Selected = _selection[_selection.Count - 1];
        }

        private static void CollectDescendants(DfmNode parent,
            List<DfmNode> into)
        {
            foreach (DfmNode child in parent.Children)
            {
                into.Add(child);
                CollectDescendants(child, into);
            }
        }

        /// <summary>
        /// Rubber-band selection: children of parent whose bounds
        /// intersect the rectangle (parent coordinates). With
        /// additive, they join the current selection instead of
        /// replacing it. Returns how many nodes the band caught.
        /// </summary>
        public int SelectInRectangle(DfmNode parent, int x, int y,
            int width, int height, bool additive)
        {
            if (parent == null) parent = Root;
            if (width < 0) { x += width; width = -width; }
            if (height < 0) { y += height; height = -height; }
            var caught = new List<DfmNode>();
            foreach (DfmNode child in parent.Children)
            {
                int left = IntProp(child, "Left", 0);
                int top = IntProp(child, "Top", 0);
                int w = IntProp(child, "Width", DefaultWidth(child));
                int h = IntProp(child, "Height", DefaultHeight(child));
                if (left < x + width && left + w > x &&
                    top < y + height && top + h > y)
                    caught.Add(child);
            }
            if (!additive)
            {
                _selection.Clear();
                if (caught.Count == 0) _selection.Add(Root);
            }
            else if (_selection.Count == 1 && _selection[0] == Root &&
                     caught.Count > 0)
            {
                _selection.Clear();
            }
            foreach (DfmNode node in caught)
                if (!_selection.Contains(node)) _selection.Add(node);
            Selected = _selection[_selection.Count - 1];
            return caught.Count;
        }

        /// <summary>
        /// Selected nodes that editing applies to: no root, and no
        /// node whose ancestor is also selected.
        /// </summary>
        public List<DfmNode> EffectiveSelection()
        {
            var result = new List<DfmNode>();
            foreach (DfmNode node in _selection)
            {
                if (node == Root) continue;
                bool ancestorSelected = false;
                DfmNode parent = ParentOf(node);
                while (parent != null && parent != Root)
                {
                    if (_selection.Contains(parent))
                    {
                        ancestorSelected = true;
                        break;
                    }
                    parent = ParentOf(parent);
                }
                if (!ancestorSelected) result.Add(node);
            }
            return result;
        }

        /// <summary>Parent node of a component, or null for the root.</summary>
        public DfmNode ParentOf(DfmNode node)
        {
            return FindParent(Root, node);
        }

        private static DfmNode FindParent(DfmNode parent, DfmNode target)
        {
            foreach (DfmNode child in parent.Children)
            {
                if (child == target) return parent;
                DfmNode found = FindParent(child, target);
                if (found != null) return found;
            }
            return null;
        }

        // ---- bounds helpers ----

        public static int IntProp(DfmNode node, string name, int fallback)
        {
            string raw = node.GetProperty(name);
            int value;
            return raw != null && int.TryParse(raw.Trim(), out value)
                ? value : fallback;
        }

        private static int DefaultWidth(DfmNode node)
        {
            ControlInfo info = ControlCatalog.Find(node.ClassName);
            return info != null ? info.DefaultWidth : 75;
        }

        private static int DefaultHeight(DfmNode node)
        {
            ControlInfo info = ControlCatalog.Find(node.ClassName);
            return info != null ? info.DefaultHeight : 25;
        }

        public bool IsLocked(DfmNode node)
        {
            if (node == null || node == Root) return false;
            string raw = node.GetProperty("Locked");
            return raw != null && string.Equals(raw.Trim(), "True",
                StringComparison.OrdinalIgnoreCase);
        }

        private List<DfmNode> MovableSelection()
        {
            var result = new List<DfmNode>();
            foreach (DfmNode node in EffectiveSelection())
                if (!IsLocked(node)) result.Add(node);
            return result;
        }

        // ---- undo/redo ----

        public bool CanUndo { get { return _undo.Count > 0; } }
        public bool CanRedo { get { return _redo.Count > 0; } }

        /// <summary>
        /// Start a gesture transaction: mutations until the matching
        /// EndTransaction record a single undo step (a drag is one
        /// step, not one per mouse move).
        /// </summary>
        public void BeginTransaction()
        {
            if (_transactionDepth == 0) _transactionRecorded = false;
            _transactionDepth++;
        }

        public void EndTransaction()
        {
            if (_transactionDepth == 0) return;
            _transactionDepth--;
            if (_transactionDepth == 0 && _transactionRecorded &&
                _undo.Count > 0 &&
                _undo[_undo.Count - 1].Dfm == DfmModel.Serialize(Root))
            {
                // Gesture changed nothing; drop the empty step.
                _undo.RemoveAt(_undo.Count - 1);
            }
        }

        private Snapshot TakeSnapshot()
        {
            var names = new List<string>();
            foreach (DfmNode node in _selection) names.Add(node.Name);
            return new Snapshot
            {
                Dfm = DfmModel.Serialize(Root),
                SelectionNames = names,
                Modified = Modified
            };
        }

        private void RecordUndo()
        {
            if (_transactionDepth > 0)
            {
                if (_transactionRecorded) return;
                _transactionRecorded = true;
            }
            _undo.Add(TakeSnapshot());
            if (_undo.Count > MaxUndoSteps) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private void Restore(Snapshot snapshot)
        {
            Root = DfmModel.Parse(snapshot.Dfm);
            Modified = snapshot.Modified;
            _selection.Clear();
            foreach (string name in snapshot.SelectionNames)
            {
                DfmNode node = Root.Find(name);
                if (node != null && !_selection.Contains(node))
                    _selection.Add(node);
            }
            if (_selection.Count == 0) _selection.Add(Root);
            Selected = _selection[_selection.Count - 1];
        }

        public bool Undo()
        {
            if (_undo.Count == 0) return false;
            Snapshot snapshot = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _redo.Add(TakeSnapshot());
            Restore(snapshot);
            Modified = true;
            return true;
        }

        public bool Redo()
        {
            if (_redo.Count == 0) return false;
            Snapshot snapshot = _redo[_redo.Count - 1];
            _redo.RemoveAt(_redo.Count - 1);
            _undo.Add(TakeSnapshot());
            Restore(snapshot);
            Modified = true;
            return true;
        }

        // ---- add / move / resize / delete ----

        public DfmNode AddControl(string className)
        {
            return AddControl(Root, className, 16, 16);
        }

        public DfmNode AddControl(string className, int left, int top)
        {
            return AddControl(Root, className, left, top);
        }

        /// <summary>
        /// Add a component of a catalog class under a parent node
        /// (the form root or a container) at the given position.
        /// The name is made unique (Button1, Button2, ...).
        /// </summary>
        public DfmNode AddControl(DfmNode parent, string className,
            int left, int top)
        {
            ControlInfo info = ControlCatalog.Find(className);
            if (info == null)
                throw new ArgumentException(
                    "Unknown control class: " + className);
            if (parent == null) parent = Root;
            RecordUndo();
            var node = new DfmNode();
            node.ClassName = className;
            node.Name = UniqueName(className);
            node.SetProperty("Left", Snap(left).ToString());
            node.SetProperty("Top", Snap(top).ToString());
            node.SetProperty("Width", info.DefaultWidth.ToString());
            node.SetProperty("Height", info.DefaultHeight.ToString());
            if (info.HasCaption)
                node.SetProperty("Caption", "'" + node.Name + "'");
            parent.Children.Add(node);
            SelectNode(node);
            Modified = true;
            return node;
        }

        /// <summary>
        /// Move the primary selection to an absolute position; the
        /// rest of the selection follows by the same delta. Locked
        /// components stay put.
        /// </summary>
        public void MoveSelected(int left, int top)
        {
            if (Selected == null || Selected == Root ||
                IsLocked(Selected)) return;
            int dx = Snap(left) - IntProp(Selected, "Left", 0);
            int dy = Snap(top) - IntProp(Selected, "Top", 0);
            MoveSelectionBy(dx, dy, false);
        }

        /// <summary>Move the whole selection by a delta.</summary>
        public void MoveSelectionBy(int dx, int dy)
        {
            MoveSelectionBy(dx, dy, true);
        }

        private void MoveSelectionBy(int dx, int dy, bool snapPrimary)
        {
            List<DfmNode> movable = MovableSelection();
            if (movable.Count == 0 || (dx == 0 && dy == 0)) return;
            if (snapPrimary && SnapEnabled && Selected != Root &&
                movable.Contains(Selected))
            {
                dx = Snap(IntProp(Selected, "Left", 0) + dx) -
                    IntProp(Selected, "Left", 0);
                dy = Snap(IntProp(Selected, "Top", 0) + dy) -
                    IntProp(Selected, "Top", 0);
                if (dx == 0 && dy == 0) return;
            }
            RecordUndo();
            foreach (DfmNode node in movable)
            {
                node.SetProperty("Left",
                    Math.Max(0, IntProp(node, "Left", 0) + dx)
                        .ToString());
                node.SetProperty("Top",
                    Math.Max(0, IntProp(node, "Top", 0) + dy)
                        .ToString());
            }
            Modified = true;
        }

        public void ResizeSelected(int width, int height)
        {
            if (Selected == null || IsLocked(Selected)) return;
            SetSelectedBounds(IntProp(Selected, "Left", 0),
                IntProp(Selected, "Top", 0), width, height);
        }

        /// <summary>
        /// Set the primary selection's bounds (8-direction handles
        /// move Left/Top as well as Width/Height).
        /// </summary>
        public void SetSelectedBounds(int left, int top,
            int width, int height)
        {
            if (Selected == null || IsLocked(Selected)) return;
            RecordUndo();
            if (Selected != Root)
            {
                Selected.SetProperty("Left",
                    Math.Max(0, Snap(left)).ToString());
                Selected.SetProperty("Top",
                    Math.Max(0, Snap(top)).ToString());
            }
            Selected.SetProperty("Width",
                Math.Max(GridSize, Snap(width)).ToString());
            Selected.SetProperty("Height",
                Math.Max(GridSize, Snap(height)).ToString());
            Modified = true;
        }

        /// <summary>
        /// Set a property on the primary selection. The value is raw
        /// DFM text (numbers plain, strings quoted, booleans
        /// True/False).
        /// </summary>
        public void SetSelectedProperty(string name, string rawValue)
        {
            if (Selected == null || string.IsNullOrEmpty(name)) return;
            RecordUndo();
            Selected.SetProperty(name, rawValue ?? "");
            Modified = true;
        }

        /// <summary>Set a property on every selected component.</summary>
        public void SetPropertyForSelection(string name, string rawValue)
        {
            if (string.IsNullOrEmpty(name)) return;
            List<DfmNode> targets = EffectiveSelection();
            if (targets.Count == 0)
            {
                SetSelectedProperty(name, rawValue);
                return;
            }
            RecordUndo();
            foreach (DfmNode node in targets)
                node.SetProperty(name, rawValue ?? "");
            Modified = true;
        }

        /// <summary>
        /// Remove a property from every selected component (the
        /// inspector uses this when a value returns to its
        /// catalog default, like Delphi does).
        /// </summary>
        public void RemovePropertyForSelection(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            List<DfmNode> targets = EffectiveSelection();
            if (targets.Count == 0 && Selected != null)
                targets = new List<DfmNode> { Selected };
            bool any = false;
            foreach (DfmNode node in targets)
                if (node.GetProperty(name) != null) any = true;
            if (!any) return;
            RecordUndo();
            foreach (DfmNode node in targets)
                node.RemoveProperty(name);
            Modified = true;
        }

        /// <summary>
        /// Wire (or, with an empty handler name, unwire) an event
        /// on the primary selection: OnClick = Button1Click in
        /// the DFM. Returns false for an invalid handler name.
        /// </summary>
        public bool SetEventHandler(string eventName,
            string handlerName)
        {
            if (Selected == null ||
                string.IsNullOrEmpty(eventName)) return false;
            handlerName = (handlerName ?? "").Trim();
            if (handlerName.Length > 0 &&
                !IsIdentifier(handlerName)) return false;
            string current = Selected.GetProperty(eventName);
            if (handlerName.Length == 0 && current == null)
                return true;
            if (string.Equals(current, handlerName,
                    StringComparison.OrdinalIgnoreCase))
                return true;
            RecordUndo();
            if (handlerName.Length == 0)
                Selected.RemoveProperty(eventName);
            else
                Selected.SetProperty(eventName, handlerName);
            Modified = true;
            return true;
        }

        /// <summary>Valid Pascal identifier (handler names).</summary>
        public static bool IsIdentifier(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            if (!(char.IsLetter(name[0]) || name[0] == '_'))
                return false;
            for (int i = 1; i < name.Length; i++)
                if (!(char.IsLetterOrDigit(name[i]) ||
                      name[i] == '_'))
                    return false;
            return true;
        }

        /// <summary>
        /// Rename the selected component. Returns false when the name
        /// is empty or already used by another component.
        /// </summary>
        public bool RenameSelected(string newName)
        {
            if (Selected == null || string.IsNullOrEmpty(newName))
                return false;
            newName = newName.Trim();
            DfmNode existing = Root.Find(newName);
            if (existing != null && existing != Selected) return false;
            if (Selected.Name == newName) return true;
            RecordUndo();
            Selected.Name = newName;
            Modified = true;
            return true;
        }

        /// <summary>Delete the selection (locked components stay).</summary>
        public bool DeleteSelected()
        {
            List<DfmNode> targets = MovableSelection();
            if (targets.Count == 0) return false;
            DfmNode fallback = ParentOf(Selected) ?? Root;
            RecordUndo();
            bool removed = false;
            foreach (DfmNode node in targets)
            {
                DfmNode parent = ParentOf(node);
                if (parent != null && parent.Children.Remove(node))
                    removed = true;
            }
            if (removed)
            {
                // The fallback may itself have been deleted.
                if (fallback != Root && ParentOf(fallback) == null)
                    fallback = Root;
                SelectNode(fallback);
                Modified = true;
            }
            return removed;
        }

        // ---- align / size / distribute ----

        private DfmNode AlignReference(List<DfmNode> movable)
        {
            if (Selected != null && Selected != Root &&
                EffectiveSelection().Contains(Selected))
                return Selected;
            return movable.Count > 0 ? movable[0] : null;
        }

        /// <summary>
        /// Align the selection to the primary component's edge or
        /// center. Needs at least two movable components.
        /// </summary>
        public bool AlignSelection(AlignMode mode)
        {
            List<DfmNode> movable = MovableSelection();
            DfmNode reference = AlignReference(movable);
            if (reference == null || movable.Count < 2) return false;
            int refLeft = IntProp(reference, "Left", 0);
            int refTop = IntProp(reference, "Top", 0);
            int refWidth = IntProp(reference, "Width",
                DefaultWidth(reference));
            int refHeight = IntProp(reference, "Height",
                DefaultHeight(reference));
            RecordUndo();
            foreach (DfmNode node in movable)
            {
                if (node == reference) continue;
                int w = IntProp(node, "Width", DefaultWidth(node));
                int h = IntProp(node, "Height", DefaultHeight(node));
                switch (mode)
                {
                    case AlignMode.Left:
                        node.SetProperty("Left", refLeft.ToString());
                        break;
                    case AlignMode.Center:
                        node.SetProperty("Left",
                            Math.Max(0, refLeft + (refWidth - w) / 2)
                                .ToString());
                        break;
                    case AlignMode.Right:
                        node.SetProperty("Left",
                            Math.Max(0, refLeft + refWidth - w)
                                .ToString());
                        break;
                    case AlignMode.Top:
                        node.SetProperty("Top", refTop.ToString());
                        break;
                    case AlignMode.Middle:
                        node.SetProperty("Top",
                            Math.Max(0, refTop + (refHeight - h) / 2)
                                .ToString());
                        break;
                    case AlignMode.Bottom:
                        node.SetProperty("Top",
                            Math.Max(0, refTop + refHeight - h)
                                .ToString());
                        break;
                }
            }
            Modified = true;
            return true;
        }

        /// <summary>Make the selection the primary's width/height.</summary>
        public bool MakeSameSize(bool width, bool height)
        {
            List<DfmNode> movable = MovableSelection();
            DfmNode reference = AlignReference(movable);
            if (reference == null || movable.Count < 2 ||
                (!width && !height)) return false;
            RecordUndo();
            foreach (DfmNode node in movable)
            {
                if (node == reference) continue;
                if (width)
                    node.SetProperty("Width",
                        IntProp(reference, "Width",
                            DefaultWidth(reference)).ToString());
                if (height)
                    node.SetProperty("Height",
                        IntProp(reference, "Height",
                            DefaultHeight(reference)).ToString());
            }
            Modified = true;
            return true;
        }

        /// <summary>
        /// Equalize the gaps between three or more components along
        /// one axis; the outermost two stay fixed.
        /// </summary>
        public bool DistributeSelection(bool horizontal)
        {
            List<DfmNode> movable = MovableSelection();
            if (movable.Count < 3) return false;
            string posName = horizontal ? "Left" : "Top";
            movable.Sort(delegate(DfmNode a, DfmNode b)
            {
                return IntProp(a, posName, 0)
                    .CompareTo(IntProp(b, posName, 0));
            });
            int SizeOf(DfmNode node)
            {
                return horizontal
                    ? IntProp(node, "Width", DefaultWidth(node))
                    : IntProp(node, "Height", DefaultHeight(node));
            }
            int start = IntProp(movable[0], posName, 0);
            DfmNode last = movable[movable.Count - 1];
            int end = IntProp(last, posName, 0) + SizeOf(last);
            int totalSize = 0;
            foreach (DfmNode node in movable) totalSize += SizeOf(node);
            double gap = (end - start - totalSize) /
                (double)(movable.Count - 1);
            RecordUndo();
            double cursor = start;
            foreach (DfmNode node in movable)
            {
                node.SetProperty(posName,
                    ((int)Math.Round(cursor)).ToString());
                cursor += SizeOf(node) + gap;
            }
            Modified = true;
            return true;
        }

        // ---- lock / z-order ----

        /// <summary>
        /// Lock the selection, or unlock it when everything selected
        /// is already locked. Locked components cannot move, resize,
        /// align, or be deleted.
        /// </summary>
        public bool ToggleLockSelection()
        {
            List<DfmNode> targets = EffectiveSelection();
            if (targets.Count == 0) return false;
            bool lockAll = false;
            foreach (DfmNode node in targets)
                if (!IsLocked(node)) lockAll = true;
            RecordUndo();
            foreach (DfmNode node in targets)
                node.SetProperty("Locked", lockAll ? "True" : "False");
            Modified = true;
            return true;
        }

        public bool BringSelectionToFront()
        {
            return ReorderSelection(true);
        }

        public bool SendSelectionToBack()
        {
            return ReorderSelection(false);
        }

        private bool ReorderSelection(bool toFront)
        {
            List<DfmNode> targets = EffectiveSelection();
            if (targets.Count == 0) return false;
            RecordUndo();
            // Group by parent, preserving relative order.
            var parents = new List<DfmNode>();
            foreach (DfmNode node in targets)
            {
                DfmNode parent = ParentOf(node);
                if (parent != null && !parents.Contains(parent))
                    parents.Add(parent);
            }
            foreach (DfmNode parent in parents)
            {
                var moving = new List<DfmNode>();
                foreach (DfmNode child in parent.Children)
                    if (targets.Contains(child)) moving.Add(child);
                foreach (DfmNode node in moving)
                    parent.Children.Remove(node);
                if (toFront)
                    parent.Children.AddRange(moving);
                else
                    parent.Children.InsertRange(0, moving);
            }
            Modified = true;
            return true;
        }

        // ---- clipboard ----

        /// <summary>
        /// Serialize the selection as a designer clipboard fragment
        /// (marker line + DFM text under a dummy root), or null when
        /// nothing copyable is selected.
        /// </summary>
        public string CopySelection()
        {
            List<DfmNode> targets = EffectiveSelection();
            if (targets.Count == 0) return null;
            var holder = new DfmNode();
            holder.Name = "Clipboard";
            holder.ClassName = "TForm";
            foreach (DfmNode node in targets)
                holder.Children.Add(CloneNode(node));
            return ClipboardMarker + "\r\n" +
                DfmModel.Serialize(holder);
        }

        /// <summary>Copy, then delete the unlocked selection.</summary>
        public string CutSelection()
        {
            string text = CopySelection();
            if (text == null) return null;
            BeginTransaction();
            DeleteSelected();
            EndTransaction();
            return text;
        }

        /// <summary>
        /// Paste a clipboard fragment into the selected container
        /// (or the primary's parent, or the form). Names are made
        /// unique, the pasted group is offset by one grid step and
        /// becomes the selection. Returns the pasted count, 0 when
        /// the text is not a designer fragment.
        /// </summary>
        public int Paste(string clipboardText)
        {
            if (string.IsNullOrEmpty(clipboardText) ||
                !clipboardText.StartsWith(ClipboardMarker))
                return 0;
            DfmNode holder;
            try
            {
                holder = DfmModel.Parse(
                    clipboardText.Substring(ClipboardMarker.Length));
            }
            catch
            {
                return 0;
            }
            if (holder.Children.Count == 0) return 0;
            DfmNode parent = Selected != null &&
                Selected != Root && IsContainerClass(Selected.ClassName)
                ? Selected
                : (ParentOf(Selected) ?? Root);
            RecordUndo();
            var pasted = new List<DfmNode>();
            foreach (DfmNode child in holder.Children)
            {
                DfmNode node = CloneNode(child);
                RenameTreeUnique(node);
                node.SetProperty("Left",
                    (IntProp(node, "Left", 0) + GridSize * 2).ToString());
                node.SetProperty("Top",
                    (IntProp(node, "Top", 0) + GridSize * 2).ToString());
                parent.Children.Add(node);
                pasted.Add(node);
            }
            _selection.Clear();
            _selection.AddRange(pasted);
            Selected = pasted[pasted.Count - 1];
            Modified = true;
            return pasted.Count;
        }

        /// <summary>Duplicate the selection in place (Ctrl+D).</summary>
        public bool DuplicateSelection()
        {
            string text = CopySelection();
            if (text == null) return false;
            BeginTransaction();
            int count = Paste(text);
            EndTransaction();
            return count > 0;
        }

        private static bool IsContainerClass(string className)
        {
            return className == "TPanel" || className == "TGroupBox" ||
                className == "TPageControl" || className == "TTabSheet" ||
                className == "TFrame" || className == "TScrollBox";
        }

        private static DfmNode CloneNode(DfmNode node)
        {
            var holder = new DfmNode();
            holder.Name = "Holder";
            holder.ClassName = "TForm";
            holder.Children.Add(node);
            DfmNode parsed = DfmModel.Parse(DfmModel.Serialize(holder));
            return parsed.Children[0];
        }

        private void RenameTreeUnique(DfmNode node)
        {
            if (Root.Find(node.Name) != null)
                node.Name = UniqueName(node.ClassName);
            foreach (DfmNode child in node.Children)
                RenameTreeUnique(child);
        }

        private string UniqueName(string className)
        {
            string baseName = className.StartsWith("T")
                ? className.Substring(1) : className;
            for (int i = 1; ; i++)
            {
                string candidate = baseName + i;
                if (Root.Find(candidate) == null) return candidate;
            }
        }
    }
}
