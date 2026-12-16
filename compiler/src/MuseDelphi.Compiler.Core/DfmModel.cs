using System;
using System.Collections.Generic;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    public class DfmProperty
    {
        public string Name = "";
        public string Value = ""; // raw text: 'Caption', 123, True, clBtnFace
    }

    public class DfmNode
    {
        public string Name = "";
        public string ClassName = "";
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
                    return;
                }
            }
            Properties.Add(new DfmProperty { Name = name, Value = value });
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
    /// Text DFM parser/serializer. Binary DFM (TPF0) is not supported yet
    /// and produces a clear error. Serialization uses the canonical
    /// 2-space indent layout; parse -> serialize -> parse is stable.
    /// </summary>
    public static class DfmModel
    {
        public static DfmNode Parse(string text)
        {
            if (text.Length > 0 && text[0] == '\uFFFD')
                throw new NotSupportedException(
                    "Binary DFM is not supported yet; convert it to text DFM first.");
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

            while (lines.Count > 0)
            {
                string line = lines.Peek();
                if (string.Equals(line, "end", StringComparison.OrdinalIgnoreCase))
                {
                    lines.Dequeue();
                    return node;
                }
                if (StartsWithKeyword(line, "object") || StartsWithKeyword(line, "inherited"))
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
            sb.Append(pad).Append("object ").Append(node.Name)
              .Append(": ").Append(node.ClassName).Append("\r\n");
            foreach (DfmProperty p in node.Properties)
                sb.Append(pad).Append("  ").Append(p.Name)
                  .Append(" = ").Append(p.Value).Append("\r\n");
            foreach (DfmNode child in node.Children)
                SerializeNode(sb, child, indent + 1);
            sb.Append(pad).Append("end\r\n");
        }
    }
}
