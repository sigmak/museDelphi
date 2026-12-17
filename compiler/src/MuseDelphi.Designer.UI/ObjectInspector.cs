using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Object Inspector: property grid over the selected DFM node,
    /// grouped by category, plus a read-only Events tab listing
    /// the event properties stored in the DFM (event editing and
    /// handler-stub generation are not implemented yet, so the
    /// Events tab does not pretend to edit). Common properties
    /// are shown even when the DFM does not store them yet;
    /// editing a cell raises PropertyEdited with raw DFM text
    /// (strings quoted, booleans True/False) for the shell to
    /// apply through DesignerSession. The (Name) row raises
    /// NameEdited instead.
    /// </summary>
    public class ObjectInspector : UserControl
    {
        private static readonly string[] LayoutProperties =
        {
            "Left", "Top", "Width", "Height"
        };

        private static readonly string[] AppearanceProperties =
        {
            "Caption", "Text", "Visible", "Enabled", "Locked"
        };

        private readonly Label _header = new Label();
        private readonly Button _propertiesTab = new Button();
        private readonly Button _eventsTab = new Button();
        private readonly DataGridView _grid = new DataGridView();
        private readonly DataGridView _eventsGrid = new DataGridView();
        private readonly Label _eventsNote = new Label();
        private DfmNode _node;

        /// <summary>(property name, raw DFM value)</summary>
        public event EventHandler<PropertyEditEventArgs> PropertyEdited;
        /// <summary>New component name.</summary>
        public event EventHandler<string> NameEdited;

        public ObjectInspector()
        {
            BackColor = Theme.PanelBack;
            Font = Theme.UiFont;

            _header.Dock = DockStyle.Top;
            _header.Height = 34;
            _header.Font = Theme.HeaderFont;
            _header.ForeColor = Theme.Text;
            _header.BackColor = Theme.PanelBack;
            _header.TextAlign = ContentAlignment.MiddleLeft;
            _header.Padding = new Padding(10, 0, 0, 0);
            _header.Text = "Object Inspector";
            _header.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, 0, _header.Height - 1,
                        _header.Width, _header.Height - 1);
            };

            var tabHost = new Panel();
            tabHost.Dock = DockStyle.Top;
            tabHost.Height = 30;
            tabHost.BackColor = Theme.PanelBack;
            tabHost.Padding = new Padding(8, 4, 8, 0);
            StyleTab(_propertiesTab, "Properties");
            StyleTab(_eventsTab, "Events");
            _propertiesTab.Location = new Point(8, 4);
            _eventsTab.Location = new Point(104, 4);
            _propertiesTab.Click += delegate { ShowTab(true); };
            _eventsTab.Click += delegate { ShowTab(false); };
            tabHost.Controls.Add(_propertiesTab);
            tabHost.Controls.Add(_eventsTab);

            StyleGrid(_grid);
            _grid.CellEndEdit += OnCellEndEdit;
            StyleGrid(_eventsGrid);
            _eventsGrid.ReadOnly = true;
            _eventsGrid.Visible = false;

            _eventsNote.Dock = DockStyle.Bottom;
            _eventsNote.Height = 28;
            _eventsNote.Font = Theme.UiFontSmall;
            _eventsNote.ForeColor = Theme.MutedText;
            _eventsNote.BackColor = Theme.PanelBack;
            _eventsNote.TextAlign = ContentAlignment.MiddleLeft;
            _eventsNote.Padding = new Padding(10, 0, 0, 0);
            _eventsNote.Text =
                "Read-only: event editing is not implemented yet.";
            _eventsNote.Visible = false;

            Controls.Add(_grid);
            Controls.Add(_eventsGrid);
            Controls.Add(_eventsNote);
            Controls.Add(tabHost);
            Controls.Add(_header);
            ShowTab(true);
        }

        private static void StyleTab(Button tab, string text)
        {
            tab.Text = text;
            tab.Size = new Size(92, 24);
            tab.FlatStyle = FlatStyle.Flat;
            tab.FlatAppearance.BorderSize = 0;
            tab.Font = Theme.UiFont;
            tab.Cursor = Cursors.Hand;
        }

        private void ShowTab(bool properties)
        {
            _grid.Visible = properties;
            _eventsGrid.Visible = !properties;
            _eventsNote.Visible = !properties;
            _propertiesTab.BackColor = properties
                ? Theme.AccentSoft : Theme.PanelBack;
            _propertiesTab.ForeColor = properties
                ? Theme.Accent : Theme.MutedText;
            _eventsTab.BackColor = properties
                ? Theme.PanelBack : Theme.AccentSoft;
            _eventsTab.ForeColor = properties
                ? Theme.MutedText : Theme.Accent;
        }

        private static void StyleGrid(DataGridView grid)
        {
            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.BorderStyle = BorderStyle.None;
            grid.BackgroundColor = Theme.Surface;
            grid.GridColor = Theme.Border;
            grid.CellBorderStyle =
                DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersBorderStyle =
                DataGridViewHeaderBorderStyle.None;
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor =
                Theme.PanelBack;
            grid.ColumnHeadersDefaultCellStyle.ForeColor =
                Theme.MutedText;
            grid.ColumnHeadersDefaultCellStyle.Font =
                Theme.CategoryFont;
            grid.ColumnHeadersHeight = 24;
            grid.RowTemplate.Height = 24;
            grid.DefaultCellStyle.Font = Theme.UiFont;
            grid.DefaultCellStyle.ForeColor = Theme.Text;
            grid.DefaultCellStyle.BackColor = Theme.Surface;
            grid.DefaultCellStyle.SelectionBackColor =
                Theme.AccentSoft;
            grid.DefaultCellStyle.SelectionForeColor = Theme.Text;
            grid.DefaultCellStyle.Padding = new Padding(6, 0, 0, 0);
            grid.Columns.Add("Name", "Property");
            grid.Columns.Add("Value", "Value");
            grid.Columns[0].ReadOnly = true;
            grid.Columns[0].Width = 118;
            grid.Columns[0].DefaultCellStyle.ForeColor =
                Theme.MutedText;
            grid.Columns[1].AutoSizeMode =
                DataGridViewAutoSizeColumnMode.Fill;
        }

        public void ShowNode(DfmNode node)
        {
            _node = node;
            _grid.Rows.Clear();
            if (node == null)
            {
                _header.Text = "Object Inspector";
                FillEvents(null);
                return;
            }
            _header.Text = node.Name + ": " + node.ClassName;
            AddCategoryRow("Component");
            _grid.Rows.Add("(Name)", node.Name);
            _grid.Rows.Add("(Class)", node.ClassName);
            _grid.Rows[_grid.Rows.Count - 1].Cells[1].ReadOnly = true;

            var shown = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            AddPropertyGroup("Layout", LayoutProperties,
                delegate(string name) { return node.GetProperty(name); },
                shown);
            AddPropertyGroup("Appearance", AppearanceProperties,
                delegate(string name) { return node.GetProperty(name); },
                shown);

            bool otherHeader = false;
            foreach (DfmProperty prop in node.Properties)
            {
                if (shown.Contains(prop.Name)) continue;
                if (IsEventProperty(prop.Name)) continue;
                if (!otherHeader)
                {
                    AddCategoryRow("Other");
                    otherHeader = true;
                }
                string raw = prop.Data != null
                    ? prop.Data.ToText() : prop.Value;
                _grid.Rows.Add(prop.Name, raw);
            }
            FillEvents(node);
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
            var shown = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            Func<string, string> sharedValue = delegate(string name)
            {
                string shared = null;
                bool differ = false;
                foreach (DfmNode node in nodes)
                {
                    string raw = node.GetProperty(name);
                    if (shared == null && !differ) shared = raw;
                    else if (raw != shared) differ = true;
                }
                return differ ? "" : shared;
            };
            AddPropertyGroup("Layout", LayoutProperties,
                sharedValue, shown);
            AddPropertyGroup("Appearance", AppearanceProperties,
                sharedValue, shown);
            FillEvents(null);
        }

        private void AddPropertyGroup(string category, string[] names,
            Func<string, string> rawOf, HashSet<string> shown)
        {
            AddCategoryRow(category);
            foreach (string name in names)
            {
                string raw = rawOf(name);
                _grid.Rows.Add(name,
                    raw == "" ? "" : DisplayValue(name, raw));
                shown.Add(name);
            }
        }

        private void AddCategoryRow(string category)
        {
            int index = _grid.Rows.Add(category, "");
            DataGridViewRow row = _grid.Rows[index];
            row.ReadOnly = true;
            row.Height = 22;
            row.DefaultCellStyle.BackColor = Theme.PanelBack;
            row.DefaultCellStyle.ForeColor = Theme.MutedText;
            row.DefaultCellStyle.Font = Theme.CategoryFont;
            row.DefaultCellStyle.SelectionBackColor = Theme.PanelBack;
            row.Cells[0].Style.ForeColor = Theme.MutedText;
        }

        /// <summary>
        /// Events tab content: the On* properties stored in the
        /// DFM, read-only. Handler names only; editing arrives
        /// with the .pas-linking batch.
        /// </summary>
        private void FillEvents(DfmNode node)
        {
            _eventsGrid.Rows.Clear();
            if (node == null)
            {
                _eventsGrid.Rows.Add("(no single selection)", "");
                _eventsGrid.Rows[0].ReadOnly = true;
                return;
            }
            bool any = false;
            foreach (DfmProperty prop in node.Properties)
            {
                if (!IsEventProperty(prop.Name)) continue;
                string raw = prop.Data != null
                    ? prop.Data.ToText() : prop.Value;
                _eventsGrid.Rows.Add(prop.Name, raw);
                any = true;
            }
            if (!any)
            {
                _eventsGrid.Rows.Add("(no events in DFM)", "");
                _eventsGrid.Rows[0].ReadOnly = true;
            }
        }

        private static bool IsEventProperty(string name)
        {
            return name != null && name.Length > 2 &&
                name.StartsWith("On",
                    StringComparison.OrdinalIgnoreCase) &&
                char.IsUpper(name[2]);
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
            if (name == "(Class)" || name == "Component" ||
                name == "Layout" || name == "Appearance" ||
                name == "Other")
                return;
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
