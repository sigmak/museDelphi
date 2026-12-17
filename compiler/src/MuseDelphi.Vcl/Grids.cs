using System;
using System.Collections.Generic;
using System.Windows.Forms;
using MuseDelphi.Db;

namespace MuseDelphi.Vcl
{
    /// <summary>
    /// Delphi TSelectCellEvent: procedure(Sender: TObject;
    /// ACol, ARow: Integer; var CanSelect: Boolean) of object.
    /// </summary>
    public delegate void TSelectCellEvent(
        object Sender, int ACol, int ARow, ref bool CanSelect);

    /// <summary>
    /// Delphi TTVChangedEvent: procedure(Sender: TObject;
    /// Node: TTreeNode) of object.
    /// </summary>
    public delegate void TTVChangedEvent(object Sender, TTreeNode Node);

    /// <summary>Cells[col, row] indexer for TStringGrid.</summary>
    public class TGridCells
    {
        private readonly TStringGrid _grid;

        public TGridCells(TStringGrid grid)
        {
            _grid = grid;
        }

        public string this[int col, int row]
        {
            get { return _grid.GetCell(col, row); }
            set { _grid.SetCell(col, row, value); }
        }
    }

    /// <summary>ColWidths[i] / RowHeights[i] indexer.</summary>
    public class TGridSizes
    {
        private readonly Func<int, int> _get;
        private readonly Action<int, int> _set;

        public TGridSizes(Func<int, int> get, Action<int, int> set)
        {
            _get = get;
            _set = set;
        }

        public int this[int index]
        {
            get { return _get(index); }
            set { _set(index, value); }
        }
    }

    /// <summary>
    /// Delphi TDrawGrid (subset), also the base of TStringGrid.
    ///
    /// Built on DataGridView rather than owner-drawn: rendering,
    /// scrolling, selection and cell editing come for free, and
    /// ColCount/RowCount/Cells map onto its columns/rows. Delphi
    /// fixed cells are approximated with frozen, shaded
    /// columns/rows (they stay visible and are not editable in
    /// practice); OnDrawCell custom painting is not mapped yet.
    /// </summary>
    public class TDrawGrid : DataGridView
    {
        private int _fixedCols = 1;
        private int _fixedRows = 1;
        private int _col;
        private int _row;
        private bool _revertingSelection;
        private TGridSizes _colWidths;
        private TGridSizes _rowHeights;

        public TDrawGrid()
        {
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            ColumnHeadersVisible = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.CellSelect;
            MultiSelect = false;
            // Delphi grids are read-only unless goEditing is set
            // (the DFM Options set is mapped in WinFormsCodeGen).
            ReadOnly = true;
            DefaultColWidth = 64;
            DefaultRowHeight = 24;
            ColCount = 5;
            RowCount = 5;
            ApplyFixed();
            Click += delegate { if (OnClick != null) OnClick(this); };
            CellEnter += OnCellEnter;
            HandleCreated += delegate { MoveCurrentCell(); };
            CurrentCellChanged += delegate
            {
                if (CurrentCell != null)
                {
                    _col = CurrentCell.ColumnIndex;
                    _row = CurrentCell.RowIndex;
                }
            };
        }

        public int DefaultColWidth { get; set; }
        public int DefaultRowHeight { get; set; }

        public int ColCount
        {
            get { return Columns.Count; }
            set
            {
                if (value < 0) value = 0;
                while (Columns.Count < value)
                {
                    var column = new DataGridViewTextBoxColumn();
                    column.Width = DefaultColWidth;
                    column.SortMode = DataGridViewColumnSortMode.NotSortable;
                    Columns.Add(column);
                }
                while (Columns.Count > value)
                    Columns.RemoveAt(Columns.Count - 1);
                ApplyFixed();
            }
        }

        public new int RowCount
        {
            get { return Rows.Count; }
            set
            {
                if (value < 0) value = 0;
                while (Rows.Count < value)
                {
                    int index = Rows.Add();
                    Rows[index].Height = DefaultRowHeight;
                }
                while (Rows.Count > value)
                    Rows.RemoveAt(Rows.Count - 1);
                ApplyFixed();
            }
        }

        public int FixedCols
        {
            get { return _fixedCols; }
            set
            {
                _fixedCols = Math.Max(0, value);
                ApplyFixed();
            }
        }

        public int FixedRows
        {
            get { return _fixedRows; }
            set
            {
                _fixedRows = Math.Max(0, value);
                ApplyFixed();
            }
        }

        // Frozen + shaded stands in for Delphi fixed cells.
        private void ApplyFixed()
        {
            for (int i = 0; i < Columns.Count; i++)
            {
                Columns[i].Frozen = i < _fixedCols;
                Columns[i].DefaultCellStyle.BackColor = i < _fixedCols
                    ? System.Drawing.SystemColors.Control
                    : System.Drawing.SystemColors.Window;
            }
            for (int i = 0; i < Rows.Count; i++)
            {
                Rows[i].Frozen = i < _fixedRows;
                if (i < _fixedRows)
                    Rows[i].DefaultCellStyle.BackColor =
                        System.Drawing.SystemColors.Control;
            }
        }

        public int Col
        {
            get { return _col; }
            set
            {
                _col = value;
                MoveCurrentCell();
            }
        }

        public int Row
        {
            get { return _row; }
            set
            {
                _row = value;
                MoveCurrentCell();
            }
        }

        private void MoveCurrentCell()
        {
            if (!IsHandleCreated) return;
            if (_col < 0 || _col >= Columns.Count ||
                _row < 0 || _row >= Rows.Count)
                return;
            CurrentCell = Rows[_row].Cells[_col];
        }

        public TGridSizes ColWidths
        {
            get
            {
                if (_colWidths == null)
                    _colWidths = new TGridSizes(
                        delegate(int i)
                        {
                            return i >= 0 && i < Columns.Count
                                ? Columns[i].Width : DefaultColWidth;
                        },
                        delegate(int i, int width)
                        {
                            if (i >= 0 && i < Columns.Count)
                                Columns[i].Width = Math.Max(1, width);
                        });
                return _colWidths;
            }
        }

        public TGridSizes RowHeights
        {
            get
            {
                if (_rowHeights == null)
                    _rowHeights = new TGridSizes(
                        delegate(int i)
                        {
                            return i >= 0 && i < Rows.Count
                                ? Rows[i].Height : DefaultRowHeight;
                        },
                        delegate(int i, int height)
                        {
                            if (i >= 0 && i < Rows.Count)
                                Rows[i].Height = Math.Max(1, height);
                        });
                return _rowHeights;
            }
        }

        private void OnCellEnter(object sender, DataGridViewCellEventArgs e)
        {
            int prevCol = _col;
            int prevRow = _row;
            _col = e.ColumnIndex;
            _row = e.RowIndex;
            if (OnSelectCell == null || _revertingSelection) return;
            bool canSelect = true;
            OnSelectCell(this, e.ColumnIndex, e.RowIndex, ref canSelect);
            if (!canSelect &&
                (prevCol != e.ColumnIndex || prevRow != e.RowIndex) &&
                prevCol >= 0 && prevCol < Columns.Count &&
                prevRow >= 0 && prevRow < Rows.Count)
            {
                // CellEnter cannot be cancelled; move back once the
                // current selection change has settled.
                _revertingSelection = true;
                BeginInvoke(new Action(delegate
                {
                    _revertingSelection = false;
                    _col = prevCol;
                    _row = prevRow;
                    MoveCurrentCell();
                }));
            }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TSelectCellEvent OnSelectCell { get; set; }
    }

    /// <summary>Delphi TStringGrid (subset): TDrawGrid + Cells.</summary>
    public class TStringGrid : TDrawGrid
    {
        private TGridCells _cells;

        public TGridCells Cells
        {
            get
            {
                if (_cells == null) _cells = new TGridCells(this);
                return _cells;
            }
        }

        internal string GetCell(int col, int row)
        {
            if (col < 0 || col >= ColCount || row < 0 || row >= RowCount)
                return "";
            object value = Rows[row].Cells[col].Value;
            return value == null ? "" : value.ToString();
        }

        internal void SetCell(int col, int row, string value)
        {
            if (col < 0 || row < 0) return;
            // Delphi raises out of range; growing is friendlier for
            // code that fills cells before sizing the grid.
            if (col >= ColCount) ColCount = col + 1;
            if (row >= RowCount) RowCount = row + 1;
            Rows[row].Cells[col].Value = value ?? "";
        }
    }

    /// <summary>One TDBGrid column (subset of TColumn).</summary>
    public class TDBGridColumn
    {
        private readonly DataGridViewColumn _column;

        internal TDBGridColumn(DataGridViewColumn column)
        {
            _column = column;
        }

        public string FieldName
        {
            get { return _column.Name; }
            set { _column.Name = value ?? ""; }
        }

        public string Title
        {
            get { return _column.HeaderText; }
            set { _column.HeaderText = value ?? ""; }
        }

        public int Width
        {
            get { return _column.Width; }
            set { _column.Width = Math.Max(1, value); }
        }

        public bool Visible
        {
            get { return _column.Visible; }
            set { _column.Visible = value; }
        }
    }

    /// <summary>TDBGrid.Columns collection (subset).</summary>
    public class TDBGridColumns
    {
        private readonly TDBGrid _grid;

        internal TDBGridColumns(TDBGrid grid)
        {
            _grid = grid;
        }

        public int Count
        {
            get { return _grid.GridColumns.Count; }
        }

        public TDBGridColumn this[int index]
        {
            get { return new TDBGridColumn(_grid.GridColumns[index]); }
        }
    }

    /// <summary>
    /// Delphi TDBGrid (subset): shows the DataSource dataset's
    /// rows with auto-created columns and keeps the selected row
    /// and the dataset cursor in sync both ways. A guard flag
    /// plus a RecNo equality check keep the two directions from
    /// recursing: grid selection sets RecNo (dataset notifies,
    /// refresh sees the same row and only re-selects it), and a
    /// dataset scroll refreshes under the guard so the resulting
    /// selection change does not move the cursor again.
    /// Cell editing write-back is not mapped yet (ReadOnly).
    /// </summary>
    public class TDBGrid : DataGridView
    {
        private TDataSource _dataSource;
        private TDBGridColumns _columns;
        private bool _refreshing;

        public TDBGrid()
        {
            AllowUserToAddRows = false;
            AllowUserToDeleteRows = false;
            RowHeadersVisible = false;
            SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            MultiSelect = false;
            ReadOnly = true;
            Click += delegate { if (OnClick != null) OnClick(this); };
            SelectionChanged += OnSelectionChanged;
            // DataSource is usually assigned in InitializeComponent,
            // before the handle exists; refresh again once shown so
            // the current-row selection lands.
            HandleCreated += delegate { RefreshFromDataSet(); };
        }

        internal DataGridViewColumnCollection GridColumns
        {
            get { return base.Columns; }
        }

        public new TDBGridColumns Columns
        {
            get
            {
                if (_columns == null) _columns = new TDBGridColumns(this);
                return _columns;
            }
        }

        public new TDataSource DataSource
        {
            get { return _dataSource; }
            set
            {
                if (_dataSource == value) return;
                if (_dataSource != null)
                    _dataSource.Changed -= OnDataSourceChanged;
                _dataSource = value;
                if (_dataSource != null)
                    _dataSource.Changed += OnDataSourceChanged;
                RefreshFromDataSet();
            }
        }

        private void OnDataSourceChanged(TDataSource source)
        {
            RefreshFromDataSet();
        }

        private TDataSet DataSet
        {
            get { return _dataSource == null ? null : _dataSource.DataSet; }
        }

        private void RefreshFromDataSet()
        {
            if (_refreshing) return;
            _refreshing = true;
            try
            {
                TDataSet dataSet = DataSet;
                bool active = dataSet != null &&
                    dataSet.State != TDataSetState.dsInactive;
                int fieldCount = active ? dataSet.FieldCount : 0;
                int recordCount = active ? dataSet.RecordCount : 0;

                bool sameStructure =
                    base.Columns.Count == fieldCount &&
                    Rows.Count == recordCount;
                if (sameStructure)
                {
                    for (int c = 0; c < fieldCount; c++)
                        if (base.Columns[c].Name !=
                            dataSet.GetFieldName(c))
                        {
                            sameStructure = false;
                            break;
                        }
                }

                if (!sameStructure)
                {
                    Rows.Clear();
                    base.Columns.Clear();
                    for (int c = 0; c < fieldCount; c++)
                    {
                        var column = new DataGridViewTextBoxColumn();
                        column.Name = dataSet.GetFieldName(c);
                        column.HeaderText = dataSet.GetFieldName(c);
                        column.SortMode =
                            DataGridViewColumnSortMode.NotSortable;
                        base.Columns.Add(column);
                    }
                    for (int r = 0; r < recordCount; r++)
                        Rows.Add();
                }

                for (int r = 0; r < recordCount; r++)
                    for (int c = 0; c < fieldCount; c++)
                        Rows[r].Cells[c].Value =
                            dataSet.GetValueText(r, c);

                if (active && recordCount > 0 && fieldCount > 0)
                {
                    int row = Math.Max(0, Math.Min(
                        recordCount - 1, dataSet.RecNo - 1));
                    if (IsHandleCreated)
                        CurrentCell = Rows[row].Cells[0];
                    Rows[row].Selected = true;
                }
            }
            finally
            {
                _refreshing = false;
            }
        }

        private void OnSelectionChanged(object sender, EventArgs e)
        {
            if (_refreshing) return;
            TDataSet dataSet = DataSet;
            if (dataSet == null ||
                dataSet.State == TDataSetState.dsInactive ||
                CurrentCell == null)
                return;
            int row = CurrentCell.RowIndex;
            if (row >= 0 && row < dataSet.RecordCount &&
                dataSet.RecNo != row + 1)
                dataSet.RecNo = row + 1;
        }

        public new TNotifyEvent OnClick { get; set; }
    }

    /// <summary>
    /// Delphi TDBEdit (subset): shows/edits one field of the
    /// DataSource dataset's current record. Typing puts the
    /// dataset into edit mode (when AutoEdit); leaving the
    /// control posts, like Delphi's data link.
    /// </summary>
    public class TDBEdit : TextBox
    {
        private TDataSource _dataSource;
        private string _dataField = "";
        private bool _refreshing;

        public TDBEdit()
        {
            TextChanged += OnTextChanged;
            Leave += delegate { PostIfEditing(); };
        }

        public TDataSource DataSource
        {
            get { return _dataSource; }
            set
            {
                if (_dataSource == value) return;
                if (_dataSource != null)
                    _dataSource.Changed -= OnDataSourceChanged;
                _dataSource = value;
                if (_dataSource != null)
                    _dataSource.Changed += OnDataSourceChanged;
                RefreshFromField();
            }
        }

        public string DataField
        {
            get { return _dataField; }
            set
            {
                _dataField = value ?? "";
                RefreshFromField();
            }
        }

        private TDataSet DataSet
        {
            get { return _dataSource == null ? null : _dataSource.DataSet; }
        }

        private TField Field
        {
            get
            {
                TDataSet dataSet = DataSet;
                if (dataSet == null || _dataField.Length == 0 ||
                    dataSet.State == TDataSetState.dsInactive)
                    return null;
                return dataSet.FindField(_dataField);
            }
        }

        private void OnDataSourceChanged(TDataSource source)
        {
            // While the user is editing this field, the dataset
            // notifies about the state change; do not overwrite
            // the text being typed.
            TDataSet dataSet = DataSet;
            if (Focused && dataSet != null &&
                (dataSet.State == TDataSetState.dsEdit ||
                 dataSet.State == TDataSetState.dsInsert))
                return;
            RefreshFromField();
        }

        private void RefreshFromField()
        {
            TField field = Field;
            string text = field == null ? "" : field.AsString;
            if (Text == text) return;
            _refreshing = true;
            try { Text = text; }
            finally { _refreshing = false; }
        }

        private void OnTextChanged(object sender, EventArgs e)
        {
            if (_refreshing) return;
            TDataSet dataSet = DataSet;
            TField field = Field;
            if (dataSet == null || field == null) return;
            try
            {
                if (dataSet.State == TDataSetState.dsBrowse)
                {
                    if (!_dataSource.AutoEdit) return;
                    dataSet.Edit();
                }
                field.AsString = Text;
            }
            catch (FormatException)
            {
                // Partial input for a numeric field; Delphi
                // reports it on post, here it just does not stick.
            }
            catch (OverflowException) { }
            catch (InvalidCastException) { }
            catch (EDatabaseError) { }
            if (OnChange != null) OnChange(this);
        }

        private void PostIfEditing()
        {
            TDataSet dataSet = DataSet;
            if (dataSet == null) return;
            if (dataSet.State == TDataSetState.dsEdit ||
                dataSet.State == TDataSetState.dsInsert)
            {
                try { dataSet.Post(); }
                catch (EDatabaseError) { }
            }
        }

        public TNotifyEvent OnChange { get; set; }
    }

    /// <summary>Delphi TDBText (subset): read-only field display.</summary>
    public class TDBText : Label
    {
        private TDataSource _dataSource;
        private string _dataField = "";

        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public TDataSource DataSource
        {
            get { return _dataSource; }
            set
            {
                if (_dataSource == value) return;
                if (_dataSource != null)
                    _dataSource.Changed -= OnDataSourceChanged;
                _dataSource = value;
                if (_dataSource != null)
                    _dataSource.Changed += OnDataSourceChanged;
                RefreshFromField();
            }
        }

        public string DataField
        {
            get { return _dataField; }
            set
            {
                _dataField = value ?? "";
                RefreshFromField();
            }
        }

        private void OnDataSourceChanged(TDataSource source)
        {
            RefreshFromField();
        }

        private void RefreshFromField()
        {
            TDataSet dataSet =
                _dataSource == null ? null : _dataSource.DataSet;
            TField field = null;
            if (dataSet != null && _dataField.Length > 0 &&
                dataSet.State != TDataSetState.dsInactive)
                field = dataSet.FindField(_dataField);
            Text = field == null ? "" : field.AsString;
        }
    }

    /// <summary>
    /// Delphi TDBNavigator (subset): First/Prior/Next/Last/
    /// Insert/Delete/Edit/Post/Cancel/Refresh buttons over the
    /// DataSource dataset. Delphi glyphs become text labels.
    /// </summary>
    public class TDBNavigator : Panel
    {
        private TDataSource _dataSource;
        private readonly List<Button> _buttons = new List<Button>();

        private static readonly string[] Captions =
        {
            "|<", "<", ">", ">|", "+", "-", "Edit", "Post", "Cancel",
            "Refresh"
        };

        public TDBNavigator()
        {
            BorderStyle = BorderStyle.FixedSingle;
            int x = 0;
            for (int i = 0; i < Captions.Length; i++)
            {
                int index = i;
                var button = new Button();
                button.Text = Captions[i];
                button.Left = x;
                button.Top = 0;
                button.Width = Captions[i].Length > 2 ? 52 : 28;
                button.Height = 24;
                button.Click += delegate { Navigate(index); };
                Controls.Add(button);
                _buttons.Add(button);
                x += button.Width;
            }
            Width = x + 2;
            Height = 26;
            UpdateButtons();
        }

        // Delphi VisibleButtons set from the DFM, kept as text.
        public string VisibleButtons { get; set; } = "";

        public TDataSource DataSource
        {
            get { return _dataSource; }
            set
            {
                if (_dataSource == value) return;
                if (_dataSource != null)
                    _dataSource.Changed -= OnDataSourceChanged;
                _dataSource = value;
                if (_dataSource != null)
                    _dataSource.Changed += OnDataSourceChanged;
                UpdateButtons();
            }
        }

        private TDataSet DataSet
        {
            get { return _dataSource == null ? null : _dataSource.DataSet; }
        }

        private void OnDataSourceChanged(TDataSource source)
        {
            UpdateButtons();
        }

        private void Navigate(int index)
        {
            TDataSet dataSet = DataSet;
            if (dataSet == null ||
                dataSet.State == TDataSetState.dsInactive)
                return;
            try
            {
                switch (index)
                {
                    case 0: dataSet.First(); break;
                    case 1: dataSet.Prior(); break;
                    case 2: dataSet.Next(); break;
                    case 3: dataSet.Last(); break;
                    case 4: dataSet.Insert(); break;
                    case 5: dataSet.Delete(); break;
                    case 6: dataSet.Edit(); break;
                    case 7: dataSet.Post(); break;
                    case 8: dataSet.Cancel(); break;
                    case 9:
                        int recNo = dataSet.RecNo;
                        dataSet.Close();
                        dataSet.Open();
                        if (recNo >= 1 &&
                            recNo <= dataSet.RecordCount)
                            dataSet.RecNo = recNo;
                        break;
                }
            }
            catch (EDatabaseError)
            {
                // e.g. Edit on an empty dataset; Delphi shows the
                // error, the navigator just stays put.
            }
            UpdateButtons();
            if (OnClick != null) OnClick(this);
        }

        private void UpdateButtons()
        {
            TDataSet dataSet = DataSet;
            bool active = dataSet != null &&
                dataSet.State != TDataSetState.dsInactive;
            bool editing = active &&
                (dataSet.State == TDataSetState.dsEdit ||
                 dataSet.State == TDataSetState.dsInsert);
            bool hasRecords = active && dataSet.RecordCount > 0;
            for (int i = 0; i < _buttons.Count; i++)
            {
                bool enabled;
                switch (i)
                {
                    case 0:
                    case 1:
                        enabled = hasRecords && !dataSet.Bof;
                        break;
                    case 2:
                    case 3:
                        enabled = hasRecords && !dataSet.Eof;
                        break;
                    case 4:
                        enabled = active && !editing;
                        break;
                    case 5:
                    case 6:
                        enabled = hasRecords && !editing;
                        break;
                    case 7:
                    case 8:
                        enabled = editing;
                        break;
                    default:
                        enabled = active;
                        break;
                }
                _buttons[i].Enabled = enabled;
            }
        }

        public new TNotifyEvent OnClick { get; set; }
    }

    /// <summary>
    /// Delphi TTreeNode (subset): a wrapper over a WinForms
    /// TreeNode; instances are created on demand, node data
    /// lives in TreeNode.Tag.
    /// </summary>
    public class TTreeNode
    {
        private readonly TTreeView _owner;
        internal readonly TreeNode Node;

        internal TTreeNode(TTreeView owner, TreeNode node)
        {
            _owner = owner;
            Node = node;
        }

        public string Text
        {
            get { return Node.Text; }
            set { Node.Text = value ?? ""; }
        }

        public object Data
        {
            get { return Node.Tag; }
            set { Node.Tag = value; }
        }

        public bool Selected
        {
            get { return _owner.SelectedNode == Node; }
            set
            {
                if (value) _owner.SelectedNode = Node;
            }
        }

        public int Index
        {
            get { return Node.Index; }
        }

        public int Level
        {
            get { return Node.Level; }
        }

        public TTreeNode Parent
        {
            get
            {
                return Node.Parent == null
                    ? null : new TTreeNode(_owner, Node.Parent);
            }
        }

        public bool HasChildren
        {
            get { return Node.Nodes.Count > 0; }
        }

        public int Count
        {
            get { return Node.Nodes.Count; }
        }

        public TTreeNode this[int index]
        {
            get { return new TTreeNode(_owner, Node.Nodes[index]); }
        }

        public void Expand()
        {
            Node.Expand();
        }

        public void Collapse()
        {
            Node.Collapse();
        }

        public void Delete()
        {
            Node.Remove();
        }

        public void MakeVisible()
        {
            Node.EnsureVisible();
        }
    }

    /// <summary>Delphi TTreeNodes (Items) collection, subset.</summary>
    public class TTreeNodes
    {
        private readonly TTreeView _owner;

        internal TTreeNodes(TTreeView owner)
        {
            _owner = owner;
        }

        // Delphi Count / Items[i] cover every node, flattened.
        public int Count
        {
            get { return Flatten().Count; }
        }

        public TTreeNode this[int index]
        {
            get { return Flatten()[index]; }
        }

        private List<TTreeNode> Flatten()
        {
            var list = new List<TTreeNode>();
            foreach (TreeNode node in _owner.Nodes)
                FlattenInto(list, node);
            return list;
        }

        private void FlattenInto(List<TTreeNode> list, TreeNode node)
        {
            list.Add(new TTreeNode(_owner, node));
            foreach (TreeNode child in node.Nodes)
                FlattenInto(list, child);
        }

        // Delphi Add: sibling after Node (nil = new root at end).
        public TTreeNode Add(TTreeNode node, string text)
        {
            return AddObject(node, text, null);
        }

        public TTreeNode AddObject(TTreeNode node, string text, object data)
        {
            var created = new TreeNode(text ?? "");
            created.Tag = data;
            if (node == null)
                _owner.Nodes.Add(created);
            else if (node.Node.Parent == null)
                _owner.Nodes.Insert(node.Node.Index + 1, created);
            else
                node.Node.Parent.Nodes.Insert(
                    node.Node.Index + 1, created);
            return new TTreeNode(_owner, created);
        }

        public TTreeNode AddChild(TTreeNode node, string text)
        {
            return AddChildObject(node, text, null);
        }

        public TTreeNode AddChildObject(
            TTreeNode node, string text, object data)
        {
            if (node == null) return AddObject(null, text, data);
            var created = new TreeNode(text ?? "");
            created.Tag = data;
            node.Node.Nodes.Add(created);
            return new TTreeNode(_owner, created);
        }

        public TTreeNode GetFirstNode()
        {
            return _owner.Nodes.Count == 0
                ? null : new TTreeNode(_owner, _owner.Nodes[0]);
        }

        public void Clear()
        {
            _owner.Nodes.Clear();
        }
    }

    /// <summary>
    /// Delphi TTreeView (subset). DFM Items.Data (binary node
    /// stream) is not decoded yet; nodes are added from code.
    /// </summary>
    public class TTreeView : TreeView
    {
        private TTreeNodes _items;

        public TTreeView()
        {
            HideSelection = false;
            AfterSelect += delegate(object sender, TreeViewEventArgs e)
            {
                if (OnChange != null)
                    OnChange(this, new TTreeNode(this, e.Node));
            };
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public TTreeNodes Items
        {
            get
            {
                if (_items == null) _items = new TTreeNodes(this);
                return _items;
            }
        }

        public TTreeNode Selected
        {
            get
            {
                return SelectedNode == null
                    ? null : new TTreeNode(this, SelectedNode);
            }
            set
            {
                SelectedNode = value == null ? null : value.Node;
            }
        }

        public TTVChangedEvent OnChange { get; set; }
        public new TNotifyEvent OnClick { get; set; }
    }

    /// <summary>Delphi TListColumn (subset).</summary>
    public class TListColumn
    {
        private readonly ColumnHeader _column;

        internal TListColumn(ColumnHeader column)
        {
            _column = column;
        }

        public string Caption
        {
            get { return _column.Text; }
            set { _column.Text = value ?? ""; }
        }

        public int Width
        {
            get { return _column.Width; }
            set { _column.Width = Math.Max(0, value); }
        }
    }

    /// <summary>Delphi TListColumns collection (subset).</summary>
    public class TListColumns
    {
        private readonly TListView _owner;

        internal TListColumns(TListView owner)
        {
            _owner = owner;
        }

        public int Count
        {
            get { return _owner.ListColumns.Count; }
        }

        public TListColumn this[int index]
        {
            get { return new TListColumn(_owner.ListColumns[index]); }
        }

        public TListColumn Add()
        {
            ColumnHeader column = _owner.ListColumns.Add("");
            return new TListColumn(column);
        }

        public void Clear()
        {
            _owner.ListColumns.Clear();
        }
    }

    /// <summary>
    /// Delphi TStrings-like SubItems: SubItems[0] is the first
    /// sub-item (WinForms keeps the item itself at index 0).
    /// </summary>
    public class TListSubItems
    {
        private readonly ListViewItem _item;

        internal TListSubItems(ListViewItem item)
        {
            _item = item;
        }

        public int Count
        {
            get { return Math.Max(0, _item.SubItems.Count - 1); }
        }

        public string this[int index]
        {
            get
            {
                int i = index + 1;
                return i >= 0 && i < _item.SubItems.Count
                    ? _item.SubItems[i].Text : "";
            }
            set
            {
                int i = index + 1;
                while (_item.SubItems.Count <= i)
                    _item.SubItems.Add("");
                _item.SubItems[i].Text = value ?? "";
            }
        }

        public int Add(string s)
        {
            _item.SubItems.Add(s ?? "");
            return Count - 1;
        }

        public void Clear()
        {
            while (_item.SubItems.Count > 1)
                _item.SubItems.RemoveAt(_item.SubItems.Count - 1);
        }
    }

    /// <summary>Delphi TListItem (subset).</summary>
    public class TListItem
    {
        private readonly TListView _owner;
        internal readonly ListViewItem Item;
        private TListSubItems _subItems;

        internal TListItem(TListView owner, ListViewItem item)
        {
            _owner = owner;
            Item = item;
        }

        public string Caption
        {
            get { return Item.Text; }
            set { Item.Text = value ?? ""; }
        }

        public TListSubItems SubItems
        {
            get
            {
                if (_subItems == null)
                    _subItems = new TListSubItems(Item);
                return _subItems;
            }
        }

        public object Data
        {
            get { return Item.Tag; }
            set { Item.Tag = value; }
        }

        public int Index
        {
            get { return Item.Index; }
        }

        public bool Selected
        {
            get { return Item.Selected; }
            set { Item.Selected = value; }
        }

        public void Delete()
        {
            Item.Remove();
        }
    }

    /// <summary>Delphi TListItems collection (subset).</summary>
    public class TListItems
    {
        private readonly TListView _owner;

        internal TListItems(TListView owner)
        {
            _owner = owner;
        }

        public int Count
        {
            get { return _owner.ListItems.Count; }
        }

        public TListItem this[int index]
        {
            get { return new TListItem(_owner, _owner.ListItems[index]); }
        }

        public TListItem Add()
        {
            ListViewItem item = _owner.ListItems.Add("");
            return new TListItem(_owner, item);
        }

        public void Clear()
        {
            _owner.ListItems.Clear();
        }
    }

    /// <summary>
    /// Delphi TListView (subset). ViewStyle keeps the Delphi
    /// ident (vsReport, vsIcon, ...) and maps to WinForms View.
    /// OnChange is TNotifyEvent here; Delphi's TLVChangeEvent
    /// (Item/Change parameters) is not mapped yet.
    /// </summary>
    public class TListView : ListView
    {
        private TListColumns _columns;
        private TListItems _items;
        private string _viewStyle = "vsIcon";

        public TListView()
        {
            FullRowSelect = true;
            HideSelection = false;
            Click += delegate { if (OnClick != null) OnClick(this); };
            DoubleClick += delegate
            {
                if (OnDblClick != null) OnDblClick(this);
            };
            SelectedIndexChanged += delegate
            {
                if (OnChange != null) OnChange(this);
            };
        }

        internal ListView.ColumnHeaderCollection ListColumns
        {
            get { return base.Columns; }
        }

        internal ListView.ListViewItemCollection ListItems
        {
            get { return base.Items; }
        }

        public new TListColumns Columns
        {
            get
            {
                if (_columns == null) _columns = new TListColumns(this);
                return _columns;
            }
        }

        public new TListItems Items
        {
            get
            {
                if (_items == null) _items = new TListItems(this);
                return _items;
            }
        }

        public string ViewStyle
        {
            get { return _viewStyle; }
            set
            {
                _viewStyle = value ?? "vsIcon";
                switch (_viewStyle)
                {
                    case "vsReport": View = View.Details; break;
                    case "vsList": View = View.List; break;
                    case "vsSmallIcon": View = View.SmallIcon; break;
                    case "vsTile": View = View.Tile; break;
                    default: View = View.LargeIcon; break;
                }
            }
        }

        public TListItem Selected
        {
            get
            {
                return SelectedItems.Count == 0
                    ? null : new TListItem(this, SelectedItems[0]);
            }
            set
            {
                SelectedItems.Clear();
                if (value != null) value.Item.Selected = true;
            }
        }

        public int ItemIndex
        {
            get
            {
                return SelectedIndices.Count == 0
                    ? -1 : SelectedIndices[0];
            }
            set
            {
                SelectedIndices.Clear();
                if (value >= 0 && value < base.Items.Count)
                    SelectedIndices.Add(value);
            }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnChange { get; set; }
        public TNotifyEvent OnDblClick { get; set; }
    }
}
