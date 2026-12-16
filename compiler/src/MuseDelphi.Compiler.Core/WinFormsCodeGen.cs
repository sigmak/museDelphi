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
                "TButton", "TEdit", "TLabel", "TMemo", "TCheckBox", "TPanel"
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
                GenerateControl(sb, child, "this", methods);
            foreach (DfmProperty prop in root.Properties)
                GenerateProperty(sb, "this", root, prop, methods);
            sb.AppendLine("            this.ResumeLayout(false);");
            sb.AppendLine("        }");
            return sb.ToString();
        }

        private static void GenerateControl(
            StringBuilder sb, DfmNode node, string parentExpr,
            HashSet<string> methods)
        {
            if (!KnownControls.Contains(node.ClassName))
            {
                sb.AppendLine("            // TODO museDelphi: unsupported component " +
                    node.Name + ": " + node.ClassName);
                // Still surface known controls nested inside unknown
                // containers (TGroupBox, TTabSheet, ...), which real
                // binary DFMs are full of; they attach to the parent.
                foreach (DfmNode child in node.Children)
                    GenerateControl(sb, child, parentExpr, methods);
                return;
            }
            string self = "this." + node.Name;
            sb.AppendLine("            " + self + " = new " + node.ClassName + "();");
            foreach (DfmProperty prop in node.Properties)
                GenerateProperty(sb, self, node, prop, methods);
            foreach (DfmNode child in node.Children)
                GenerateControl(sb, child, self, methods);
            sb.AppendLine("            " + parentExpr + ".Controls.Add(" + self + ");");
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

        private static bool IsIdent(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            foreach (char c in value)
                if (!char.IsLetterOrDigit(c) && c != '_') return false;
            return char.IsLetter(value[0]) || value[0] == '_';
        }
    }
}
