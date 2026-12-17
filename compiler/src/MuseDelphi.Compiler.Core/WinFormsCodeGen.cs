using System;
using System.Collections.Generic;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// DFM model -> InitializeComponent C# code. The VCL wrapper
    /// controls in MuseDelphi.Vcl, the DB components in
    /// MuseDelphi.Db, frame classes (inline nodes / TFrame
    /// descendants), and third-party classes with a shim mapping
    /// (musedelphic.shims.json, see Shims.cs) are created; unknown
    /// component classes without a mapping become TODO comments.
    ///
    /// Form inheritance: the generated class keeps the Delphi base
    /// class, so the base constructor has already created the
    /// inherited components. An `inherited` node here therefore only
    /// applies its property overrides to the existing field; it is
    /// neither recreated nor re-parented. An `inline` frame node
    /// creates the frame instance, and its `inherited` children apply
    /// overrides through the frame field (this.Frame1.Button1).
    /// Component-reference properties (DataSet, Connection, Menu,
    /// ...) and Active/Connected are deferred to the end of
    /// InitializeComponent, like Delphi's reference fixups, so a
    /// reference to a component declared later in the DFM and an
    /// Active=True that needs its Connection both work.
    /// </summary>
    public static class WinFormsCodeGen
    {
        private static readonly HashSet<string> KnownControls =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "TButton", "TEdit", "TLabel", "TMemo", "TCheckBox", "TPanel",
                "TGroupBox", "TRadioButton", "TComboBox", "TListBox",
                "TImage", "TShape", "TBevel", "TStaticText",
                "TProgressBar", "TTrackBar", "TUpDown", "TDateTimePicker",
                "TPageControl", "TTabSheet", "TTimer",
                "TMainMenu", "TMenuItem", "TPopupMenu",
                "TOpenDialog", "TSaveDialog",
                "TStringGrid", "TDrawGrid", "TDBGrid", "TDBEdit",
                "TDBText", "TDBNavigator", "TTreeView", "TListView"
            };

        // DB components (MuseDelphi.Db): created as fields of the
        // form/frame/data module, never added to a Controls
        // collection. This is what makes a data module DFM (and DB
        // components dropped on a form) generate working code.
        private static readonly HashSet<string> DbComponents =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "TClientDataSet", "TDataSource", "TADOConnection",
                "TADOQuery", "TADOTable", "TADODataSet", "TADOCommand"
            };

        // Non-visual components: created as fields, but never
        // added to a Controls collection (they are not Controls).
        private static readonly HashSet<string> NonVisual =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "TTimer", "TPopupMenu", "TOpenDialog", "TSaveDialog",
                "TClientDataSet", "TDataSource", "TADOConnection",
                "TADOQuery", "TADOTable", "TADODataSet", "TADOCommand"
            };

        // Event properties that do not start with "On" (TDataSet).
        private static readonly HashSet<string> EventNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "AfterOpen", "BeforeClose", "AfterClose", "AfterScroll",
                "BeforeScroll", "BeforeInsert", "AfterInsert",
                "BeforeEdit", "AfterEdit", "BeforePost", "AfterPost",
                "BeforeDelete", "AfterDelete", "BeforeCancel",
                "AfterCancel"
            };

        public static bool IsKnownControl(string className)
        {
            return KnownControls.Contains(className) ||
                DbComponents.Contains(className);
        }

        private class GenState
        {
            public HashSet<string> Methods;
            public ProjectContext Context;
            public ClassDecl OwnerClass;
            public string RootKind; // form / frame / datamodule / null
            public HashSet<string> ComponentNames =
                new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public List<string> DeferredRefs = new List<string>();
            public List<string> DeferredConnected = new List<string>();
            public List<string> DeferredActive = new List<string>();
            // Newly created top-level visual controls, for the menu
            // offset in a derived form (inherited controls were
            // already shifted by the base InitializeComponent).
            public List<string> NewTopLevelVisual = new List<string>();
        }

        public static string GenerateInitializeComponent(
            DfmNode root, ICollection<string> methodNames)
        {
            return GenerateInitializeComponent(
                root, methodNames, null, null);
        }

        public static string GenerateInitializeComponent(
            DfmNode root, ICollection<string> methodNames,
            ProjectContext context, ClassDecl ownerClass)
        {
            var state = new GenState
            {
                Methods = new HashSet<string>(
                    methodNames ?? new List<string>(),
                    StringComparer.OrdinalIgnoreCase),
                Context = context,
                OwnerClass = ownerClass,
                RootKind = context != null
                    ? context.ClassKind(ownerClass ??
                        context.FindClass(root.ClassName))
                    : null
            };
            foreach (DfmNode child in root.Children)
                CollectComponentNames(state, child);

            var sb = new StringBuilder();
            sb.AppendLine("        private void InitializeComponent()");
            sb.AppendLine("        {");
            // A data module is a plain Component, not a Control:
            // it has no layout to suspend.
            bool isDataModule = state.RootKind == "datamodule";
            if (!isDataModule)
                sb.AppendLine("            this.SuspendLayout();");
            // Inherited children only mean "already created by the
            // base constructor" under an inherited root; a stray
            // inherited/inline flag under a plain object root (as in
            // synthetic DFMs) is treated as a normal component.
            foreach (DfmNode child in root.Children)
                GenerateControl(sb, state, child, "this",
                    root.ClassName, "this", root.Inherited, true);
            foreach (DfmProperty prop in root.Properties)
                GenerateProperty(sb, state, "this", root, prop, true);
            foreach (string line in state.DeferredRefs)
                sb.AppendLine(line);
            foreach (string line in state.DeferredConnected)
                sb.AppendLine(line);
            foreach (string line in state.DeferredActive)
                sb.AppendLine(line);
            GenerateMenuOffset(sb, state, root);
            if (!isDataModule)
                sb.AppendLine("            this.ResumeLayout(false);");
            sb.AppendLine("        }");
            return sb.ToString();
        }

        // Component names owned by this form/frame/data module.
        // Descendants of an inline/inherited frame belong to the
        // frame, not to the host, so they are not collected.
        private static void CollectComponentNames(
            GenState state, DfmNode node)
        {
            state.ComponentNames.Add(node.Name);
            if (node.Inline || IsFrameNode(state, node)) return;
            foreach (DfmNode child in node.Children)
                CollectComponentNames(state, child);
        }

        private static bool IsFrameNode(GenState state, DfmNode node)
        {
            if (node.Inline) return true;
            return state.Context != null &&
                state.Context.IsFrameClass(node.ClassName);
        }

        public static bool HasMainMenu(DfmNode root)
        {
            foreach (DfmNode child in root.Children)
                if (string.Equals(child.ClassName, "TMainMenu",
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            foreach (DfmProperty prop in root.Properties)
                if (string.Equals(prop.Name, "Menu",
                        StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        // Delphi control coordinates start below the menu bar; a
        // WinForms MenuStrip sits inside the client area and would
        // cover the top controls, so shift them down by the menu
        // height. In a derived form the base InitializeComponent
        // already shifted the inherited controls (and grew the form
        // height); only newly added top-level controls shift here,
        // and a Height override needs the menu height added back.
        private static void GenerateMenuOffset(
            StringBuilder sb, GenState state, DfmNode root)
        {
            bool ancestorMenu = state.Context != null &&
                state.OwnerClass != null &&
                state.Context.AncestorHasMainMenu(state.OwnerClass);
            bool inheritedMenuNode = false;
            bool introducesMenu = false;
            foreach (DfmNode child in root.Children)
            {
                if (!string.Equals(child.ClassName, "TMainMenu",
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                if (child.Inherited && root.Inherited)
                    inheritedMenuNode = true;
                else
                    introducesMenu = true;
            }
            foreach (DfmProperty prop in root.Properties)
                if (string.Equals(prop.Name, "Menu",
                        StringComparison.OrdinalIgnoreCase))
                    introducesMenu = true;

            if (!ancestorMenu && !inheritedMenuNode && introducesMenu)
            {
                sb.AppendLine("            if (this.MainMenuStrip != null)");
                sb.AppendLine("            {");
                sb.AppendLine("                int menuHeight = this.MainMenuStrip.Height;");
                sb.AppendLine("                foreach (System.Windows.Forms.Control c in this.Controls)");
                sb.AppendLine("                    if (c != this.MainMenuStrip) c.Top += menuHeight;");
                sb.AppendLine("                this.Height += menuHeight;");
                sb.AppendLine("            }");
                return;
            }
            if (!ancestorMenu && !inheritedMenuNode) return;
            bool heightOverridden =
                root.GetProperty("Height") != null;
            if (state.NewTopLevelVisual.Count == 0 && !heightOverridden)
                return;
            sb.AppendLine("            if (this.MainMenuStrip != null)");
            sb.AppendLine("            {");
            sb.AppendLine("                int menuHeight = this.MainMenuStrip.Height;");
            foreach (string name in state.NewTopLevelVisual)
                sb.AppendLine("                this." + name +
                    ".Top += menuHeight;");
            if (heightOverridden)
                sb.AppendLine("                this.Height += menuHeight;");
            sb.AppendLine("            }");
        }

        private static void GenerateControl(
            StringBuilder sb, GenState state, DfmNode node,
            string parentExpr, string parentClass, string fieldPrefix,
            bool inheritedContext, bool isTopLevel)
        {
            bool isFrame = IsFrameNode(state, node);
            ShimMapping shim = state.Context == null
                ? null : state.Context.Shims.Find(node.ClassName);
            bool known = KnownControls.Contains(node.ClassName) ||
                DbComponents.Contains(node.ClassName) || isFrame ||
                shim != null;
            if (!known)
            {
                sb.AppendLine("            // TODO museDelphi: unsupported component " +
                    node.Name + ": " + node.ClassName);
                // Still surface known controls nested inside unknown
                // containers, which real binary DFMs are full of;
                // they attach to the parent.
                foreach (DfmNode child in node.Children)
                    GenerateControl(sb, state, child, parentExpr,
                        parentClass, fieldPrefix, inheritedContext,
                        isTopLevel);
                return;
            }

            bool inherited = node.Inherited && inheritedContext;
            // Fields of inherited components live where they were
            // declared: on the form (this.X), or on the frame
            // instance for a frame's components (this.Frame1.X).
            // New components are always fields of the host class.
            string self = inherited
                ? fieldPrefix + "." + node.Name
                : "this." + node.Name;
            if (!inherited)
                sb.AppendLine("            " + self + " = new " +
                    (shim != null ? shim.CSharpType : node.ClassName) +
                    "();");

            // Children first so properties referencing them
            // (TPageControl.ActivePage) resolve to created fields.
            // A frame's children are addressed through the frame
            // field; other containers keep the host field prefix
            // because Delphi component fields all live on the owner.
            string childFieldPrefix = isFrame ? self : fieldPrefix;
            bool childInheritedContext = inherited || isFrame;
            foreach (DfmNode child in node.Children)
                GenerateControl(sb, state, child, self, node.ClassName,
                    childFieldPrefix, childInheritedContext, false);

            // Items.Strings first: DFM order puts ItemIndex before
            // the items, and WinForms rejects SelectedIndex on an
            // empty combo/list box.
            foreach (DfmProperty prop in node.Properties)
                if (prop.Name.EndsWith(".Strings",
                        StringComparison.OrdinalIgnoreCase))
                    GenerateProperty(sb, state, self, node, prop, false);
            foreach (DfmProperty prop in node.Properties)
                if (!prop.Name.EndsWith(".Strings",
                        StringComparison.OrdinalIgnoreCase))
                    GenerateProperty(sb, state, self, node, prop, false);

            if (inherited) return; // already parented by the base/frame
            if (NonVisual.Contains(node.ClassName)) return;
            if (shim != null && !shim.Visual) return;
            if (string.Equals(parentClass, "TMainMenu",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(parentClass, "TPopupMenu",
                    StringComparison.OrdinalIgnoreCase))
                sb.AppendLine("            " + parentExpr + ".Items.Add(" + self + ");");
            else if (string.Equals(parentClass, "TMenuItem",
                    StringComparison.OrdinalIgnoreCase))
                sb.AppendLine("            " + parentExpr +
                    ".DropDownItems.Add(" + self + ");");
            else
                sb.AppendLine("            " + parentExpr + ".Controls.Add(" + self + ");");
            if (string.Equals(node.ClassName, "TMainMenu",
                    StringComparison.OrdinalIgnoreCase) &&
                parentExpr == "this")
                sb.AppendLine("            this.MainMenuStrip = " + self + ";");
            if (isTopLevel && parentExpr == "this" &&
                !string.Equals(node.ClassName, "TMainMenu",
                    StringComparison.OrdinalIgnoreCase))
                state.NewTopLevelVisual.Add(node.Name);
        }

        private static bool IsEventProperty(string name)
        {
            return name.StartsWith("On",
                    StringComparison.OrdinalIgnoreCase) ||
                EventNames.Contains(name);
        }

        private static void GenerateProperty(
            StringBuilder sb, GenState state, string target,
            DfmNode node, DfmProperty prop, bool isRoot)
        {
            string name = prop.Name;
            string value = prop.Value;

            if (IsEventProperty(name) && IsIdent(value))
            {
                if (string.Equals(value, "nil",
                        StringComparison.OrdinalIgnoreCase))
                {
                    // Clearing an inherited handler.
                    sb.AppendLine("            " + target + "." + name +
                        " = null;");
                }
                else if (state.Methods.Contains(value))
                    sb.AppendLine("            " + target + "." + name + " = " + value + ";");
                else
                    sb.AppendLine("            // TODO museDelphi: handler not found: " +
                        node.Name + "." + name + " = " + value);
                return;
            }

            // Items.Strings / Lines.Strings / SQL.Strings: string
            // list literal, one Add per item (text "( 'a' 'b' )" or
            // binary vaList).
            if (name.EndsWith(".Strings", StringComparison.OrdinalIgnoreCase))
            {
                string baseName = name.Substring(0, name.Length - ".Strings".Length);
                List<string> items = StringListItems(prop);
                if (items != null &&
                    (string.Equals(baseName, "Items",
                        StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(baseName, "Lines",
                        StringComparison.OrdinalIgnoreCase) ||
                     (string.Equals(baseName, "SQL",
                        StringComparison.OrdinalIgnoreCase) &&
                      DbComponents.Contains(node.ClassName))))
                {
                    foreach (string item in items)
                        sb.AppendLine("            " + target + "." + baseName +
                            ".Add(" + CodeGen.Quote(item) + ");");
                    return;
                }
            }

            // Component references stored as idents: Menu,
            // PopupMenu, ActivePage, and DB references (DataSet,
            // Connection, DataSource), including a data module
            // reference like DataModule1.ClientDataSet1. Deferred
            // to the end of InitializeComponent (reference fixup).
            string refProperty = ReferencePropertyName(name);
            if (refProperty != null &&
                (IsIdent(value) || IsDottedIdent(value)))
            {
                if (string.Equals(value, "nil",
                        StringComparison.OrdinalIgnoreCase))
                {
                    state.DeferredRefs.Add("            " + target + "." +
                        refProperty + " = null;");
                    return;
                }
                string valueExpr = null;
                if (IsDottedIdent(value))
                    valueExpr = value; // DataModule1.ClientDataSet1
                else if (state.ComponentNames.Contains(value))
                    valueExpr = "this." + value;
                if (valueExpr != null)
                {
                    state.DeferredRefs.Add("            " + target + "." +
                        refProperty + " = " + valueExpr + ";");
                    return;
                }
                // Unknown component name: fall through to TODO.
            }

            // Enum idents kept as strings on the wrapper/shim.
            if (IsIdent(value))
            {
                string lower = name.ToLowerInvariant();
                if (lower == "shape" || lower == "style" ||
                    lower == "viewstyle" || lower == "startofweek")
                {
                    string csIdentName = lower == "shape" ? "Shape"
                        : lower == "style" ? "Style"
                        : lower == "viewstyle" ? "ViewStyle"
                        : "StartOfWeek";
                    sb.AppendLine("            " + target + "." +
                        csIdentName + " = " +
                        CodeGen.Quote(value) + ";");
                    return;
                }
            }

            // Grid Options set: only goEditing/dgEditing is mapped
            // (to ReadOnly); the rest of the set is visual detail
            // DataGridView already approximates.
            if (string.Equals(name, "Options",
                    StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(node.ClassName, "TStringGrid",
                        StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(node.ClassName, "TDrawGrid",
                        StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(node.ClassName, "TDBGrid",
                        StringComparison.OrdinalIgnoreCase)))
            {
                bool editing = value.IndexOf("goEditing",
                        StringComparison.OrdinalIgnoreCase) >= 0 ||
                    value.IndexOf("dgEditing",
                        StringComparison.OrdinalIgnoreCase) >= 0;
                sb.AppendLine("            " + target + ".ReadOnly = " +
                    (editing ? "false" : "true") + ";");
                return;
            }

            // TDBNavigator VisibleButtons set, kept as text.
            if (string.Equals(name, "VisibleButtons",
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(node.ClassName, "TDBNavigator",
                    StringComparison.OrdinalIgnoreCase))
            {
                sb.AppendLine("            " + target +
                    ".VisibleButtons = " + CodeGen.Quote(value) + ";");
                return;
            }

            // Non-visual components have no geometry in WinForms;
            // Delphi stores design-time Left/Top for them anyway.
            // The same holds for a data module root and for a
            // shim declared "visual": false.
            ShimMapping shim = state.Context == null
                ? null : state.Context.Shims.Find(node.ClassName);
            if (NonVisual.Contains(node.ClassName) ||
                (shim != null && !shim.Visual) ||
                (isRoot && state.RootKind == "datamodule"))
            {
                string lower = name.ToLowerInvariant();
                if (lower == "left" || lower == "top" ||
                    lower == "width" || lower == "height" ||
                    lower == "taborder" || lower == "visible")
                    return;
            }

            string csName = DbComponents.Contains(node.ClassName)
                ? MapDbPropertyName(name)
                : isRoot && state.RootKind == "datamodule"
                    ? (string.Equals(name, "Name",
                        StringComparison.OrdinalIgnoreCase)
                        ? "Name" : null)
                    : MapPropertyName(name);
            string csValue = ConvertValue(prop);
            if (csName == null || csValue == null)
            {
                // Truncate: binary data (Glyph.Data etc.) would
                // otherwise dump kilobytes of hex into a comment.
                string shown = value.Length > 60
                    ? value.Substring(0, 60) + "..." : value;
                sb.AppendLine("            // TODO museDelphi: skipped " +
                    node.Name + "." + name + " = " + shown);
                return;
            }
            // Active/Connected open the dataset/connection; defer
            // them until after the reference fixups so Connection
            // and SQL are in place, whatever the DFM order was.
            if (csName == "Connected")
                state.DeferredConnected.Add("            " + target + "." +
                    csName + " = " + csValue + ";");
            else if (csName == "Active")
                state.DeferredActive.Add("            " + target + "." +
                    csName + " = " + csValue + ";");
            else
                sb.AppendLine("            " + target + "." + csName + " = " + csValue + ";");
        }

        private static string ReferencePropertyName(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "menu": return "MainMenuStrip";
                case "popupmenu": return "ContextMenuStrip";
                case "activepage": return "SelectedTab";
                case "dataset": return "DataSet";
                case "connection": return "Connection";
                case "datasource": return "DataSource";
                default: return null;
            }
        }

        // Whitelist for DB components: only properties that exist
        // on the MuseDelphi.Db classes are generated, the rest
        // (Provider, MasterFields, FileName, ...) become TODOs.
        private static string MapDbPropertyName(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "name": return "Name";
                case "active": return "Active";
                case "connected": return "Connected";
                case "connectionstring": return "ConnectionString";
                case "commandtext": return "CommandText";
                case "tablename": return "TableName";
                case "filter": return "Filter";
                case "filtered": return "Filtered";
                case "loginprompt": return "LoginPrompt";
                case "enabled": return "Enabled";
                case "autoedit": return "AutoEdit";
                default: return null;
            }
        }

        private static bool IsDottedIdent(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            string[] parts = value.Split('.');
            if (parts.Length < 2) return false;
            foreach (string part in parts)
                if (!IsIdent(part)) return false;
            return true;
        }

        private static string MapPropertyName(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "caption": return "Caption";
                case "text": return "Text";
                case "left": return "Left";
                case "top": return "Top";
                case "width": return "Width";
                case "height": return "Height";
                case "name": return "Name";
                case "visible": return "Visible";
                case "enabled": return "Enabled";
                case "checked": return "Checked";
                case "taborder": return "TabIndex";
                case "readonly": return "ReadOnly";
                case "maxlength": return "MaxLength";
                case "itemindex": return "ItemIndex";
                case "position": return "Position";
                case "min": return "Min";
                case "max": return "Max";
                case "interval": return "Interval";
                case "filter": return "Filter";
                case "title": return "Title";
                case "filename": return "FileName";
                case "initialdir": return "InitialDir";
                case "defaultext": return "DefaultExt";
                case "activepageindex": return "ActivePageIndex";
                case "step": return "Step";
                case "increment": return "Increment";
                case "frequency": return "Frequency";
                case "stretch": return "Stretch";
                case "center": return "Center";
                case "sorted": return "Sorted";
                case "itemheight": return "ItemHeight";
                case "multiselect": return "MultiSelect";
                case "colcount": return "ColCount";
                case "rowcount": return "RowCount";
                case "fixedcols": return "FixedCols";
                case "fixedrows": return "FixedRows";
                case "defaultcolwidth": return "DefaultColWidth";
                case "defaultrowheight": return "DefaultRowHeight";
                case "datafield": return "DataField";
                // Shim-pack properties (Samples TSpinEdit/TCalendar
                // and similar third-party controls). Date-valued
                // properties (CalendarDate) are deliberately absent:
                // a DFM float does not convert to System.DateTime,
                // so they stay TODO comments.
                case "minvalue": return "MinValue";
                case "maxvalue": return "MaxValue";
                case "value": return "Value";
                case "editorenabled": return "EditorEnabled";
                case "day": return "Day";
                case "month": return "Month";
                case "year": return "Year";
                case "usecurrentdate": return "UseCurrentDate";
                default: return null;
            }
        }

        // Structured values from binary DFM convert directly; text
        // DFM properties fall through to the raw-text conversion.
        // Sets, idents (clBtnFace), binary data, lists, collections,
        // currency and dates have no VCL wrapper mapping yet -> null
        // (skipped with a TODO comment by the caller).
        internal static string ConvertValue(DfmProperty prop)
        {
            DfmValue data = prop.Data;
            if (data == null) return ConvertValue(prop.Value);
            switch (data.Kind)
            {
                case DfmValueKind.String:
                    return CodeGen.Quote(data.Text);
                case DfmValueKind.Boolean:
                    return data.Boolean ? "true" : "false";
                case DfmValueKind.Integer:
                    return data.Integer.ToString(
                        System.Globalization.CultureInfo.InvariantCulture);
                case DfmValueKind.Float:
                    if (double.IsNaN(data.Float) ||
                        double.IsInfinity(data.Float))
                        return null;
                    return DfmValue.FormatReal(data.Float);
                default:
                    return null;
            }
        }

        internal static string ConvertValue(string value)
        {
            value = value.Trim();
            if (value.Length >= 2 && value[0] == '\'')
            {
                // Delphi string literal -> C# string literal
                string inner = value.Substring(1, value.Length - 2).Replace("''", "'");
                return CodeGen.Quote(inner);
            }
            if (string.Equals(value, "True", StringComparison.OrdinalIgnoreCase))
                return "true";
            if (string.Equals(value, "False", StringComparison.OrdinalIgnoreCase))
                return "false";
            int number;
            if (int.TryParse(value, out number))
                return number.ToString();
            double real;
            if (double.TryParse(value,
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out real))
                return value;
            return null; // clBtnFace, sets, collections, ... not supported yet
        }

        // String items of an Items.Strings / Lines.Strings property,
        // from the structured binary value or the raw text literal.
        // Null when the value is not a string list.
        private static List<string> StringListItems(DfmProperty prop)
        {
            var items = new List<string>();
            if (prop.Data != null)
            {
                if (prop.Data.Kind != DfmValueKind.List) return null;
                foreach (DfmValue item in prop.Data.Items)
                {
                    if (item.Kind != DfmValueKind.String) return null;
                    items.Add(item.Text);
                }
                return items;
            }
            string text = prop.Value.Trim();
            if (!text.StartsWith("(") || !text.EndsWith(")")) return null;
            text = text.Substring(1, text.Length - 2);
            int i = 0;
            while (i < text.Length)
            {
                while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
                if (i >= text.Length) break;
                // One item: quoted segments and #nn codes, joined by
                // '+' or directly adjacent; whitespace ends the item.
                var sb = new StringBuilder();
                bool any = false;
                while (i < text.Length)
                {
                    if (text[i] == '\'')
                    {
                        i++;
                        while (i < text.Length)
                        {
                            if (text[i] == '\'')
                            {
                                if (i + 1 < text.Length && text[i + 1] == '\'')
                                {
                                    sb.Append('\'');
                                    i += 2;
                                }
                                else
                                {
                                    i++;
                                    break;
                                }
                            }
                            else
                            {
                                sb.Append(text[i]);
                                i++;
                            }
                        }
                        any = true;
                    }
                    else if (text[i] == '#')
                    {
                        i++;
                        int code = 0;
                        bool digits = false;
                        while (i < text.Length && char.IsDigit(text[i]))
                        {
                            code = code * 10 + (text[i] - '0');
                            i++;
                            digits = true;
                        }
                        if (!digits) return null;
                        sb.Append((char)code);
                        any = true;
                    }
                    else if (text[i] == '+' ||
                        (char.IsWhiteSpace(text[i]) && any &&
                         NextNonSpaceIs(text, i, '+')))
                    {
                        while (i < text.Length &&
                            (char.IsWhiteSpace(text[i]) || text[i] == '+'))
                            i++;
                    }
                    else
                    {
                        break;
                    }
                }
                if (!any) return null;
                items.Add(sb.ToString());
            }
            return items;
        }

        private static bool NextNonSpaceIs(string text, int i, char c)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            return i < text.Length && text[i] == c;
        }

        private static bool IsIdent(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
                if (!char.IsLetterOrDigit(c) && c != '_') return false;
            return char.IsLetter(value[0]) || value[0] == '_';
        }
    }
}
