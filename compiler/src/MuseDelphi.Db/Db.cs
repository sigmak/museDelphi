using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Globalization;
using MuseDelphi.Runtime;

namespace MuseDelphi.Db
{
    /// <summary>Delphi EDatabaseError.</summary>
    public class EDatabaseError : MuseDelphi.Runtime.Exception
    {
        public EDatabaseError() { }
        public EDatabaseError(string message) : base(message) { }
    }

    /// <summary>Delphi TFieldType (subset, DB.pas order).</summary>
    public enum TFieldType
    {
        ftUnknown, ftString, ftSmallint, ftInteger, ftWord, ftBoolean,
        ftFloat, ftCurrency, ftBCD, ftDate, ftTime, ftDateTime,
        ftBytes, ftVarBytes, ftAutoInc, ftBlob, ftMemo, ftGraphic,
        ftFmtMemo, ftParadoxOle, ftDBaseOle, ftTypedBinary, ftCursor,
        ftFixedChar, ftWideString, ftLargeint, ftADT, ftArray,
        ftReference, ftDataSet, ftOraBlob, ftOraClob, ftVariant,
        ftInterface, ftIDispatch, ftGuid
    }

    /// <summary>Delphi TDataSetState (subset).</summary>
    public enum TDataSetState
    {
        dsInactive, dsBrowse, dsEdit, dsInsert, dsSetKey, dsCalcFields,
        dsFilter, dsNewValue, dsOldValue, dsCurValue, dsBlockRead,
        dsInternalCalc, dsOpening
    }

    /// <summary>Delphi TDataSetNotifyEvent.</summary>
    public delegate void TDataSetNotifyEvent(TDataSet DataSet);

    /// <summary>Delphi TDataChangeEvent (TDataSource.OnDataChange).</summary>
    public delegate void TDataChangeEvent(object Sender, TField Field);

    internal static class DbUtil
    {
        internal static Type ClrType(TFieldType type)
        {
            switch (type)
            {
                case TFieldType.ftString:
                case TFieldType.ftWideString:
                case TFieldType.ftFixedChar:
                case TFieldType.ftMemo:
                case TFieldType.ftFmtMemo:
                case TFieldType.ftGuid:
                    return typeof(string);
                case TFieldType.ftSmallint:
                case TFieldType.ftWord:
                    return typeof(short);
                case TFieldType.ftInteger:
                case TFieldType.ftAutoInc:
                    return typeof(int);
                case TFieldType.ftLargeint:
                    return typeof(long);
                case TFieldType.ftBoolean:
                    return typeof(bool);
                case TFieldType.ftFloat:
                case TFieldType.ftCurrency:
                case TFieldType.ftBCD:
                    return typeof(double);
                case TFieldType.ftDate:
                case TFieldType.ftTime:
                case TFieldType.ftDateTime:
                    return typeof(DateTime);
                case TFieldType.ftBytes:
                case TFieldType.ftVarBytes:
                case TFieldType.ftBlob:
                case TFieldType.ftGraphic:
                    return typeof(byte[]);
                default:
                    return typeof(object);
            }
        }

        internal static TFieldType FieldTypeOf(Type clr)
        {
            if (clr == typeof(string)) return TFieldType.ftString;
            if (clr == typeof(short) || clr == typeof(byte))
                return TFieldType.ftSmallint;
            if (clr == typeof(int)) return TFieldType.ftInteger;
            if (clr == typeof(long)) return TFieldType.ftLargeint;
            if (clr == typeof(bool)) return TFieldType.ftBoolean;
            if (clr == typeof(double) || clr == typeof(float) ||
                clr == typeof(decimal)) return TFieldType.ftFloat;
            if (clr == typeof(DateTime)) return TFieldType.ftDateTime;
            if (clr == typeof(byte[])) return TFieldType.ftBlob;
            return TFieldType.ftUnknown;
        }

        internal static string ToText(object value)
        {
            if (value == null || value == DBNull.Value) return "";
            if (value is bool) return (bool)value ? "True" : "False";
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Delphi TField: a column of the current record. Instances are
    /// created on demand by FieldByName/Fields and always read/write
    /// the dataset's current (or editing) row.
    /// </summary>
    public class TField
    {
        private readonly TDataSet _dataSet;
        private readonly DataColumn _column;

        internal TField(TDataSet dataSet, DataColumn column)
        {
            _dataSet = dataSet;
            _column = column;
        }

        public string FieldName { get { return _column.ColumnName; } }
        public string Name { get { return _column.ColumnName; } }
        public int Index { get { return _column.Ordinal; } }

        public TFieldType DataType
        {
            get { return DbUtil.FieldTypeOf(_column.DataType); }
        }

        public int Size
        {
            get { return _column.MaxLength > 0 ? _column.MaxLength : 0; }
        }

        public bool IsNull
        {
            get
            {
                DataRow row = _dataSet.CurrentRow;
                return row == null || row.IsNull(_column);
            }
        }

        public object Value
        {
            get
            {
                DataRow row = _dataSet.CurrentRow;
                if (row == null || row.IsNull(_column)) return null;
                return row[_column];
            }
            set
            {
                DataRow row = _dataSet.EditRow;
                if (value == null) row[_column] = DBNull.Value;
                else row[_column] = ConvertValue(value);
            }
        }

        private object ConvertValue(object value)
        {
            Type target = _column.DataType;
            if (target == typeof(object) || target.IsInstanceOfType(value))
                return value;
            return Convert.ChangeType(value, target,
                CultureInfo.InvariantCulture);
        }

        public string AsString
        {
            get { return DbUtil.ToText(Value); }
            set { Value = value ?? ""; }
        }

        public int AsInteger
        {
            get
            {
                object v = Value;
                return v == null ? 0 : Convert.ToInt32(v,
                    CultureInfo.InvariantCulture);
            }
            set { Value = value; }
        }

        public double AsFloat
        {
            get
            {
                object v = Value;
                return v == null ? 0 : Convert.ToDouble(v,
                    CultureInfo.InvariantCulture);
            }
            set { Value = value; }
        }

        public bool AsBoolean
        {
            get
            {
                object v = Value;
                if (v == null) return false;
                if (v is bool) return (bool)v;
                return Convert.ToBoolean(v, CultureInfo.InvariantCulture);
            }
            set { Value = value; }
        }

        public DateTime AsDateTime
        {
            get
            {
                object v = Value;
                return v == null ? DateTime.MinValue
                    : Convert.ToDateTime(v, CultureInfo.InvariantCulture);
            }
            set { Value = value; }
        }

        public void Clear()
        {
            Value = null;
        }
    }

    /// <summary>Delphi TFields: Fields[i] / Fields.Count.</summary>
    public class TFields
    {
        private readonly TDataSet _dataSet;

        internal TFields(TDataSet dataSet)
        {
            _dataSet = dataSet;
        }

        public int Count
        {
            get
            {
                return _dataSet.Table == null
                    ? 0 : _dataSet.Table.Columns.Count;
            }
        }

        public TField this[int index]
        {
            get
            {
                return new TField(_dataSet,
                    _dataSet.Table.Columns[index]);
            }
        }

        public TField FindField(string fieldName)
        {
            return _dataSet.FindField(fieldName);
        }
    }

    /// <summary>Delphi TFieldDef.</summary>
    public class TFieldDef
    {
        public string Name { get; set; }
        public TFieldType DataType { get; set; }
        public int Size { get; set; }

        internal TFieldDef(string name, TFieldType dataType, int size)
        {
            Name = name;
            DataType = dataType;
            Size = size;
        }
    }

    /// <summary>Delphi TFieldDefs: FieldDefs.Add('Name', ftString, 50).</summary>
    public class TFieldDefs
    {
        private readonly List<TFieldDef> _items = new List<TFieldDef>();

        public int Count { get { return _items.Count; } }

        public TFieldDef this[int index]
        {
            get { return _items[index]; }
        }

        public TFieldDef Add(string name, TFieldType dataType)
        {
            return Add(name, dataType, 0);
        }

        public TFieldDef Add(string name, TFieldType dataType, int size)
        {
            var def = new TFieldDef(name, dataType, size);
            _items.Add(def);
            return def;
        }

        public void Clear()
        {
            _items.Clear();
        }

        public TFieldDef Find(string name)
        {
            foreach (TFieldDef def in _items)
                if (string.Equals(def.Name, name,
                        StringComparison.OrdinalIgnoreCase))
                    return def;
            return null;
        }

        internal List<TFieldDef> Items { get { return _items; } }
    }

    /// <summary>
    /// Delphi TDataSet core: an in-memory cursor over a
    /// System.Data.DataTable. Navigation, edit states, Locate and a
    /// simple equality Filter follow Delphi semantics; persistence
    /// is left to subclasses (TClientDataSet in memory, ADO below).
    /// </summary>
    public class TDataSet
    {
        protected DataTable _table;
        private List<DataRow> _view = new List<DataRow>();
        private int _pos = -1;
        private bool _active;
        private TDataSetState _state = TDataSetState.dsInactive;
        private DataRow _editRow;
        private bool _editIsNew;
        private int _insertAt;
        private int _disableCount;
        private string _filter = "";
        private bool _filtered;

        public string Name { get; set; } = "";

        // Event 자리 (Delphi TDataSetNotifyEvent properties).
        public TDataSetNotifyEvent AfterOpen { get; set; }
        public TDataSetNotifyEvent BeforeClose { get; set; }
        public TDataSetNotifyEvent AfterClose { get; set; }
        public TDataSetNotifyEvent AfterScroll { get; set; }
        public TDataSetNotifyEvent BeforeScroll { get; set; }
        public TDataSetNotifyEvent BeforeInsert { get; set; }
        public TDataSetNotifyEvent AfterInsert { get; set; }
        public TDataSetNotifyEvent BeforeEdit { get; set; }
        public TDataSetNotifyEvent AfterEdit { get; set; }
        public TDataSetNotifyEvent BeforePost { get; set; }
        public TDataSetNotifyEvent AfterPost { get; set; }
        public TDataSetNotifyEvent BeforeDelete { get; set; }
        public TDataSetNotifyEvent AfterDelete { get; set; }
        public TDataSetNotifyEvent BeforeCancel { get; set; }
        public TDataSetNotifyEvent AfterCancel { get; set; }

        /// <summary>The underlying table (.NET interop).</summary>
        public DataTable Table { get { return _table; } }

        // Change notification for DB controls (TDBGrid/TDBEdit/...).
        // Delphi data links listen to the dataset; the user-visible
        // AfterScroll property is a single delegate the program may
        // assign, so controls subscribe to this event instead.
        // Raised on scroll/open/close/post/delete/cancel and when
        // controls are re-enabled. Respecting DisableControls keeps
        // a navigation loop from repainting controls mid-update.
        public event Action<TDataSet> Changed;

        private void RaiseChanged()
        {
            if (_disableCount == 0 && Changed != null) Changed(this);
        }

        // Row access for grid-style controls: recordIndex is
        // 0-based over the current view (filter applied).
        public string GetFieldName(int fieldIndex)
        {
            if (_table == null || fieldIndex < 0 ||
                fieldIndex >= _table.Columns.Count)
                return "";
            return _table.Columns[fieldIndex].ColumnName;
        }

        public string GetValueText(int recordIndex, int fieldIndex)
        {
            if (recordIndex < 0 || recordIndex >= _view.Count ||
                _table == null || fieldIndex < 0 ||
                fieldIndex >= _table.Columns.Count)
                return "";
            DataRow row = _view[recordIndex];
            object value = row[fieldIndex];
            return row.IsNull(fieldIndex) ? "" : DbUtil.ToText(value);
        }

        public TDataSetState State { get { return _state; } }

        public bool Active
        {
            get { return _active; }
            set
            {
                if (value) Open();
                else Close();
            }
        }

        public virtual void Open()
        {
            if (_active) return;
            if (_table == null) _table = new DataTable();
            _active = true;
            _state = TDataSetState.dsBrowse;
            RebuildView();
            _pos = _view.Count > 0 ? 0 : -1;
            Fire(AfterOpen);
            FireScroll();
        }

        public virtual void Close()
        {
            if (!_active) return;
            Fire(BeforeClose);
            if (_state == TDataSetState.dsEdit ||
                _state == TDataSetState.dsInsert)
                Cancel();
            _active = false;
            _state = TDataSetState.dsInactive;
            _pos = -1;
            _view = new List<DataRow>();
            Fire(AfterClose);
            RaiseChanged();
        }

        protected void LoadTable(DataTable table)
        {
            bool wasActive = _active;
            if (wasActive) Close();
            _table = table;
            if (wasActive) Open();
        }

        private void Fire(TDataSetNotifyEvent handler)
        {
            if (handler != null && _disableCount == 0) handler(this);
        }

        private void FireScroll()
        {
            Fire(AfterScroll);
            RaiseChanged();
        }

        protected void CheckActive()
        {
            if (!_active)
                throw new EDatabaseError(
                    "Cannot perform this operation on a closed dataset");
        }

        private void CheckBrowseMode()
        {
            CheckActive();
            if (_state == TDataSetState.dsEdit ||
                _state == TDataSetState.dsInsert)
                Post();
        }

        // ---- view / filter ----

        public string Filter
        {
            get { return _filter; }
            set
            {
                _filter = value ?? "";
                if (_active && _filtered) RefreshViewKeepingPosition();
            }
        }

        public bool Filtered
        {
            get { return _filtered; }
            set
            {
                _filtered = value;
                if (_active) RefreshViewKeepingPosition();
            }
        }

        private void RefreshViewKeepingPosition()
        {
            DataRow current = CurrentRow;
            RebuildView();
            _pos = current == null ? (_view.Count > 0 ? 0 : -1)
                : _view.IndexOf(current);
            if (_pos < 0 && _view.Count > 0) _pos = 0;
        }

        private void RebuildView()
        {
            _view = new List<DataRow>();
            if (_table == null) return;
            foreach (DataRow row in _table.Rows)
            {
                if (row.RowState == DataRowState.Deleted) continue;
                if (_filtered && _filter.Length > 0 &&
                    !MatchesFilter(row)) continue;
                _view.Add(row);
            }
        }

        // Simple equality filter: Field = 'value' / Field <> 3,
        // terms joined by AND. Anything else does not match.
        private bool MatchesFilter(DataRow row)
        {
            string[] terms = _filter.Split(
                new string[] { " AND ", " and " },
                StringSplitOptions.RemoveEmptyEntries);
            foreach (string term in terms)
            {
                string t = term.Trim();
                int opIndex = t.IndexOf("<>", StringComparison.Ordinal);
                bool negate = opIndex >= 0;
                if (!negate) opIndex = t.IndexOf('=');
                if (opIndex < 0) return false;
                string field = t.Substring(0, opIndex).Trim();
                string raw = t.Substring(opIndex + (negate ? 2 : 1))
                    .Trim();
                if (raw.Length >= 2 && raw[0] == '\'' &&
                    raw[raw.Length - 1] == '\'')
                    raw = raw.Substring(1, raw.Length - 2)
                        .Replace("''", "'");
                if (!_table.Columns.Contains(field)) return false;
                string actual = row.IsNull(field)
                    ? "" : DbUtil.ToText(row[field]);
                bool equal = string.Equals(actual, raw,
                    StringComparison.OrdinalIgnoreCase);
                if (equal == negate) return false;
            }
            return true;
        }

        // ---- navigation ----

        public bool Bof
        {
            get { return _view.Count == 0 || _pos < 0; }
        }

        public bool Eof
        {
            get { return _view.Count == 0 || _pos >= _view.Count; }
        }

        public bool IsEmpty
        {
            get { return _view.Count == 0; }
        }

        public int RecordCount
        {
            get { return _view.Count; }
        }

        public int RecNo
        {
            get
            {
                if (_view.Count == 0) return 0;
                if (_pos < 0) return 1;
                if (_pos >= _view.Count) return _view.Count;
                return _pos + 1;
            }
            set
            {
                CheckBrowseMode();
                if (value >= 1 && value <= _view.Count)
                {
                    _pos = value - 1;
                    FireScroll();
                }
            }
        }

        public void First()
        {
            CheckBrowseMode();
            _pos = _view.Count > 0 ? 0 : -1;
            FireScroll();
        }

        public void Last()
        {
            CheckBrowseMode();
            _pos = _view.Count - 1;
            FireScroll();
        }

        public void Next()
        {
            CheckBrowseMode();
            if (_pos < _view.Count) _pos++;
            FireScroll();
        }

        public void Prior()
        {
            CheckBrowseMode();
            if (_pos >= 0) _pos--;
            FireScroll();
        }

        public void MoveBy(int distance)
        {
            CheckBrowseMode();
            _pos += distance;
            if (_pos < -1) _pos = -1;
            if (_pos > _view.Count) _pos = _view.Count;
            FireScroll();
        }

        public bool Locate(string keyFields, object keyValues)
        {
            CheckBrowseMode();
            // Single-field locate (multi-field ';' lists are a
            // known limitation for now).
            string field = keyFields.Split(';')[0].Trim();
            if (_table == null || !_table.Columns.Contains(field))
                return false;
            string wanted = DbUtil.ToText(keyValues);
            for (int i = 0; i < _view.Count; i++)
            {
                DataRow row = _view[i];
                string actual = row.IsNull(field)
                    ? "" : DbUtil.ToText(row[field]);
                if (string.Equals(actual, wanted,
                        StringComparison.OrdinalIgnoreCase))
                {
                    _pos = i;
                    FireScroll();
                    return true;
                }
            }
            return false;
        }

        // ---- fields ----

        public TFields Fields
        {
            get { return new TFields(this); }
        }

        public int FieldCount
        {
            get { return _table == null ? 0 : _table.Columns.Count; }
        }

        public TField FindField(string fieldName)
        {
            if (_table == null) return null;
            foreach (DataColumn column in _table.Columns)
                if (string.Equals(column.ColumnName, fieldName,
                        StringComparison.OrdinalIgnoreCase))
                    return new TField(this, column);
            return null;
        }

        public TField FieldByName(string fieldName)
        {
            TField field = FindField(fieldName);
            if (field == null)
                throw new EDatabaseError(
                    "Field '" + fieldName + "' not found");
            return field;
        }

        internal DataRow CurrentRow
        {
            get
            {
                if (_state == TDataSetState.dsEdit ||
                    _state == TDataSetState.dsInsert)
                    return _editRow;
                if (_pos >= 0 && _pos < _view.Count)
                    return _view[_pos];
                return null;
            }
        }

        internal DataRow EditRow
        {
            get
            {
                if (_state != TDataSetState.dsEdit &&
                    _state != TDataSetState.dsInsert)
                    throw new EDatabaseError(
                        "Dataset not in edit or insert mode");
                return _editRow;
            }
        }

        // ---- editing ----

        public void Append()
        {
            CheckBrowseMode();
            Fire(BeforeInsert);
            _editRow = _table.NewRow();
            _editIsNew = true;
            _insertAt = _table.Rows.Count;
            _state = TDataSetState.dsInsert;
            Fire(AfterInsert);
            RaiseChanged();
        }

        public void Insert()
        {
            CheckBrowseMode();
            Fire(BeforeInsert);
            _editRow = _table.NewRow();
            _editIsNew = true;
            DataRow current = CurrentRow;
            _insertAt = current == null
                ? _table.Rows.Count : _table.Rows.IndexOf(current);
            _state = TDataSetState.dsInsert;
            Fire(AfterInsert);
            RaiseChanged();
        }

        public void Edit()
        {
            CheckActive();
            if (_state == TDataSetState.dsEdit ||
                _state == TDataSetState.dsInsert) return;
            DataRow current = CurrentRow;
            if (current == null)
                throw new EDatabaseError("No current record to edit");
            Fire(BeforeEdit);
            _editRow = current;
            _editIsNew = false;
            _editRow.BeginEdit();
            _state = TDataSetState.dsEdit;
            Fire(AfterEdit);
            RaiseChanged();
        }

        public void Post()
        {
            if (_state != TDataSetState.dsEdit &&
                _state != TDataSetState.dsInsert) return;
            Fire(BeforePost);
            DataRow row = _editRow;
            if (_editIsNew)
            {
                int at = Math.Min(_insertAt, _table.Rows.Count);
                _table.Rows.InsertAt(row, at);
            }
            else
            {
                row.EndEdit();
            }
            _editRow = null;
            _state = TDataSetState.dsBrowse;
            RebuildView();
            int index = _view.IndexOf(row);
            if (index >= 0) _pos = index;
            Fire(AfterPost);
            FireScroll();
        }

        public void Cancel()
        {
            if (_state != TDataSetState.dsEdit &&
                _state != TDataSetState.dsInsert) return;
            Fire(BeforeCancel);
            if (!_editIsNew && _editRow != null)
                _editRow.CancelEdit();
            _editRow = null;
            _state = TDataSetState.dsBrowse;
            Fire(AfterCancel);
            RaiseChanged();
        }

        public void Delete()
        {
            CheckBrowseMode();
            DataRow current = CurrentRow;
            if (current == null) return;
            Fire(BeforeDelete);
            current.Delete();
            _table.AcceptChanges();
            RebuildView();
            if (_pos >= _view.Count) _pos = _view.Count - 1;
            Fire(AfterDelete);
            FireScroll();
        }

        public void DisableControls()
        {
            _disableCount++;
        }

        public void EnableControls()
        {
            if (_disableCount > 0) _disableCount--;
            if (_disableCount == 0) RaiseChanged();
        }

        public bool ControlsDisabled
        {
            get { return _disableCount > 0; }
        }
    }

    /// <summary>
    /// Delphi TClientDataSet: in-memory dataset. Define FieldDefs,
    /// then CreateDataSet. No provider or file needed.
    /// </summary>
    public class TClientDataSet : TDataSet
    {
        private readonly TFieldDefs _fieldDefs = new TFieldDefs();

        public TFieldDefs FieldDefs
        {
            get { return _fieldDefs; }
        }

        public void CreateDataSet()
        {
            if (Active) Close();
            var table = new DataTable();
            foreach (TFieldDef def in _fieldDefs.Items)
            {
                var column = new DataColumn(def.Name,
                    DbUtil.ClrType(def.DataType));
                if (def.Size > 0 &&
                    column.DataType == typeof(string))
                    column.MaxLength = def.Size;
                table.Columns.Add(column);
            }
            _table = table;
            Open();
        }

        public override void Open()
        {
            if (_table == null && _fieldDefs.Count > 0)
            {
                CreateDataSet();
                return;
            }
            base.Open();
        }

        public void CloseDataSet()
        {
            Close();
            _table = null;
        }

        // XML persistence 자리 (Delphi binary/XML format is not
        // compatible; this is DataTable XML for .NET-side use).
        public void SaveToFile(string fileName)
        {
            if (_table != null)
                _table.WriteXml(fileName, XmlWriteMode.WriteSchema);
        }

        public void LoadFromFile(string fileName)
        {
            var table = new DataTable();
            table.ReadXml(fileName);
            LoadTable(table);
            if (!Active) Open();
        }
    }

    /// <summary>
    /// Delphi TDataSource: links DB controls to a dataset. Dataset
    /// changes are forwarded to subscribed controls and to the
    /// program's OnDataChange handler.
    /// </summary>
    public class TDataSource
    {
        private TDataSet _dataSet;
        private bool _enabled = true;

        public string Name { get; set; } = "";

        // Control-side notification (see TDataSet.Changed).
        public event Action<TDataSource> Changed;

        public TDataSet DataSet
        {
            get { return _dataSet; }
            set
            {
                if (_dataSet == value) return;
                if (_dataSet != null)
                    _dataSet.Changed -= OnDataSetChanged;
                _dataSet = value;
                if (_dataSet != null)
                    _dataSet.Changed += OnDataSetChanged;
                RaiseChanged();
            }
        }

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                RaiseChanged();
            }
        }

        public bool AutoEdit { get; set; } = true;
        public TDataChangeEvent OnDataChange { get; set; }
        public TDataSetNotifyEvent OnStateChange { get; set; }
        public TDataSetNotifyEvent OnUpdateData { get; set; }

        private void OnDataSetChanged(TDataSet dataSet)
        {
            RaiseChanged();
        }

        private void RaiseChanged()
        {
            if (Changed != null) Changed(this);
            if (OnDataChange != null) OnDataChange(this, null);
        }
    }

    /// <summary>Delphi TParameter.</summary>
    public class TParameter
    {
        public string Name { get; set; }
        public object Value { get; set; }
        public TFieldType DataType { get; set; }

        internal TParameter(string name)
        {
            Name = name;
            DataType = TFieldType.ftUnknown;
        }
    }

    /// <summary>Delphi TParameters: ParamByName('id').Value := 3.</summary>
    public class TParameters
    {
        private readonly List<TParameter> _items =
            new List<TParameter>();

        public int Count { get { return _items.Count; } }

        public TParameter this[int index]
        {
            get { return _items[index]; }
        }

        public TParameter ParamByName(string name)
        {
            foreach (TParameter param in _items)
                if (string.Equals(param.Name, name,
                        StringComparison.OrdinalIgnoreCase))
                    return param;
            var created = new TParameter(name);
            _items.Add(created);
            return created;
        }

        public TParameter FindParam(string name)
        {
            foreach (TParameter param in _items)
                if (string.Equals(param.Name, name,
                        StringComparison.OrdinalIgnoreCase))
                    return param;
            return null;
        }

        public void Clear()
        {
            _items.Clear();
        }

        internal List<TParameter> Items { get { return _items; } }
    }

    /// <summary>
    /// Delphi TADOConnection. .NET 10 has no built-in SqlClient /
    /// OleDb / Odbc provider (all are NuGet packages), so a real
    /// connection needs a DbProviderFactory registered from .NET
    /// code: TADOConnection.RegisterProvider(SqlClientFactory.Instance)
    /// after adding the Microsoft.Data.SqlClient package, or
    /// RegisterProvider("SQLOLEDB", OleDbFactory.Instance) with
    /// System.Data.OleDb. Without registration, opening throws a
    /// clear EDatabaseError instead of failing obscurely.
    /// </summary>
    public class TADOConnection
    {
        private static DbProviderFactory _defaultFactory;
        private static readonly Dictionary<string, DbProviderFactory>
            Factories = new Dictionary<string, DbProviderFactory>(
                StringComparer.OrdinalIgnoreCase);

        private DbConnection _connection;
        private DbTransaction _transaction;
        private string _connectionString = "";

        public string Name { get; set; } = "";
        public bool LoginPrompt { get; set; } = true;

        public static void RegisterProvider(DbProviderFactory factory)
        {
            _defaultFactory = factory;
        }

        public static void RegisterProvider(string providerName,
            DbProviderFactory factory)
        {
            Factories[providerName] = factory;
            if (_defaultFactory == null) _defaultFactory = factory;
        }

        public string ConnectionString
        {
            get { return _connectionString; }
            set { _connectionString = value ?? ""; }
        }

        /// <summary>Provider=... part of the connection string.</summary>
        public string Provider
        {
            get { return ParsePart(_connectionString, "Provider"); }
        }

        public bool Connected
        {
            get
            {
                return _connection != null &&
                    _connection.State == ConnectionState.Open;
            }
            set
            {
                if (value) Open();
                else Close();
            }
        }

        public void Open()
        {
            EnsureConnection();
        }

        public void Close()
        {
            if (_transaction != null)
            {
                _transaction.Dispose();
                _transaction = null;
            }
            if (_connection != null)
            {
                _connection.Close();
                _connection.Dispose();
                _connection = null;
            }
        }

        public void BeginTrans()
        {
            _transaction = EnsureConnection().BeginTransaction();
        }

        public void CommitTrans()
        {
            if (_transaction != null)
            {
                _transaction.Commit();
                _transaction.Dispose();
                _transaction = null;
            }
        }

        public void RollbackTrans()
        {
            if (_transaction != null)
            {
                _transaction.Rollback();
                _transaction.Dispose();
                _transaction = null;
            }
        }

        public int Execute(string commandText)
        {
            using (DbCommand command = CreateCommand(commandText, null))
                return command.ExecuteNonQuery();
        }

        internal DbConnection EnsureConnection()
        {
            if (_connection != null &&
                _connection.State == ConnectionState.Open)
                return _connection;
            DbProviderFactory factory = ResolveFactory();
            _connection = factory.CreateConnection();
            _connection.ConnectionString =
                StripProvider(_connectionString);
            _connection.Open();
            return _connection;
        }

        internal DbCommand CreateCommand(string commandText,
            TParameters parameters)
        {
            DbConnection connection = EnsureConnection();
            DbCommand command = connection.CreateCommand();
            command.CommandText = ConvertPlaceholders(commandText);
            if (_transaction != null) command.Transaction = _transaction;
            if (parameters != null)
            {
                foreach (TParameter param in parameters.Items)
                {
                    DbParameter dbParam = command.CreateParameter();
                    dbParam.ParameterName =
                        param.Name.StartsWith("@")
                            ? param.Name : "@" + param.Name;
                    dbParam.Value = param.Value ?? DBNull.Value;
                    command.Parameters.Add(dbParam);
                }
            }
            return command;
        }

        private DbProviderFactory ResolveFactory()
        {
            string provider = Provider;
            DbProviderFactory factory;
            if (provider.Length > 0 &&
                Factories.TryGetValue(provider, out factory))
                return factory;
            if (_defaultFactory != null) return _defaultFactory;
            throw new EDatabaseError(
                "No ADO.NET provider registered. .NET 10 has no " +
                "built-in SqlClient/OleDb/Odbc provider; add the " +
                "NuGet package (Microsoft.Data.SqlClient or " +
                "System.Data.OleDb) and call " +
                "TADOConnection.RegisterProvider(factory) from " +
                ".NET code before opening" +
                (provider.Length > 0
                    ? " (connection string Provider=" + provider + ")"
                    : "") + ".");
        }

        private static string ParsePart(string connectionString,
            string key)
        {
            foreach (string part in connectionString.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq < 0) continue;
                if (string.Equals(part.Substring(0, eq).Trim(), key,
                        StringComparison.OrdinalIgnoreCase))
                    return part.Substring(eq + 1).Trim();
            }
            return "";
        }

        private static string StripProvider(string connectionString)
        {
            var kept = new List<string>();
            foreach (string part in connectionString.Split(';'))
            {
                int eq = part.IndexOf('=');
                if (eq >= 0 && string.Equals(
                        part.Substring(0, eq).Trim(), "Provider",
                        StringComparison.OrdinalIgnoreCase))
                    continue;
                if (part.Trim().Length > 0) kept.Add(part.Trim());
            }
            return string.Join(";", kept.ToArray());
        }

        // Delphi :name placeholders -> ADO.NET @name (outside
        // string literals; approximate scan).
        private static string ConvertPlaceholders(string sql)
        {
            if (string.IsNullOrEmpty(sql)) return sql ?? "";
            var sb = new System.Text.StringBuilder();
            bool inQuote = false;
            for (int i = 0; i < sql.Length; i++)
            {
                char c = sql[i];
                if (c == '\'') inQuote = !inQuote;
                if (c == ':' && !inQuote && i + 1 < sql.Length &&
                    (char.IsLetter(sql[i + 1]) || sql[i + 1] == '_'))
                {
                    sb.Append('@');
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }

    /// <summary>
    /// Delphi TCustomADODataSet: shared ADO dataset behavior.
    /// Open fills the in-memory table from a DbDataReader; edits
    /// stay in memory (no UpdateBatch/post-back yet).
    /// </summary>
    public abstract class TCustomADODataSet : TDataSet
    {
        private readonly TParameters _parameters = new TParameters();
        private TADOConnection _connection;
        private string _connectionString = "";
        private string _commandText = "";

        public TADOConnection Connection
        {
            get { return _connection; }
            set { _connection = value; }
        }

        public string ConnectionString
        {
            get
            {
                return _connection != null
                    ? _connection.ConnectionString : _connectionString;
            }
            set { _connectionString = value ?? ""; }
        }

        public virtual string CommandText
        {
            get { return _commandText; }
            set { _commandText = value ?? ""; }
        }

        public TParameters Parameters
        {
            get { return _parameters; }
        }

        protected virtual string EffectiveCommandText()
        {
            return _commandText;
        }

        private TADOConnection EffectiveConnection()
        {
            if (_connection != null) return _connection;
            _connection = new TADOConnection();
            _connection.ConnectionString = _connectionString;
            return _connection;
        }

        public override void Open()
        {
            if (Active) return;
            string sql = EffectiveCommandText();
            if (string.IsNullOrEmpty(sql))
                throw new EDatabaseError(
                    "No CommandText/SQL to open");
            TADOConnection connection = EffectiveConnection();
            using (DbCommand command =
                connection.CreateCommand(sql, _parameters))
            using (DbDataReader reader = command.ExecuteReader())
            {
                var table = new DataTable();
                table.Load(reader);
                _table = table;
            }
            base.Open();
        }

        public int ExecSQL()
        {
            string sql = EffectiveCommandText();
            if (string.IsNullOrEmpty(sql))
                throw new EDatabaseError(
                    "No CommandText/SQL to execute");
            TADOConnection connection = EffectiveConnection();
            using (DbCommand command =
                connection.CreateCommand(sql, _parameters))
                return command.ExecuteNonQuery();
        }
    }

    /// <summary>Delphi TADODataSet (CommandText based).</summary>
    public class TADODataSet : TCustomADODataSet
    {
    }

    /// <summary>Delphi TADOQuery: SQL TStringList + Parameters.</summary>
    public class TADOQuery : TCustomADODataSet
    {
        private readonly TStringList _sql = new TStringList();

        public TStringList SQL
        {
            get { return _sql; }
        }

        protected override string EffectiveCommandText()
        {
            return _sql.Count > 0 ? _sql.Text : CommandText;
        }
    }

    /// <summary>Delphi TADOTable: SELECT * FROM TableName.</summary>
    public class TADOTable : TCustomADODataSet
    {
        public string TableName { get; set; } = "";

        protected override string EffectiveCommandText()
        {
            if (CommandText.Length > 0) return CommandText;
            if (string.IsNullOrEmpty(TableName))
                throw new EDatabaseError("No TableName set");
            return "SELECT * FROM " + TableName;
        }
    }

    /// <summary>Delphi TADOCommand 자리.</summary>
    public class TADOCommand
    {
        private readonly TParameters _parameters = new TParameters();

        public string Name { get; set; } = "";
        public TADOConnection Connection { get; set; }
        public string ConnectionString { get; set; } = "";
        public string CommandText { get; set; } = "";

        public TParameters Parameters
        {
            get { return _parameters; }
        }

        public int Execute()
        {
            TADOConnection connection = Connection;
            if (connection == null)
            {
                connection = new TADOConnection();
                connection.ConnectionString = ConnectionString;
            }
            using (DbCommand command =
                connection.CreateCommand(CommandText, _parameters))
                return command.ExecuteNonQuery();
        }
    }
}
