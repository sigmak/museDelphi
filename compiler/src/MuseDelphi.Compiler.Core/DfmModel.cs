using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// Kind of a DFM property value. Text DFM properties keep only the
    /// raw text (DfmProperty.Value, Data == null); binary DFM properties
    /// also carry the structured value so code generation does not have
    /// to re-parse text (sets, binary data, collections, ...).
    /// </summary>
    public enum DfmValueKind
    {
        Null,
        List,
        Integer,
        Float,
        String,
        Ident,
        Boolean,
        Binary,
        Set,
        Nil,
        Collection,
        Currency,
        Date
    }

    public class DfmValue
    {
        public DfmValueKind Kind;
        /// <summary>Decoded string (String) or identifier name (Ident).</summary>
        public string Text = "";
        public long Integer;
        public double Float;
        public bool Boolean;
        public byte[] Binary;
        /// <summary>List elements, set elements (Ident), collection items.</summary>
        public List<DfmValue> Items = new List<DfmValue>();
        /// <summary>Collection item properties (Kind == Collection items).</summary>
        public List<DfmProperty> Properties = new List<DfmProperty>();
        /// <summary>Collection item index, when the stream stored one.</summary>
        public bool HasIndex;
        public int Index;

        public static DfmValue OfString(string text)
        {
            return new DfmValue { Kind = DfmValueKind.String, Text = text };
        }

        public static DfmValue OfIdent(string name)
        {
            return new DfmValue { Kind = DfmValueKind.Ident, Text = name };
        }

        public static DfmValue OfInteger(long value)
        {
            return new DfmValue { Kind = DfmValueKind.Integer, Integer = value };
        }

        public static DfmValue OfFloat(double value)
        {
            return new DfmValue { Kind = DfmValueKind.Float, Float = value };
        }

        public static DfmValue OfBoolean(bool value)
        {
            return new DfmValue { Kind = DfmValueKind.Boolean, Boolean = value };
        }

        /// <summary>
        /// Canonical text-DFM representation of this value, so a model
        /// loaded from binary DFM can be serialized as text DFM.
        /// </summary>
        public string ToText()
        {
            switch (Kind)
            {
                case DfmValueKind.Null:
                    return "''";
                case DfmValueKind.Nil:
                    return "nil";
                case DfmValueKind.String:
                    return QuoteDelphiString(Text);
                case DfmValueKind.Ident:
                    return Text;
                case DfmValueKind.Integer:
                    return Integer.ToString(CultureInfo.InvariantCulture);
                case DfmValueKind.Boolean:
                    return Boolean ? "True" : "False";
                case DfmValueKind.Float:
                case DfmValueKind.Date:
                    return FormatReal(Float);
                case DfmValueKind.Currency:
                    return Float.ToString("0.0000", CultureInfo.InvariantCulture);
                case DfmValueKind.Set:
                    {
                        var sb = new StringBuilder("[");
                        for (int i = 0; i < Items.Count; i++)
                        {
                            if (i > 0) sb.Append(", ");
                            sb.Append(Items[i].Text);
                        }
                        return sb.Append(']').ToString();
                    }
                case DfmValueKind.List:
                    {
                        var sb = new StringBuilder("(");
                        foreach (DfmValue item in Items)
                            sb.Append(' ').Append(item.ToText());
                        return sb.Append(" )").ToString();
                    }
                case DfmValueKind.Binary:
                    {
                        var sb = new StringBuilder("{");
                        if (Binary != null)
                            foreach (byte b in Binary)
                                sb.Append(b.ToString("X2",
                                    CultureInfo.InvariantCulture));
                        return sb.Append('}').ToString();
                    }
                case DfmValueKind.Collection:
                    {
                        var sb = new StringBuilder("<");
                        foreach (DfmValue item in Items)
                        {
                            sb.Append(" item");
                            foreach (DfmProperty p in item.Properties)
                                sb.Append(' ').Append(p.Name).Append(" = ")
                                  .Append(p.Data != null
                                      ? p.Data.ToText() : p.Value);
                            sb.Append(" end");
                        }
                        return sb.Append(" >").ToString();
                    }
                default:
                    return "''";
            }
        }

        internal static string FormatReal(double value)
        {
            if (double.IsNaN(value)) return "0";
            if (double.IsPositiveInfinity(value)) return "1E999";
            if (double.IsNegativeInfinity(value)) return "-1E999";
            string text = value.ToString("R", CultureInfo.InvariantCulture);
            if (text.IndexOf('.') < 0 && text.IndexOf('E') < 0 &&
                text.IndexOf('e') < 0)
                text += ".0";
            return text;
        }

        /// <summary>
        /// Delphi string literal: printable runs in quotes ('' escapes a
        /// quote), control characters as #nn codes, e.g. 'a'#13#10'b'.
        /// </summary>
        internal static string QuoteDelphiString(string text)
        {
            if (string.IsNullOrEmpty(text)) return "''";
            var sb = new StringBuilder();
            bool inQuote = false;
            foreach (char c in text)
            {
                if (c < ' ' || c == '\u007F')
                {
                    if (inQuote) { sb.Append('\''); inQuote = false; }
                    sb.Append('#').Append(((int)c).ToString(
                        CultureInfo.InvariantCulture));
                }
                else
                {
                    if (!inQuote) { sb.Append('\''); inQuote = true; }
                    if (c == '\'') sb.Append("''");
                    else sb.Append(c);
                }
            }
            if (inQuote) sb.Append('\'');
            return sb.ToString();
        }
    }

    public class DfmProperty
    {
        public string Name = "";
        public string Value = ""; // raw text: 'Caption', 123, True, clBtnFace
        /// <summary>Structured value; null when parsed from text DFM.</summary>
        public DfmValue Data;
    }

    public class DfmNode
    {
        public string Name = "";
        public string ClassName = "";
        /// <summary>Binary filer flag ffInherited (form inheritance).</summary>
        public bool Inherited;
        /// <summary>Binary filer flag ffInline (inline frame).</summary>
        public bool Inline;
        /// <summary>Binary filer ffChildPos value; -1 when not stored.</summary>
        public int ChildPos = -1;
        public List<DfmProperty> Properties = new List<DfmProperty>();
        public List<DfmNode> Children = new List<DfmNode>();

        public string GetProperty(string name)
        {
            foreach (DfmProperty p in Properties)
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                    return p.Value;
            return null;
        }

        public void SetProperty(string name, string value)
        {
            foreach (DfmProperty p in Properties)
            {
                if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    p.Value = value;
                    p.Data = null;
                    return;
                }
            }
            Properties.Add(new DfmProperty { Name = name, Value = value });
        }

        /// <summary>Remove a property; true when one was present.</summary>
        public bool RemoveProperty(string name)
        {
            for (int i = 0; i < Properties.Count; i++)
            {
                if (string.Equals(Properties[i].Name, name,
                        StringComparison.OrdinalIgnoreCase))
                {
                    Properties.RemoveAt(i);
                    return true;
                }
            }
            return false;
        }

        public DfmNode Find(string name)
        {
            if (string.Equals(Name, name, StringComparison.OrdinalIgnoreCase))
                return this;
            foreach (DfmNode child in Children)
            {
                DfmNode found = child.Find(name);
                if (found != null) return found;
            }
            return null;
        }
    }

    /// <summary>
    /// DFM parser/serializer. Text DFM is parsed from a string; binary
    /// DFM (TPF0, optionally inside the old resource wrapper) is parsed
    /// from bytes by BinaryDfm. Serialization always produces text DFM
    /// with the canonical 2-space indent layout; text parse -> serialize
    /// -> parse is stable, and a binary-loaded model serializes to the
    /// equivalent text form (binary data as {hex}).
    /// </summary>
    public static class DfmModel
    {
        /// <summary>True when the bytes are a binary (TPF0) DFM.</summary>
        public static bool IsBinary(byte[] bytes)
        {
            return BinaryDfm.IsBinary(bytes);
        }

        /// <summary>
        /// Parse a .dfm file's bytes, dispatching on the TPF0 signature:
        /// binary DFM goes to BinaryDfm, anything else is decoded as
        /// source text (UTF-8/CP949) and parsed as text DFM.
        /// </summary>
        public static DfmNode ParseBytes(byte[] bytes)
        {
            if (BinaryDfm.IsBinary(bytes))
                return BinaryDfm.Parse(bytes);
            return Parse(SourceText.Decode(bytes));
        }

        public static DfmNode Parse(string text)
        {
            if (text.Length > 0 && text[0] == '\uFFFD')
                throw new NotSupportedException(
                    "Binary DFM must be parsed from bytes (DfmModel.ParseBytes).");
            var lines = new Queue<string>();
            foreach (string raw in text.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length > 0) lines.Enqueue(line);
            }
            if (lines.Count == 0)
                throw new FormatException("Empty DFM");
            DfmNode root = ParseNode(lines);
            return root;
        }

        private static DfmNode ParseNode(Queue<string> lines)
        {
            string header = lines.Dequeue();
            // object Form1: TForm1   /   inherited Form1: TForm1
            int colon = header.IndexOf(':');
            if (colon < 0)
                throw new FormatException("Invalid DFM object header: " + header);
            string left = header.Substring(0, colon).Trim();
            string[] parts = left.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var node = new DfmNode();
            node.Name = parts[parts.Length - 1];
            node.ClassName = header.Substring(colon + 1).Trim();
            if (parts.Length > 1)
            {
                node.Inherited = string.Equals(parts[0], "inherited",
                    StringComparison.OrdinalIgnoreCase);
                node.Inline = string.Equals(parts[0], "inline",
                    StringComparison.OrdinalIgnoreCase);
            }

            while (lines.Count > 0)
            {
                string line = lines.Peek();
                if (string.Equals(line, "end", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Dequeue();
                    return node;
                }
                if (StartsWithKeyword(line, "object") ||
                    StartsWithKeyword(line, "inherited") ||
                    StartsWithKeyword(line, "inline"))
                {
                    node.Children.Add(ParseNode(lines));
                    continue;
                }
                lines.Dequeue();
                int eq = line.IndexOf('=');
                if (eq < 0)
                    throw new FormatException("Invalid DFM property line: " + line);
                var prop = new DfmProperty();
                prop.Name = line.Substring(0, eq).Trim();
                prop.Value = line.Substring(eq + 1).Trim();
                // Multi-line values (sets, collections) are joined raw.
                while (!IsBalanced(prop.Value) && lines.Count > 0)
                    prop.Value += " " + lines.Dequeue();
                node.Properties.Add(prop);
            }
            throw new FormatException("DFM object '" + node.Name + "' has no end");
        }

        private static bool StartsWithKeyword(string line, string keyword)
        {
            return line.StartsWith(keyword + " ", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsBalanced(string value)
        {
            int depth = 0;
            bool inString = false;
            foreach (char c in value)
            {
                if (c == '\'') inString = !inString;
                else if (!inString && (c == '[' || c == '(' || c == '<')) depth++;
                else if (!inString && (c == ']' || c == ')' || c == '>')) depth--;
            }
            return depth <= 0 && !inString;
        }

        public static string Serialize(DfmNode root)
        {
            var sb = new StringBuilder();
            SerializeNode(sb, root, 0);
            return sb.ToString();
        }

        private static void SerializeNode(StringBuilder sb, DfmNode node, int indent)
        {
            string pad = new string(' ', indent * 2);
            string keyword = node.Inherited ? "inherited"
                : node.Inline ? "inline" : "object";
            sb.Append(pad).Append(keyword).Append(' ').Append(node.Name)
              .Append(": ").Append(node.ClassName).Append("\r\n");
            foreach (DfmProperty p in node.Properties)
                sb.Append(pad).Append("  ").Append(p.Name)
                  .Append(" = ")
                  .Append(p.Data != null ? p.Data.ToText() : p.Value)
                  .Append("\r\n");
            foreach (DfmNode child in node.Children)
                SerializeNode(sb, child, indent + 1);
            sb.Append(pad).Append("end\r\n");
        }
    }
}
