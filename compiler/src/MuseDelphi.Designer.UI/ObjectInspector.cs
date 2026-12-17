using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MuseDelphi.Compiler.Core;
using MuseDelphi.Designer.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Object Inspector over the selected DFM node(s), modelled
    /// on the Delphi Object Inspector: the Properties tab shows
    /// the full per-class catalog (PropertyCatalog) grouped by
    /// category, with catalog defaults muted when the DFM does
    /// not store the property; bool/enum/color values edit via
    /// dropdown, numbers are validated, and returning a
    /// bool/enum/color/set value to its default removes it from
    /// the DFM (RawValue null). Properties stored in the DFM
    /// but absent from the catalog still appear under Other.
    ///
    /// The Events tab lists the events the museDelphi VCL
    /// wrapper implements; typing a handler name wires it in
    /// the DFM, clearing unwires, and double-clicking creates
    /// the default handler name (Button1Click). The shell
    /// applies edits through DesignerSession and adds the .pas
    /// stub. Multi-select shows common properties only, blank
    /// where values differ.
    /// </summary>
    public class ObjectInspector : UserControl
    {
        private class RowData
        {
            public PropertyInfo Info;      // null for category rows
            public EventInfo Event;        // events grid only
            public string Original = "";   // display value at fill
            public bool IsCategory;
        }

        private readonly Label _header = new Label();
        private readonly Button _propertiesTab = new Button();
        private readonly Button _eventsTab = new Button();
        private readonly DataGridView _grid = new DataGridView();
        private readonly DataGridView _eventsGrid = new DataGridView();
        private readonly Label _eventsNote = new Label();
        private DfmNode _node;
        private DfmNode _root;
        private List<DfmNode> _nodes;

        /// <summary>(property name, raw DFM value; null removes)</summary>
        public event EventHandler<PropertyEditEventArgs> PropertyEdited;
        /// <summary>New component name.</summary>
        public event EventHandler<string> NameEdited;
        /// <summary>(event name, handler name, signature)</summary>
        public event EventHandler<EventEditEventArgs> EventEdited;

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

            StyleGrid(_grid, "Property");
            _grid.EditMode = DataGridViewEditMode.EditOnEnter;
            _grid.CellEndEdit += OnCellEndEdit;
            _grid.DataError += OnDataError;
            StyleGrid(_eventsGrid, "Event");
            _eventsGrid.EditMode =
                DataGridViewEditMode.EditOnKeystrokeOrF2;
            _eventsGrid.CellEndEdit += OnEventCellEndEdit;
            _eventsGrid.CellDoubleClick += OnEventDoubleClick;
            _eventsGrid.DataError += OnDataError;
            _eventsGrid.Visible = false;

            _eventsNote.Dock = DockStyle.Bottom;
            _eventsNote.Height = 28;
            _eventsNote.Font = Theme.UiFontSmall;
            _eventsNote.ForeColor = Theme.MutedText;
            _eventsNote.BackColor = Theme.PanelBack;
            _eventsNote.TextAlign = ContentAlignment.MiddleLeft;
            _eventsNote.Padding = new Padding(10, 0, 0, 0);
            _eventsNote.Text = "Double-click: create handler. " +
                "Type or F2: edit name. Clear: unwire.";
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

        private static void StyleGrid(DataGridView grid,
            string nameHeader)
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
            grid.Columns.Add("Name", nameHeader);
            grid.Columns.Add("Value", "Value");
            grid.Columns[0].ReadOnly = true;
            grid.Columns[0].Width = 118;
            grid.Columns[0].DefaultCellStyle.ForeColor =
                Theme.MutedText;
            grid.Columns[1].AutoSizeMode =
                DataGridViewAutoSizeColumnMode.Fill;
        }

        private void OnDataError(object sender,
            DataGridViewDataErrorEventArgs e)
        {
            // Combo-cell value not in its item list etc.: keep
            // the old value instead of showing the error dialog.
            e.ThrowException = false;
        }

        public void ShowNode(DfmNode node)
        {
            ShowNode(node, null);
        }

        public void ShowNode(DfmNode node, DfmNode root)
        {
            _node = node;
            _root = root;
            _nodes = node == null
                ? null : new List<DfmNode> { node };
            FillProperties();
            FillEvents();
        }

        /// <summary>
        /// Show a selection: one node gets the full catalog,
        /// several get their common properties with the shared
        /// value or blank where they differ.
        /// </summary>
        public void ShowNodes(List<DfmNode> nodes)
        {
            ShowNodes(nodes, null);
        }

        public void ShowNodes(List<DfmNode> nodes, DfmNode root)
        {
            if (nodes == null || nodes.Count <= 1)
            {
                ShowNode(nodes != null && nodes.Count == 1
                    ? nodes[0] : null, root);
                return;
            }
            _nodes = nodes;
            _node = nodes[nodes.Count - 1];
            _root = root;
            FillProperties();
            FillEvents();
        }

        private bool IsRootNode(DfmNode node)
        {
            return node != null && _root != null && node == _root;
        }

        private void FillProperties()
        {
            _grid.Rows.Clear();
            if (_nodes == null || _nodes.Count == 0)
            {
                _header.Text = "Object Inspector";
                return;
            }
            bool multi = _nodes.Count > 1;
            _header.Text = multi
                ? _nodes.Count + " components selected"
                : _node.Name + ": " + _node.ClassName;

            AddCategoryRow(_grid, "Component");
            if (!multi)
            {
                int nameIndex = _grid.Rows.Add("(Name)", _node.Name);
                _grid.Rows[nameIndex].Tag = new RowData
                {
                    Original = _node.Name
                };
                int classIndex = _grid.Rows.Add("(Class)",
                    _node.ClassName);
                _grid.Rows[classIndex].Cells[1].ReadOnly = true;
                _grid.Rows[classIndex].Tag = new RowData
                {
                    Original = _node.ClassName
                };
            }

            List<PropertyInfo> catalog;
            if (multi)
            {
                var classes = new List<string>();
                foreach (DfmNode node in _nodes)
                    classes.Add(node.ClassName);
                catalog = PropertyCatalog.CommonForClasses(classes);
            }
            else
            {
                catalog = PropertyCatalog.ForClass(
                    _node.ClassName, IsRootNode(_node));
            }

            var shown = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (string category in
                     PropertyCatalog.CategoryOrder)
            {
                bool headerAdded = category == "Component";
                foreach (PropertyInfo info in catalog)
                {
                    if (info.Category != category) continue;
                    if (!headerAdded)
                    {
                        AddCategoryRow(_grid, category);
                        headerAdded = true;
                    }
                    AddPropertyRow(info);
                    shown.Add(info.Name);
                }
            }

            if (!multi)
            {
                bool otherHeader = false;
                foreach (DfmProperty prop in _node.Properties)
                {
                    if (shown.Contains(prop.Name)) continue;
                    if (IsEventProperty(prop.Name)) continue;
                    if (!otherHeader)
                    {
                        AddCategoryRow(_grid, "Other");
                        otherHeader = true;
                    }
                    string raw = prop.Data != null
                        ? prop.Data.ToText() : prop.Value;
                    int index = _grid.Rows.Add(prop.Name, raw);
                    _grid.Rows[index].Tag = new RowData
                    {
                        Info = new PropertyInfo
                        {
                            Name = prop.Name,
                            Category = "Other",
                            Kind = PropertyKind.Raw,
                            DefaultRaw = ""
                        },
                        Original = raw
                    };
                }
            }
        }

        private void AddPropertyRow(PropertyInfo info)
        {
            // Shared raw value across the selection; null when
            // absent everywhere, "" marker handled via differ.
            string shared = null;
            bool differ = false;
            bool anyStored = false;
            foreach (DfmNode node in _nodes)
            {
                string raw = node.GetProperty(info.Name);
                if (raw != null) anyStored = true;
                if (shared == null && !differ) shared = raw;
                else if (raw != shared) differ = true;
            }
            string display;
            bool muted;
            if (differ)
            {
                display = "";
                muted = false;
            }
            else if (shared != null)
            {
                display = DisplayValue(info, shared);
                muted = false;
            }
            else
            {
                display = DisplayValue(info,
                    DefaultRawFor(info));
                muted = true;
            }

            int index = _grid.Rows.Add(info.Name, null);
            DataGridViewRow row = _grid.Rows[index];
            row.Tag = new RowData
            {
                Info = info,
                Original = display
            };
            DataGridViewCell cell = row.Cells[1];
            string[] choices = ChoicesFor(info);
            if (choices != null)
            {
                var combo = new DataGridViewComboBoxCell();
                combo.FlatStyle = FlatStyle.Flat;
                foreach (string choice in choices)
                    combo.Items.Add(choice);
                if (display.Length > 0 &&
                    !combo.Items.Contains(display))
                    combo.Items.Add(display);
                combo.Value = display.Length > 0
                    ? (object)display : null;
                row.Cells[1] = combo;
                cell = combo;
            }
            else
            {
                cell.Value = display;
            }
            if (muted)
                cell.Style.ForeColor = Theme.MutedText;
            if (!anyStored && differ)
                cell.Style.ForeColor = Theme.MutedText;
        }

        private string DefaultRawFor(PropertyInfo info)
        {
            // Size defaults come from the palette catalog so a
            // freshly placed control does not show Width 0.
            if (_nodes.Count == 1 &&
                (info.Name == "Width" || info.Name == "Height"))
            {
                ControlInfo control =
                    ControlCatalog.Find(_node.ClassName);
                if (control != null)
                    return (info.Name == "Width"
                        ? control.DefaultWidth
                        : control.DefaultHeight).ToString();
            }
            return info.DefaultRaw;
        }

        private static string[] ChoicesFor(PropertyInfo info)
        {
            if (info.Kind == PropertyKind.Bool)
                return new[] { "True", "False" };
            if (info.Kind == PropertyKind.Enum)
                return info.Options;
            if (info.Kind == PropertyKind.Color)
                return PropertyCatalog.ColorChoices;
            return null;
        }

        private static void AddCategoryRow(DataGridView grid,
            string category)
        {
            int index = grid.Rows.Add(category, "");
            DataGridViewRow row = grid.Rows[index];
            row.ReadOnly = true;
            row.Height = 22;
            row.DefaultCellStyle.BackColor = Theme.PanelBack;
            row.DefaultCellStyle.ForeColor = Theme.MutedText;
            row.DefaultCellStyle.Font = Theme.CategoryFont;
            row.DefaultCellStyle.SelectionBackColor =
                Theme.PanelBack;
            row.Cells[0].Style.ForeColor = Theme.MutedText;
            row.Tag = new RowData { IsCategory = true };
        }

        /// <summary>
        /// Events tab: every event the VCL wrapper implements,
        /// with its wired handler name (blank when unwired),
        /// plus DFM-stored events outside the catalog.
        /// </summary>
        private void FillEvents()
        {
            _eventsGrid.Rows.Clear();
            if (_nodes == null || _nodes.Count != 1)
            {
                int index = _eventsGrid.Rows.Add(
                    "(select a single component)", "");
                _eventsGrid.Rows[index].ReadOnly = true;
                _eventsGrid.Rows[index].Tag =
                    new RowData { IsCategory = true };
                return;
            }
            List<EventInfo> events = PropertyCatalog
                .EventsForClass(_node.ClassName, IsRootNode(_node));
            var shown = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (EventInfo info in events)
            {
                string handler =
                    _node.GetProperty(info.Name) ?? "";
                int index = _eventsGrid.Rows.Add(info.Name,
                    handler);
                DataGridViewRow row = _eventsGrid.Rows[index];
                row.Tag = new RowData
                {
                    Event = info,
                    Original = handler
                };
                if (handler.Length == 0)
                    row.Cells[1].Style.ForeColor =
                        Theme.MutedText;
                shown.Add(info.Name);
            }
            foreach (DfmProperty prop in _node.Properties)
            {
                if (!IsEventProperty(prop.Name)) continue;
                if (shown.Contains(prop.Name)) continue;
                string raw = prop.Data != null
                    ? prop.Data.ToText() : prop.Value;
                int index = _eventsGrid.Rows.Add(prop.Name, raw);
                _eventsGrid.Rows[index].Tag = new RowData
                {
                    Event = new EventInfo { Name = prop.Name },
                    Original = raw
                };
            }
            if (_eventsGrid.Rows.Count == 0)
            {
                int index = _eventsGrid.Rows.Add(
                    "(no implemented events for " +
                    _node.ClassName + ")", "");
                _eventsGrid.Rows[index].ReadOnly = true;
                _eventsGrid.Rows[index].Tag =
                    new RowData { IsCategory = true };
            }
        }

        private static bool IsEventProperty(string name)
        {
            return name != null && name.Length > 2 &&
                name.StartsWith("On",
                    StringComparison.OrdinalIgnoreCase) &&
                char.IsUpper(name[2]);
        }

        /// <summary>Raw DFM text -> editable display text.</summary>
        private static string DisplayValue(PropertyInfo info,
            string raw)
        {
            if (raw == null) return "";
            if (info.Kind == PropertyKind.Text)
            {
                string text = raw.Trim();
                if (text.Length >= 2 && text[0] == '\'' &&
                    text[text.Length - 1] == '\'')
                    return text.Substring(1, text.Length - 2)
                        .Replace("''", "'");
                return text;
            }
            return raw.Trim();
        }

        /// <summary>Display text -> raw DFM text, or null when invalid.</summary>
        private static string RawValue(PropertyInfo info,
            string display)
        {
            string value = (display ?? "").Trim();
            switch (info.Kind)
            {
                case PropertyKind.Text:
                    return "'" + (display ?? "")
                        .Replace("'", "''") + "'";
                case PropertyKind.Number:
                    int number;
                    return int.TryParse(value, out number)
                        ? number.ToString() : null;
                case PropertyKind.Bool:
                    if (string.Equals(value, "True",
                            StringComparison.OrdinalIgnoreCase))
                        return "True";
                    if (string.Equals(value, "False",
                            StringComparison.OrdinalIgnoreCase))
                        return "False";
                    return null;
                case PropertyKind.Enum:
                case PropertyKind.Color:
                    return value.Length > 0 ? value : null;
                case PropertyKind.Reference:
                    return value;
                default:
                    return value;
            }
        }

        private void OnCellEndEdit(object sender,
            DataGridViewCellEventArgs e)
        {
            if (_node == null || e.RowIndex < 0) return;
            DataGridViewRow row = _grid.Rows[e.RowIndex];
            var data = row.Tag as RowData;
            if (data == null || data.IsCategory) return;
            string name = Convert.ToString(row.Cells[0].Value);
            string value = Convert.ToString(
                row.Cells[1].Value) ?? "";
            if (name == "(Name)")
            {
                if (value.Trim() != data.Original &&
                    NameEdited != null)
                    NameEdited(this, value.Trim());
                return;
            }
            if (data.Info == null) return;
            if (value == data.Original) return;
            string raw = RawValue(data.Info, value);
            if (raw == null)
            {
                row.Cells[1].Value = data.Original.Length > 0
                    ? (object)data.Original : null;
                return;
            }
            // Back to the catalog default: drop the property
            // from the DFM, like Delphi. Layout/text values are
            // kept explicit (their defaults are contextual).
            string rawToSend = raw;
            if ((data.Info.Kind == PropertyKind.Bool ||
                 data.Info.Kind == PropertyKind.Enum ||
                 data.Info.Kind == PropertyKind.Color ||
                 data.Info.Kind == PropertyKind.Set) &&
                string.Equals(raw, data.Info.DefaultRaw,
                    StringComparison.OrdinalIgnoreCase))
                rawToSend = null;
            if (PropertyEdited != null)
                PropertyEdited(this, new PropertyEditEventArgs(
                    data.Info.Name, rawToSend));
        }

        private void OnEventCellEndEdit(object sender,
            DataGridViewCellEventArgs e)
        {
            if (_node == null || e.RowIndex < 0) return;
            DataGridViewRow row = _eventsGrid.Rows[e.RowIndex];
            var data = row.Tag as RowData;
            if (data == null || data.IsCategory ||
                data.Event == null) return;
            string handler = (Convert.ToString(
                row.Cells[1].Value) ?? "").Trim();
            if (handler == data.Original) return;
            if (handler.Length > 0 &&
                !DesignerSession.IsIdentifier(handler))
            {
                row.Cells[1].Value = data.Original;
                return;
            }
            if (EventEdited != null)
                EventEdited(this, new EventEditEventArgs(
                    data.Event.Name, handler,
                    data.Event.Signature));
        }

        private void OnEventDoubleClick(object sender,
            DataGridViewCellEventArgs e)
        {
            if (_node == null || e.RowIndex < 0) return;
            DataGridViewRow row = _eventsGrid.Rows[e.RowIndex];
            var data = row.Tag as RowData;
            if (data == null || data.IsCategory ||
                data.Event == null) return;
            string handler = data.Original;
            if (handler.Length == 0)
            {
                string suffix = data.Event.Name.StartsWith("On",
                    StringComparison.OrdinalIgnoreCase)
                    ? data.Event.Name.Substring(2)
                    : data.Event.Name;
                handler = _node.Name + suffix;
            }
            if (EventEdited != null)
                EventEdited(this, new EventEditEventArgs(
                    data.Event.Name, handler,
                    data.Event.Signature));
        }
    }

    public class PropertyEditEventArgs : EventArgs
    {
        public string Name { get; private set; }
        /// <summary>Raw DFM value; null removes the property.</summary>
        public string RawValue { get; private set; }

        public PropertyEditEventArgs(string name, string rawValue)
        {
            Name = name;
            RawValue = rawValue;
        }
    }

    public class EventEditEventArgs : EventArgs
    {
        public string EventName { get; private set; }
        public string HandlerName { get; private set; }
        public string Signature { get; private set; }

        public EventEditEventArgs(string eventName,
            string handlerName, string signature)
        {
            EventName = eventName;
            HandlerName = handlerName;
            Signature = signature;
        }
    }
}
