using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Component palette (toolbox): Delphi-style category groups,
    /// a search filter, and a small code-drawn icon per component.
    /// Picking raises ClassPicked; the shell arms the canvas
    /// placement mode with it. Category headers are not pickable.
    /// </summary>
    public class ComponentPalette : UserControl
    {
        private sealed class Row
        {
            public string Category;   // header row when Info is null
            public ControlInfo Info;
        }

        private static readonly string[] CategoryOrder =
        {
            "Standard", "Additional", "Data Controls",
            "Data Access", "System", "Menus & Dialogs"
        };

        private static readonly Dictionary<string, string> Categories =
            new Dictionary<string, string>
            {
                { "TButton", "Standard" },
                { "TEdit", "Standard" },
                { "TLabel", "Standard" },
                { "TMemo", "Standard" },
                { "TCheckBox", "Standard" },
                { "TRadioButton", "Standard" },
                { "TListBox", "Standard" },
                { "TComboBox", "Standard" },
                { "TPanel", "Standard" },
                { "TGroupBox", "Standard" },
                { "TImage", "Additional" },
                { "TShape", "Additional" },
                { "TBevel", "Additional" },
                { "TStaticText", "Additional" },
                { "TProgressBar", "Additional" },
                { "TTrackBar", "Additional" },
                { "TUpDown", "Additional" },
                { "TDateTimePicker", "Additional" },
                { "TPageControl", "Additional" },
                { "TTabSheet", "Additional" },
                { "TStringGrid", "Additional" },
                { "TDrawGrid", "Additional" },
                { "TTreeView", "Additional" },
                { "TListView", "Additional" },
                { "TDBGrid", "Data Controls" },
                { "TDBEdit", "Data Controls" },
                { "TDBText", "Data Controls" },
                { "TDBNavigator", "Data Controls" },
                { "TTimer", "System" },
                { "TMainMenu", "Menus & Dialogs" },
                { "TMenuItem", "Menus & Dialogs" },
                { "TPopupMenu", "Menus & Dialogs" },
                { "TOpenDialog", "Menus & Dialogs" },
                { "TSaveDialog", "Menus & Dialogs" }
            };

        private readonly TextBox _search = new TextBox();
        private readonly ListBox _list = new ListBox();
        private readonly List<Row> _rows = new List<Row>();
        private int _hoverIndex = -1;

        public event EventHandler<string> ClassPicked;

        public ComponentPalette()
        {
            BackColor = Theme.PanelBack;
            Font = Theme.UiFont;

            var searchHost = new Panel();
            searchHost.Dock = DockStyle.Top;
            searchHost.Height = 36;
            searchHost.BackColor = Theme.PanelBack;
            searchHost.Padding = new Padding(8, 6, 8, 4);
            _search.Dock = DockStyle.Fill;
            _search.Font = Theme.UiFont;
            _search.BorderStyle = BorderStyle.FixedSingle;
            _search.PlaceholderText = "Search components";
            _search.TextChanged += delegate { RebuildRows(); };
            searchHost.Controls.Add(_search);

            _list.Dock = DockStyle.Fill;
            _list.BorderStyle = BorderStyle.None;
            _list.BackColor = Theme.PanelBack;
            _list.Font = Theme.UiFont;
            _list.DrawMode = DrawMode.OwnerDrawFixed;
            _list.ItemHeight = 26;
            _list.IntegralHeight = false;
            _list.DrawItem += OnDrawItem;
            _list.MouseMove += OnListMouseMove;
            _list.MouseLeave += delegate
            {
                _hoverIndex = -1;
                _list.Invalidate();
            };
            _list.SelectedIndexChanged += OnSelectionChanged;

            Controls.Add(_list);
            Controls.Add(searchHost);
            Controls.Add(Theme.PanelHeader("Toolbox"));
            RebuildRows();
        }

        private void RebuildRows()
        {
            string filter = _search.Text.Trim();
            _rows.Clear();
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (string category in CategoryOrder)
            {
                var matches = new List<ControlInfo>();
                foreach (ControlInfo info in ControlCatalog.Controls)
                {
                    if (CategoryOf(info.ClassName) != category)
                        continue;
                    if (filter.Length > 0 &&
                        info.DisplayName.IndexOf(filter,
                            StringComparison.OrdinalIgnoreCase) < 0 &&
                        info.ClassName.IndexOf(filter,
                            StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    matches.Add(info);
                }
                if (matches.Count == 0) continue;
                AddRow(new Row { Category = category });
                foreach (ControlInfo info in matches)
                    AddRow(new Row { Info = info });
            }
            _list.EndUpdate();
        }

        private void AddRow(Row row)
        {
            _rows.Add(row);
            _list.Items.Add(row);
        }

        private static string CategoryOf(string className)
        {
            string category;
            return Categories.TryGetValue(className, out category)
                ? category : "Additional";
        }

        private void OnSelectionChanged(object sender, EventArgs e)
        {
            int index = _list.SelectedIndex;
            if (index < 0 || index >= _rows.Count) return;
            Row row = _rows[index];
            if (row.Info == null)
            {
                // Header rows cannot be picked; clear quietly.
                _list.SelectedIndex = -1;
                return;
            }
            if (ClassPicked != null)
                ClassPicked(this, row.Info.ClassName);
        }

        private void OnListMouseMove(object sender, MouseEventArgs e)
        {
            int index = _list.IndexFromPoint(e.Location);
            if (index != _hoverIndex)
            {
                _hoverIndex = index;
                _list.Invalidate();
            }
        }

        private void OnDrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _rows.Count) return;
            Row row = _rows[e.Index];
            Graphics g = e.Graphics;
            Rectangle bounds = e.Bounds;
            bool selected = (e.State & DrawItemState.Selected) != 0 &&
                row.Info != null;

            using (var back = new SolidBrush(selected
                       ? Theme.AccentSoft
                       : e.Index == _hoverIndex && row.Info != null
                           ? Theme.HoverBack : Theme.PanelBack))
                g.FillRectangle(back, bounds);

            if (row.Info == null)
            {
                TextRenderer.DrawText(g, row.Category.ToUpperInvariant(),
                    Theme.CategoryFont, new Rectangle(
                        bounds.X + 10, bounds.Y, bounds.Width - 10,
                        bounds.Height),
                    Theme.MutedText,
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.Left);
                return;
            }

            DrawIcon(g, row.Info.ClassName,
                bounds.X + 10, bounds.Y + (bounds.Height - 16) / 2);
            TextRenderer.DrawText(g, row.Info.DisplayName, Theme.UiFont,
                new Rectangle(bounds.X + 34, bounds.Y,
                    bounds.Width - 40, bounds.Height),
                selected ? Theme.Accent : Theme.Text,
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.Left |
                TextFormatFlags.EndEllipsis);
        }

        /// <summary>
        /// 16x16 component glyph drawn with plain shapes (no image
        /// assets): a bordered box plus a class-specific mark.
        /// </summary>
        private static void DrawIcon(Graphics g, string className,
            int x, int y)
        {
            using (var border = new Pen(Theme.MutedText))
            using (var fill = new SolidBrush(Theme.Surface))
            using (var accent = new SolidBrush(Theme.Accent))
            {
                g.FillRectangle(fill, x, y, 15, 15);
                g.DrawRectangle(border, x, y, 15, 15);
                switch (className)
                {
                    case "TButton":
                        g.FillRectangle(accent, x + 3, y + 5, 9, 5);
                        break;
                    case "TEdit":
                    case "TDBEdit":
                        g.FillRectangle(accent, x + 3, y + 4, 1, 7);
                        g.DrawLine(border, x + 5, y + 11, x + 12, y + 11);
                        break;
                    case "TLabel":
                    case "TStaticText":
                    case "TDBText":
                        TextRenderer.DrawText(g, "A", Theme.CategoryFont,
                            new Rectangle(x, y, 16, 16), Theme.Accent,
                            TextFormatFlags.HorizontalCenter |
                            TextFormatFlags.VerticalCenter);
                        break;
                    case "TMemo":
                        for (int line = 0; line < 3; line++)
                            g.DrawLine(border, x + 3, y + 4 + line * 4,
                                x + 12, y + 4 + line * 4);
                        break;
                    case "TCheckBox":
                        g.DrawRectangle(border, x + 3, y + 3, 9, 9);
                        g.DrawLine(new Pen(Theme.Accent, 2),
                            x + 4, y + 8, x + 7, y + 11);
                        g.DrawLine(new Pen(Theme.Accent, 2),
                            x + 7, y + 11, x + 12, y + 4);
                        break;
                    case "TRadioButton":
                        g.DrawEllipse(border, x + 3, y + 3, 9, 9);
                        g.FillEllipse(accent, x + 6, y + 6, 4, 4);
                        break;
                    case "TComboBox":
                        g.DrawLine(border, x + 2, y + 11, x + 9, y + 11);
                        g.FillPolygon(accent, new[]
                        {
                            new Point(x + 10, y + 6),
                            new Point(x + 14, y + 6),
                            new Point(x + 12, y + 10)
                        });
                        break;
                    case "TListBox":
                    case "TListView":
                        for (int line = 0; line < 3; line++)
                        {
                            g.FillRectangle(accent, x + 3,
                                y + 3 + line * 4, 2, 2);
                            g.DrawLine(border, x + 7, y + 4 + line * 4,
                                x + 12, y + 4 + line * 4);
                        }
                        break;
                    case "TPanel":
                    case "TGroupBox":
                    case "TPageControl":
                    case "TTabSheet":
                        g.DrawRectangle(border, x + 3, y + 5, 9, 7);
                        g.FillRectangle(accent, x + 3, y + 3, 5, 2);
                        break;
                    case "TImage":
                        g.FillEllipse(accent, x + 10, y + 3, 3, 3);
                        g.DrawPolygon(border, new[]
                        {
                            new Point(x + 2, y + 13),
                            new Point(x + 7, y + 7),
                            new Point(x + 10, y + 10),
                            new Point(x + 12, y + 8),
                            new Point(x + 14, y + 13)
                        });
                        break;
                    case "TShape":
                        g.DrawEllipse(new Pen(Theme.Accent), x + 3, y + 3,
                            9, 9);
                        break;
                    case "TBevel":
                        g.DrawLine(border, x + 3, y + 12, x + 12, y + 3);
                        g.DrawLine(border, x + 6, y + 12, x + 12, y + 6);
                        break;
                    case "TProgressBar":
                        g.FillRectangle(accent, x + 2, y + 6, 8, 4);
                        break;
                    case "TTrackBar":
                        g.DrawLine(border, x + 2, y + 8, x + 13, y + 8);
                        g.FillRectangle(accent, x + 7, y + 4, 3, 8);
                        break;
                    case "TUpDown":
                        g.FillPolygon(accent, new[]
                        {
                            new Point(x + 5, y + 7),
                            new Point(x + 11, y + 7),
                            new Point(x + 8, y + 3)
                        });
                        g.FillPolygon(accent, new[]
                        {
                            new Point(x + 5, y + 9),
                            new Point(x + 11, y + 9),
                            new Point(x + 8, y + 13)
                        });
                        break;
                    case "TDateTimePicker":
                        g.FillRectangle(accent, x + 2, y + 2, 11, 3);
                        g.FillRectangle(accent, x + 4, y + 8, 2, 2);
                        g.FillRectangle(accent, x + 8, y + 8, 2, 2);
                        break;
                    case "TStringGrid":
                    case "TDrawGrid":
                    case "TDBGrid":
                        g.DrawLine(border, x + 7, y + 1, x + 7, y + 14);
                        g.DrawLine(border, x + 1, y + 6, x + 14, y + 6);
                        g.DrawLine(border, x + 1, y + 10, x + 14, y + 10);
                        break;
                    case "TTreeView":
                        g.FillRectangle(accent, x + 3, y + 3, 3, 3);
                        g.DrawLine(border, x + 4, y + 6, x + 4, y + 11);
                        g.DrawLine(border, x + 4, y + 11, x + 8, y + 11);
                        g.FillRectangle(accent, x + 8, y + 10, 3, 3);
                        break;
                    case "TDBNavigator":
                        g.FillPolygon(accent, new[]
                        {
                            new Point(x + 4, y + 4),
                            new Point(x + 4, y + 12),
                            new Point(x + 10, y + 8)
                        });
                        g.FillRectangle(accent, x + 11, y + 4, 2, 8);
                        break;
                    case "TTimer":
                        g.DrawEllipse(border, x + 3, y + 3, 9, 9);
                        g.DrawLine(new Pen(Theme.Accent),
                            x + 7, y + 7, x + 7, y + 4);
                        g.DrawLine(new Pen(Theme.Accent),
                            x + 7, y + 7, x + 10, y + 8);
                        break;
                    case "TMainMenu":
                    case "TPopupMenu":
                    case "TMenuItem":
                        g.FillRectangle(accent, x + 2, y + 2, 11, 3);
                        g.DrawLine(border, x + 3, y + 8, x + 10, y + 8);
                        g.DrawLine(border, x + 3, y + 11, x + 10, y + 11);
                        break;
                    case "TOpenDialog":
                    case "TSaveDialog":
                        g.DrawRectangle(border, x + 3, y + 5, 9, 7);
                        g.FillRectangle(accent, x + 3, y + 3, 5, 2);
                        break;
                    default:
                        g.FillRectangle(accent, x + 5, y + 5, 5, 5);
                        break;
                }
            }
        }

        /// <summary>Clear the pick after a placement completes.</summary>
        public void ClearPick()
        {
            _list.SelectedIndex = -1;
        }
    }
}
