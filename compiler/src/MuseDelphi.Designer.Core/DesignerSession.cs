using System;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.Core
{
    /// <summary>
    /// Headless designer session over a DFM model: selection, add,
    /// move, resize, delete, property editing, save. No WinForms
    /// dependency, so it can be tested anywhere; the canvas in
    /// MuseDelphi.Designer.UI drives this API.
    ///
    /// Save() always returns text DFM. A binary DFM opened with
    /// OpenBytes is therefore saved back as text DFM (the model is
    /// the same; binary property data serializes as {hex}).
    /// </summary>
    public class DesignerSession
    {
        /// <summary>Grid snap step in pixels (Delphi default is 8).</summary>
        public const int GridSize = 8;

        public DfmNode Root { get; private set; }
        public DfmNode Selected { get; private set; }
        public bool Modified { get; private set; }
        public bool SnapEnabled = true;

        public DesignerSession(DfmNode root)
        {
            Root = root ?? throw new ArgumentNullException(nameof(root));
            Selected = root;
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

        public bool Select(string name)
        {
            DfmNode node = Root.Find(name);
            if (node == null) return false;
            Selected = node;
            return true;
        }

        public void SelectNode(DfmNode node)
        {
            if (node != null) Selected = node;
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
            Selected = node;
            Modified = true;
            return node;
        }

        public void MoveSelected(int left, int top)
        {
            if (Selected == null || Selected == Root) return;
            Selected.SetProperty("Left", Snap(left).ToString());
            Selected.SetProperty("Top", Snap(top).ToString());
            Modified = true;
        }

        public void ResizeSelected(int width, int height)
        {
            if (Selected == null) return;
            if (width < GridSize) width = GridSize;
            if (height < GridSize) height = GridSize;
            Selected.SetProperty("Width", Snap(width).ToString());
            Selected.SetProperty("Height", Snap(height).ToString());
            Modified = true;
        }

        /// <summary>
        /// Set a property on the selected node. The value is raw DFM
        /// text (numbers plain, strings quoted, booleans True/False).
        /// </summary>
        public void SetSelectedProperty(string name, string rawValue)
        {
            if (Selected == null || string.IsNullOrEmpty(name)) return;
            Selected.SetProperty(name, rawValue ?? "");
            Modified = true;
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
            Selected.Name = newName;
            Modified = true;
            return true;
        }

        public bool DeleteSelected()
        {
            if (Selected == null || Selected == Root) return false;
            DfmNode parent = ParentOf(Selected);
            bool removed = parent != null &&
                parent.Children.Remove(Selected);
            if (removed)
            {
                Selected = parent;
                Modified = true;
            }
            return removed;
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
