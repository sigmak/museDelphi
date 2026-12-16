using System;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.Core
{
    /// <summary>
    /// Headless designer session over a DFM model: selection, add,
    /// move, delete, save. No WinForms dependency, so it can be tested
    /// anywhere. The canvas itself is future work.
    /// </summary>
    public class DesignerSession
    {
        public DfmNode Root { get; private set; }
        public DfmNode Selected { get; private set; }
        public bool Modified { get; private set; }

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

        public string Save()
        {
            Modified = false;
            return DfmModel.Serialize(Root);
        }

        public bool Select(string name)
        {
            DfmNode node = Root.Find(name);
            if (node == null) return false;
            Selected = node;
            return true;
        }

        public DfmNode AddControl(string className)
        {
            ControlInfo info = ControlCatalog.Find(className);
            if (info == null)
                throw new ArgumentException("Unknown control class: " + className);
            var node = new DfmNode();
            node.ClassName = className;
            node.Name = UniqueName(className);
            node.SetProperty("Left", "16");
            node.SetProperty("Top", "16");
            node.SetProperty("Width", info.DefaultWidth.ToString());
            node.SetProperty("Height", info.DefaultHeight.ToString());
            if (info.HasCaption)
                node.SetProperty("Caption", "'" + node.Name + "'");
            Root.Children.Add(node);
            Selected = node;
            Modified = true;
            return node;
        }

        public void MoveSelected(int left, int top)
        {
            if (Selected == null || Selected == Root) return;
            Selected.SetProperty("Left", left.ToString());
            Selected.SetProperty("Top", top.ToString());
            Modified = true;
        }

        public bool DeleteSelected()
        {
            if (Selected == null || Selected == Root) return false;
            bool removed = Remove(Root, Selected);
            if (removed)
            {
                Selected = Root;
                Modified = true;
            }
            return removed;
        }

        private static bool Remove(DfmNode parent, DfmNode target)
        {
            if (parent.Children.Remove(target)) return true;
            foreach (DfmNode child in parent.Children)
                if (Remove(child, target)) return true;
            return false;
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
