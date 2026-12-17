using System;
using System.Collections.Generic;
using System.Windows.Forms;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Object Inspector: property grid over the selected DFM node.
    /// Common properties are shown even when the DFM does not store
    /// them yet; editing a cell raises PropertyEdited with raw DFM
    /// text (strings quoted, booleans True/False) for the shell to
    /// apply through DesignerSession. The (Name) row raises
    /// NameEdited instead. Other stored properties follow below.
    /// </summary>
    public class ObjectInspector : UserControl
    {
        private static readonly string[] CommonProperties =
        {
            "Caption", "Text", "Left", "Top", "Width", "Height",
            "Visible", "Enabled", "Locked"
        };

        private readonly DataGridView _grid = new DataGridView();
        private readonly Label _header = new Label();
        private DfmNode _node;

        /// <summary>(property name, raw DFM value)</summary>
        public event EventHandler<PropertyEditEventArgs> PropertyEdited;
        /// <summary>New component name.</summary>
        public event EventHandler<string> NameEdited;

        public ObjectInspector()
        {
            _header.Dock = DockStyle.Top;
            _header.Height = 20;
            _header.Text = "Object Inspector";

            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            _grid.Columns.Add("Name", "Property");
            _grid.Columns.Add("Value", "Value");
            _grid.Columns[0].ReadOnly = true;
            _grid.Columns[0].Width = 110;
            _grid.Columns[1].AutoSizeMode =
                DataGridViewAutoSizeColumnMode.Fill;
            _grid.CellEndEdit += OnCellEndEdit;
            Controls.Add(_grid);
            Controls.Add(_header);
        }

        public void ShowNode(DfmNode node)
        {
            _node = node;
            _grid.Rows.Clear();
            if (node == null)
            {
                _header.Text = "Object Inspector";
                return;
            }
            _header.Text = node.Name + ": " + node.ClassName;
            _grid.Rows.Add("(Name)", node.Name);
            _grid.Rows.Add("(Class)", node.ClassName);
            _grid.Rows[1].Cells[1].ReadOnly = true;

            var shown = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (string name in CommonProperties)
            {
                string raw = node.GetProperty(name);
                _grid.Rows.Add(name, DisplayValue(name, raw));
                shown.Add(name);
            }
            foreach (DfmProperty prop in node.Properties)
            {
                if (shown.Contains(prop.Name)) continue;
                string raw = prop.Data != null
                    ? prop.Data.ToText() : prop.Value;
                _grid.Rows.Add(prop.Name, raw);
            }
        }

        /// <summary>
        /// Show a multiple selection: common properties only, with
        /// the shared value or blank when they differ. Editing
        /// raises PropertyEdited as usual; the shell applies it to
        /// the whole selection. A single node delegates to ShowNode.
        /// </summary>
        public void ShowNodes(List<DfmNode> nodes)
        {
            if (nodes == null || nodes.Count <= 1)
            {
                ShowNode(nodes != null && nodes.Count == 1
                    ? nodes[0] : null);
                return;
            }
            _node = nodes[nodes.Count - 1];
            _grid.Rows.Clear();
            _header.Text = nodes.Count + " components selected";
            foreach (string name in CommonProperties)
            {
                string shared = null;
                bool differ = false;
                foreach (DfmNode node in nodes)
                {
                    string raw = node.GetProperty(name);
                    if (shared == null && !differ) shared = raw;
                    else if (raw != shared) differ = true;
                }
                _grid.Rows.Add(name,
                    differ ? "" : DisplayValue(name, shared));
            }
        }

        /// <summary>Show string properties unquoted for editing.</summary>
        private static string DisplayValue(string name, string raw)
        {
            if (raw == null) return "";
            if (IsStringProperty(name))
            {
                string text = raw.Trim();
                if (text.Length >= 2 && text[0] == '\'' &&
                    text[text.Length - 1] == '\'')
                    return text.Substring(1, text.Length - 2)
                        .Replace("''", "'");
            }
            return raw;
        }

        private static bool IsStringProperty(string name)
        {
            return string.Equals(name, "Caption",
                       StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(name, "Text",
                       StringComparison.OrdinalIgnoreCase);
        }

        private void OnCellEndEdit(object sender,
            DataGridViewCellEventArgs e)
        {
            if (_node == null || e.RowIndex < 0) return;
            string name = Convert.ToString(
                _grid.Rows[e.RowIndex].Cells[0].Value);
            string value = Convert.ToString(
                _grid.Rows[e.RowIndex].Cells[1].Value) ?? "";
            if (name == "(Name)")
            {
                if (NameEdited != null) NameEdited(this, value.Trim());
                return;
            }
            if (name == "(Class)") return;
            string raw = value.Trim();
            if (IsStringProperty(name))
                raw = "'" + value.Replace("'", "''") + "'";
            else if (string.Equals(name, "Visible",
                         StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(name, "Enabled",
                         StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(name, "Locked",
                         StringComparison.OrdinalIgnoreCase))
                raw = string.Equals(raw, "True",
                    StringComparison.OrdinalIgnoreCase) ? "True" : "False";
            if (PropertyEdited != null)
                PropertyEdited(this,
                    new PropertyEditEventArgs(name, raw));
        }
    }

    public class PropertyEditEventArgs : EventArgs
    {
        public string Name { get; private set; }
        public string RawValue { get; private set; }

        public PropertyEditEventArgs(string name, string rawValue)
        {
            Name = name;
            RawValue = rawValue;
        }
    }
}
