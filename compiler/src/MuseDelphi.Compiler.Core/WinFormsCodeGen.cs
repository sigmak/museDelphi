using System;
using System.Collections.Generic;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// DFM model -> InitializeComponent C# code. Only the VCL wrapper
    /// controls in MuseDelphi.Vcl are created; unknown component classes
    /// (third-party, DB, ...) become comments for now.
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
                "TOpenDialog", "TSaveDialog"
            };

        // Non-visual components: created as form fields, but never
        // added to a Controls collection (they are not Controls).
        private static readonly HashSet<string> NonVisual =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "TTimer", "TPopupMenu", "TOpenDialog", "TSaveDialog"
            };

        public static bool IsKnownControl(string className)
        {
            return KnownControls.Contains(className);
        }

        public static string GenerateInitializeComponent(
            DfmNode root, ICollection<string> methodNames)
        {
            var methods = new HashSet<string>(
                methodNames ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
            var sb = new StringBuilder();
            sb.AppendLine("        private void InitializeComponent()");
            sb.AppendLine("        {");
            sb.AppendLine("            this.SuspendLayout();");
            foreach (DfmNode child in root.Children)
                GenerateControl(sb, child, "this", root.ClassName, methods);
            foreach (DfmProperty prop in root.Properties)
                GenerateProperty(sb, "this", root, prop, methods);
            if (HasMainMenu(root))
            {
                // Delphi control coordinates start below the menu
                // bar; a WinForms MenuStrip sits inside the client
                // area and would cover the top controls, so shift
                // everything down by the menu height.
                sb.AppendLine("            if (this.MainMenuStrip != null)");
                sb.AppendLine("            {");
                sb.AppendLine("                int menuHeight = this.MainMenuStrip.Height;");
                sb.AppendLine("                foreach (System.Windows.Forms.Control c in this.Controls)");
                sb.AppendLine("                    if (c != this.MainMenuStrip) c.Top += menuHeight;");
                sb.AppendLine("                this.Height += menuHeight;");
                sb.AppendLine("            }");
            }
            sb.AppendLine("            this.ResumeLayout(false);");
            sb.AppendLine("        }");
            return sb.ToString();
        }

        private static bool HasMainMenu(DfmNode root)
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

        private static void GenerateControl(
            StringBuilder sb, DfmNode node, string parentExpr,
            string parentClass, HashSet<string> methods)
        {
            if (!KnownControls.Contains(node.ClassName))
            {
                sb.AppendLine("            // TODO museDelphi: unsupported component " +
                    node.Name + ": " + node.ClassName);
                // Still surface known controls nested inside unknown
                // containers, which real binary DFMs are full of;
                // they attach to the parent.
                foreach (DfmNode child in node.Children)
                    GenerateControl(sb, child, parentExpr, parentClass, methods);
                return;
            }
            string self = "this." + node.Name;
            sb.AppendLine("            " + self + " = new " + node.ClassName + "();");
            // Children first so properties referencing them
            // (TPageControl.ActivePage) resolve to created fields.
            foreach (DfmNode child in node.Children)
                GenerateControl(sb, child, self, node.ClassName, methods);
            // Items.Strings first: DFM order puts ItemIndex before
            // the items, and WinForms rejects SelectedIndex on an
            // empty combo/list box.
            foreach (DfmProperty prop in node.Properties)
                if (prop.Name.EndsWith(".Strings",
                        StringComparison.OrdinalIgnoreCase))
                    GenerateProperty(sb, self, node, prop, methods);
            foreach (DfmProperty prop in node.Properties)
                if (!prop.Name.EndsWith(".Strings",
                        StringComparison.OrdinalIgnoreCase))
                    GenerateProperty(sb, self, node, prop, methods);
            if (NonVisual.Contains(node.ClassName))
                return;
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
        }

        private static void GenerateProperty(
            StringBuilder sb, string target, DfmNode node,
            DfmProperty prop, HashSet<string> methods)
        {
            string name = prop.Name;
            string value = prop.Value;

            if (name.StartsWith("On", StringComparison.OrdinalIgnoreCase) &&
                IsIdent(value) &&
                !string.Equals(value, "nil", StringComparison.OrdinalIgnoreCase))
            {
                if (methods.Contains(value))
                    sb.AppendLine("            " + target + "." + name + " = " + value + ";");
                else
                    sb.AppendLine("            // TODO museDelphi: handler not found: " +
                        node.Name + "." + name + " = " + value);
                return;
            }

            // Items.Strings / Lines.Strings: string list literal,
            // one Add per item (text "( 'a' 'b' )" or binary vaList).
            if (name.EndsWith(".Strings", StringComparison.OrdinalIgnoreCase))
            {
                string baseName = name.Substring(0, name.Length - ".Strings".Length);
                List<string> items = StringListItems(prop);
                if (items != null &&
                    (string.Equals(baseName, "Items",
                        StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(baseName, "Lines",
                        StringComparison.OrdinalIgnoreCase)))
                {
                    foreach (string item in items)
                        sb.AppendLine("            " + target + "." + baseName +
                            ".Add(" + CodeGen.Quote(item) + ");");
                    return;
                }
            }

            // Component references stored as idents.
            if (IsIdent(value))
            {
                string lower = name.ToLowerInvariant();
                if (lower == "menu")
                {
                    sb.AppendLine("            " + target +
                        ".MainMenuStrip = this." + value + ";");
                    return;
                }
                if (lower == "popupmenu")
                {
                    sb.AppendLine("            " + target +
                        ".ContextMenuStrip = this." + value + ";");
                    return;
                }
                if (lower == "activepage")
                {
                    sb.AppendLine("            " + target +
                        ".SelectedTab = this." + value + ";");
                    return;
                }
                // Enum idents kept as strings on the wrapper.
                if (lower == "shape" || lower == "style")
                {
                    sb.AppendLine("            " + target + "." +
                        (lower == "shape" ? "Shape" : "Style") + " = " +
                        CodeGen.Quote(value) + ";");
                    return;
                }
            }

            // Non-visual components have no geometry in WinForms;
            // Delphi stores design-time Left/Top for them anyway.
            if (NonVisual.Contains(node.ClassName))
            {
                string lower = name.ToLowerInvariant();
                if (lower == "left" || lower == "top" ||
                    lower == "width" || lower == "height" ||
                    lower == "taborder" || lower == "visible")
                    return;
            }

            string csName = MapPropertyName(name);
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
            sb.AppendLine("            " + target + "." + csName + " = " + csValue + ";");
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
