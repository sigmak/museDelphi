using System;
using System.Collections.Generic;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// Object Pascal AST -> C# code generation (skeleton subset).
    /// No semantic analysis: name resolution is a simple mapping, so
    /// shadowed symbols and overloads can break. Generated classes live
    /// in the global namespace so cross-unit references stay unqualified
    /// like in Delphi.
    /// </summary>
    public static class CodeGen
    {
        // Enum member name (lowercase) -> enum type name, for the unit
        // currently being generated. Delphi enum members are unqualified;
        // C# requires TDay.dMon.
        private static Dictionary<string, string> _enumMembers =
            new Dictionary<string, string>();

        // ---- with-statement / name resolution state (per unit) ----
        // No semantic analysis: member lists come only from class and
        // record declarations in the unit being generated. A bare name
        // inside 'with' is qualified only when it is a known member of
        // a with target and not an already-known local/parameter/global
        // name. Unknown target types therefore qualify nothing.
        private class WithScope
        {
            public string TempName;
            public string TypeName; // inferred target type, may be null
            public HashSet<string> Members; // member names (any case)
        }

        private static List<WithScope> _withScopes = new List<WithScope>();
        private static List<HashSet<string>> _knownScopes =
            new List<HashSet<string>>();
        private static List<Dictionary<string, string>> _scopedVarTypes =
            new List<Dictionary<string, string>>();
        private static Dictionary<string, HashSet<string>> _typeMembers =
            new Dictionary<string, HashSet<string>>();
        private static Dictionary<string, Dictionary<string, string>>
            _memberTypes = new Dictionary<string, Dictionary<string, string>>();
        private static Dictionary<string, string> _unitVarTypes =
            new Dictionary<string, string>();
        private static Dictionary<string, string> _procReturnTypes =
            new Dictionary<string, string>();
        private static HashSet<string> _knownGlobals =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static HashSet<string> _recordTypes =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Type alias name -> encoded target type (see Parser), so
        // MapType/InferType can resolve set/array aliases that C#
        // using-aliases cannot express.
        private static Dictionary<string, string> _aliasTargets =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // Method names per user type, so a parenthesis-less method
        // call in an expression (s := g.Greet) gets its ().
        private static Dictionary<string, HashSet<string>> _typeMethods =
            new Dictionary<string, HashSet<string>>();
        private static string _currentClassName;
        private static int _withCounter;
        // Whole-project knowledge (ancestor forms, frames, data
        // modules in other units); built from the single unit when
        // the caller does not supply one.
        private static ProjectContext _context;

        // Known parameterless methods of the compatibility types.
        // Delphi allows calling them without parentheses even in an
        // expression (s := Client.ReadLn), so ExprCode adds ().
        private static readonly HashSet<string> ParameterlessMethods =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ReadLn", "ReadChar", "CheckMessages", "Execute",
                "ShowModal", "ExecSQL",
                // Collection Add without parentheses:
                // item := ListView1.Items.Add;
                "Add", "GetFirstNode"
            };

        private static readonly HashSet<string> BuiltinNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "WriteLn", "Write", "ReadLn", "Inc", "Dec", "Exit",
                "Break", "Continue", "Assigned", "Length", "Ord", "Chr",
                "Abs", "Sqr", "Sqrt", "Round", "Trunc", "Int", "Frac",
                "IntToStr", "StrToInt", "StrToIntDef", "FloatToStr",
                "StrToFloat", "Trim", "UpperCase", "LowerCase", "Copy",
                "Pos", "Delete", "Insert", "Format", "ShowMessage",
                "Now", "Date", "Time", "Application", "Dialogs",
                "Result", "Self", "this", "True", "False", "nil",
                "Include", "Exclude", "SetLength", "Low", "High",
                "VarToStr", "VarToStrDef", "VarIsNull", "VarIsEmpty",
                "VarIsClear", "Supports",
                // Hybrid .NET syntax roots: System.Math.Max(...),
                // DotNet.Call('System.Math.Max', ...). Reserved in
                // hybrid code; a variable of the same name would
                // not be with-qualified.
                "System", "DotNet"
                // Null/Unassigned are deliberately not builtins: ExprCode
                // maps them to Variant.Null/Unassigned when undeclared.
            };

        public static string Generate(UnitNode unit, DfmNode dfm = null)
        {
            return Generate(unit, dfm, null);
        }

        public static string Generate(
            UnitNode unit, DfmNode dfm, ProjectContext context)
        {
            _context = context;
            if (_context == null)
            {
                _context = new ProjectContext();
                _context.AddUnit(unit, dfm);
            }
            _enumMembers = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            BuildNameMaps(unit);
            RegisterContextMembers();
            // Member names of the runtime/VCL/Indy compatibility types,
            // so 'with list do Add(...)' also qualifies. Only members
            // that exist on the generated C# types are listed.
            AddMember("TStringList", "Count", "Integer");
            AddMember("TStringList", "Text", "string");
            foreach (string m in new[] { "Add", "Delete", "Clear",
                    "IndexOf", "LoadFromFile", "SaveToFile" })
                AddMember("TStringList", m, null);
            AddMember("TMemoLines", "Count", "Integer");
            foreach (string m in new[] { "Add", "Clear" })
                AddMember("TMemoLines", m, null);
            AddMember("Exception", "Message", "string");
            foreach (string control in new[] { "TForm", "TFrame", "TButton",
                    "TEdit", "TLabel", "TMemo", "TCheckBox", "TPanel",
                    "TGroupBox", "TRadioButton", "TComboBox", "TListBox",
                    "TImage", "TShape", "TBevel", "TStaticText",
                    "TProgressBar", "TTrackBar", "TUpDown",
                    "TDateTimePicker", "TPageControl", "TTabSheet",
                    "TStringGrid", "TDrawGrid", "TDBGrid", "TDBEdit",
                    "TDBText", "TDBNavigator", "TTreeView",
                    "TListView" })
            {
                AddMember(control, "Caption", "string");
                AddMember(control, "Text", "string");
                foreach (string m in new[] { "Left", "Top", "Width",
                        "Height" })
                    AddMember(control, m, "Integer");
                foreach (string m in new[] { "Visible", "Enabled" })
                    AddMember(control, m, "Boolean");
                foreach (string m in new[] { "OnClick", "OnChange",
                        "Show", "Hide", "SetFocus" })
                    AddMember(control, m, null);
            }
            AddMember("TMemo", "Lines", "TMemoLines");
            AddMember("TCheckBox", "Checked", "Boolean");
            AddMember("TRadioButton", "Checked", "Boolean");
            foreach (string listControl in new[] { "TComboBox", "TListBox" })
            {
                AddMember(listControl, "Items", "TStrings");
                AddMember(listControl, "ItemIndex", "Integer");
                AddMember(listControl, "OnDblClick", null);
            }
            foreach (string m in new[] { "Count", "Add", "Delete",
                    "Clear", "IndexOf" })
                AddMember("TStrings", m, m == "Count" ? "Integer" : null);
            AddMember("TStrings", "Text", "string");
            AddMember("TImage", "Stretch", "Boolean");
            AddMember("TImage", "Center", "Boolean");
            AddMember("TImage", "OnDblClick", null);
            AddMember("TShape", "Shape", "string");
            AddMember("TBevel", "Style", "string");
            foreach (string range in new[] { "TProgressBar", "TTrackBar",
                    "TUpDown" })
            {
                AddMember(range, "Position", "Integer");
                AddMember(range, "Min", "Integer");
                AddMember(range, "Max", "Integer");
            }
            AddMember("TProgressBar", "Step", "Integer");
            AddMember("TProgressBar", "StepIt", null);
            AddMember("TTrackBar", "Frequency", "Integer");
            AddMember("TDateTimePicker", "Date", null);
            AddMember("TDateTimePicker", "Time", null);
            AddMember("TPageControl", "ActivePageIndex", "Integer");
            AddMember("TPageControl", "ActivePage", "TTabSheet");
            AddMember("TPageControl", "PageCount", "Integer");
            AddMember("TTimer", "Interval", "Integer");
            AddMember("TTimer", "Enabled", "Boolean");
            AddMember("TTimer", "OnTimer", null);
            AddMember("TMenuItem", "Caption", "string");
            AddMember("TMenuItem", "Checked", "Boolean");
            AddMember("TMenuItem", "Enabled", "Boolean");
            AddMember("TMenuItem", "Visible", "Boolean");
            AddMember("TMenuItem", "OnClick", null);
            AddMember("TMenuItem", "Count", "Integer");
            AddMember("TMenuItem", "Add", null);
            foreach (string menu in new[] { "TMainMenu", "TPopupMenu" })
                AddMember(menu, "Items", null);
            AddMember("TPopupMenu", "Popup", null);
            foreach (string dialog in new[] { "TOpenDialog", "TSaveDialog" })
            {
                AddMember(dialog, "Title", "string");
                AddMember(dialog, "Filter", "string");
                AddMember(dialog, "FileName", "string");
                AddMember(dialog, "InitialDir", "string");
                AddMember(dialog, "DefaultExt", "string");
                AddMember(dialog, "Execute", "Boolean");
            }
            AddMember("TForm", "Close", null);
            AddMember("TForm", "ShowModal", "Integer");
            foreach (string host in new[] { "TForm", "TFrame",
                    "TDataModule" })
            {
                AddMember(host, "OnCreate", null);
                AddMember(host, "OnDestroy", null);
                AddMember(host, "Name", "string");
            }
            AddMember("TFrame", "Caption", "string");
            // Grid/tree/list/DB controls (MuseDelphi.Vcl Grids.cs).
            foreach (string grid in new[] { "TStringGrid", "TDrawGrid" })
            {
                foreach (string m in new[] { "ColCount", "RowCount",
                        "FixedCols", "FixedRows", "Col", "Row",
                        "DefaultColWidth", "DefaultRowHeight" })
                    AddMember(grid, m, "Integer");
                AddMember(grid, "ColWidths", "TGridSizes");
                AddMember(grid, "RowHeights", "TGridSizes");
                AddMember(grid, "OnSelectCell", null);
            }
            AddMember("TStringGrid", "Cells", "TGridCells");
            AddMember("TDBGrid", "DataSource", "TDataSource");
            AddMember("TDBGrid", "Columns", "TDBGridColumns");
            AddMember("TDBGridColumns", "Count", "Integer");
            foreach (string m in new[] { "FieldName", "Title" })
                AddMember("TDBGridColumn", m, "string");
            AddMember("TDBGridColumn", "Width", "Integer");
            AddMember("TDBGridColumn", "Visible", "Boolean");
            foreach (string dbControl in new[] { "TDBEdit", "TDBText",
                    "TDBNavigator" })
                AddMember(dbControl, "DataSource", "TDataSource");
            foreach (string dbField in new[] { "TDBEdit", "TDBText" })
                AddMember(dbField, "DataField", "string");
            AddMember("TDBNavigator", "VisibleButtons", "string");
            AddMember("TTreeView", "Items", "TTreeNodes");
            AddMember("TTreeView", "Selected", "TTreeNode");
            AddMember("TTreeNodes", "Count", "Integer");
            foreach (string m in new[] { "Add", "AddChild",
                    "AddObject", "AddChildObject", "Clear" })
                AddMember("TTreeNodes", m,
                    m == "Clear" ? null : "TTreeNode");
            AddMember("TTreeNodes", "GetFirstNode", "TTreeNode");
            AddMember("TTreeNode", "Text", "string");
            AddMember("TTreeNode", "Data", null);
            AddMember("TTreeNode", "Selected", "Boolean");
            AddMember("TTreeNode", "Index", "Integer");
            AddMember("TTreeNode", "Level", "Integer");
            AddMember("TTreeNode", "Parent", "TTreeNode");
            AddMember("TTreeNode", "HasChildren", "Boolean");
            AddMember("TTreeNode", "Count", "Integer");
            foreach (string m in new[] { "Expand", "Collapse",
                    "Delete", "MakeVisible" })
                AddMember("TTreeNode", m, null);
            AddMember("TListView", "Columns", "TListColumns");
            AddMember("TListView", "Items", "TListItems");
            AddMember("TListView", "Selected", "TListItem");
            AddMember("TListView", "ViewStyle", "string");
            AddMember("TListView", "ItemIndex", "Integer");
            AddMember("TListView", "OnDblClick", null);
            AddMember("TListColumns", "Count", "Integer");
            AddMember("TListColumns", "Add", "TListColumn");
            AddMember("TListColumns", "Clear", null);
            AddMember("TListColumn", "Caption", "string");
            AddMember("TListColumn", "Width", "Integer");
            AddMember("TListItems", "Count", "Integer");
            AddMember("TListItems", "Add", "TListItem");
            AddMember("TListItems", "Clear", null);
            AddMember("TListItem", "Caption", "string");
            AddMember("TListItem", "SubItems", "TListSubItems");
            AddMember("TListItem", "Data", null);
            AddMember("TListItem", "Index", "Integer");
            AddMember("TListItem", "Selected", "Boolean");
            AddMember("TListItem", "Delete", null);
            AddMember("TListSubItems", "Count", "Integer");
            AddMember("TListSubItems", "Add", "Integer");
            AddMember("TListSubItems", "Clear", null);
            // Indy compatibility types (MuseDelphi.Indy).
            foreach (string m in new[] { "Connect", "Disconnect",
                    "WriteLn", "Write" })
                AddMember("TIdTCPClient", m, null);
            AddMember("TIdTCPClient", "ReadLn", "string");
            AddMember("TIdTCPClient", "ReadString", "string");
            AddMember("TIdTCPClient", "ReadChar", null);
            AddMember("TIdTCPClient", "Host", "string");
            AddMember("TIdTCPClient", "Port", "Integer");
            AddMember("TIdTCPClient", "ConnectTimeout", "Integer");
            AddMember("TIdTCPClient", "ReadTimeout", "Integer");
            AddMember("TIdTCPClient", "Connected", "Boolean");
            AddMember("TIdTCPClient", "IOHandler", "TIdIOHandler");
            AddMember("TIdTCPServer", "DefaultPort", "Integer");
            AddMember("TIdTCPServer", "Active", "Boolean");
            foreach (string m in new[] { "OnExecute", "OnConnect",
                    "OnDisconnect" })
                AddMember("TIdTCPServer", m, null);
            foreach (string ctx in new[] { "TIdContext", "TIdPeerThread" })
                AddMember(ctx, "Connection", "TIdTCPConnection");
            foreach (string m in new[] { "WriteLn", "Write",
                    "Disconnect" })
                AddMember("TIdTCPConnection", m, null);
            AddMember("TIdTCPConnection", "ReadLn", "string");
            AddMember("TIdTCPConnection", "ReadString", "string");
            AddMember("TIdTCPConnection", "ReadChar", null);
            AddMember("TIdTCPConnection", "Connected", "Boolean");
            AddMember("TIdTCPConnection", "IOHandler", "TIdIOHandler");
            AddMember("TIdIOHandler", "ReadLn", "string");
            AddMember("TIdIOHandler", "WriteLn", null);
            AddMember("TIdIOHandler", "Write", null);
            AddMember("TIdSSLIOHandlerSocketOpenSSL", "UseTLS", "Boolean");
            AddMember("TIdSSLIOHandlerSocketOpenSSL", "Host", "string");
            AddMember("TIdHTTP", "Get", "string");
            AddMember("TIdHTTP", "Post", "string");
            AddMember("TIdHTTP", "Request", "TIdHTTPRequest");
            AddMember("TIdHTTP", "ResponseCode", "Integer");
            AddMember("TIdHTTP", "HandleRedirects", "Boolean");
            foreach (string m in new[] { "UserAgent", "Referer",
                    "ContentType", "Accept" })
                AddMember("TIdHTTPRequest", m, "string");
            foreach (string client in new[] { "TIdFTP", "TIdSMTP",
                    "TIdPOP3" })
            {
                AddMember(client, "Host", "string");
                AddMember(client, "Port", "Integer");
                AddMember(client, "Username", "string");
                AddMember(client, "Password", "string");
                AddMember(client, "ConnectTimeout", "Integer");
                AddMember(client, "ReadTimeout", "Integer");
                AddMember(client, "Connected", "Boolean");
                AddMember(client, "IOHandler", "TIdIOHandler");
                AddMember(client, "Connect", null);
                AddMember(client, "Disconnect", null);
            }
            foreach (string m in new[] { "List", "Get", "Put",
                    "ChangeDir", "MakeDir", "Delete" })
                AddMember("TIdFTP", m, null);
            AddMember("TIdSMTP", "Send", null);
            AddMember("TIdPOP3", "CheckMessages", "Integer");
            AddMember("TIdPOP3", "Retrieve", null);
            AddMember("TIdPOP3", "Delete", null);
            AddMember("TIdMessage", "From", "TIdEmailAddressItem");
            AddMember("TIdMessage", "Recipients", "TIdEmailAddressList");
            AddMember("TIdMessage", "CCList", "TIdEmailAddressList");
            AddMember("TIdMessage", "BCCList", "TIdEmailAddressList");
            AddMember("TIdMessage", "Subject", "string");
            AddMember("TIdMessage", "Body", "TStringList");
            AddMember("TIdMessage", "ContentType", "string");
            AddMember("TIdMessage", "Clear", null);
            foreach (string m in new[] { "Name", "Address", "Text" })
                AddMember("TIdEmailAddressItem", m, "string");
            AddMember("TIdEmailAddressList", "EMailAddresses", "string");
            AddMember("TIdEmailAddressList", "Count", "Integer");
            AddMember("TIdEmailAddressList", "Text", "string");
            foreach (string m in new[] { "Add", "Delete", "Clear",
                    "IndexOf" })
                AddMember("TIdEmailAddressList", m, null);

            // DB compatibility types (MuseDelphi.Db).
            foreach (string ds in new[] { "TDataSet", "TClientDataSet",
                    "TCustomADODataSet", "TADODataSet", "TADOQuery",
                    "TADOTable" })
            {
                foreach (string m in new[] { "Open", "Close", "First",
                        "Last", "Next", "Prior", "Append", "Insert",
                        "Edit", "Post", "Cancel", "Delete",
                        "DisableControls", "EnableControls" })
                    AddMember(ds, m, null);
                AddMember(ds, "Active", "Boolean");
                AddMember(ds, "Bof", "Boolean");
                AddMember(ds, "Eof", "Boolean");
                AddMember(ds, "IsEmpty", "Boolean");
                AddMember(ds, "RecordCount", "Integer");
                AddMember(ds, "RecNo", "Integer");
                AddMember(ds, "FieldCount", "Integer");
                AddMember(ds, "Fields", "TFields");
                AddMember(ds, "FieldByName", "TField");
                AddMember(ds, "FindField", "TField");
                AddMember(ds, "Locate", "Boolean");
                AddMember(ds, "MoveBy", null);
                AddMember(ds, "Filter", "string");
                AddMember(ds, "Filtered", "Boolean");
                AddMember(ds, "State", "TDataSetState");
                foreach (string ev in new[] { "AfterOpen", "BeforeClose",
                        "AfterClose", "AfterScroll", "BeforeScroll",
                        "BeforeInsert", "AfterInsert", "BeforeEdit",
                        "AfterEdit", "BeforePost", "AfterPost",
                        "BeforeDelete", "AfterDelete", "BeforeCancel",
                        "AfterCancel" })
                    AddMember(ds, ev, null);
            }
            AddMember("TClientDataSet", "FieldDefs", "TFieldDefs");
            AddMember("TClientDataSet", "CreateDataSet", null);
            AddMember("TClientDataSet", "CloseDataSet", null);
            AddMember("TClientDataSet", "SaveToFile", null);
            AddMember("TClientDataSet", "LoadFromFile", null);
            foreach (string ado in new[] { "TCustomADODataSet",
                    "TADODataSet", "TADOQuery", "TADOTable" })
            {
                AddMember(ado, "Connection", "TADOConnection");
                AddMember(ado, "ConnectionString", "string");
                AddMember(ado, "CommandText", "string");
                AddMember(ado, "Parameters", "TParameters");
                AddMember(ado, "ExecSQL", "Integer");
            }
            AddMember("TADOQuery", "SQL", "TStringList");
            AddMember("TADOTable", "TableName", "string");
            AddMember("TField", "FieldName", "string");
            AddMember("TField", "AsString", "string");
            AddMember("TField", "AsInteger", "Integer");
            AddMember("TField", "AsFloat", null);
            AddMember("TField", "AsBoolean", "Boolean");
            AddMember("TField", "AsDateTime", null);
            AddMember("TField", "Value", null);
            AddMember("TField", "IsNull", "Boolean");
            AddMember("TField", "DataType", "TFieldType");
            AddMember("TField", "Size", "Integer");
            AddMember("TField", "Clear", null);
            AddMember("TFields", "Count", "Integer");
            AddMember("TFields", "FindField", "TField");
            AddMember("TFieldDefs", "Count", "Integer");
            AddMember("TFieldDefs", "Add", null);
            AddMember("TFieldDefs", "Clear", null);
            AddMember("TFieldDefs", "Find", "TFieldDef");
            AddMember("TFieldDef", "Name", "string");
            AddMember("TFieldDef", "DataType", "TFieldType");
            AddMember("TFieldDef", "Size", "Integer");
            AddMember("TADOConnection", "ConnectionString", "string");
            AddMember("TADOConnection", "Provider", "string");
            AddMember("TADOConnection", "Connected", "Boolean");
            AddMember("TADOConnection", "LoginPrompt", "Boolean");
            foreach (string m in new[] { "Open", "Close", "BeginTrans",
                    "CommitTrans", "RollbackTrans" })
                AddMember("TADOConnection", m, null);
            AddMember("TADOConnection", "Execute", "Integer");
            AddMember("TParameters", "Count", "Integer");
            AddMember("TParameters", "ParamByName", "TParameter");
            AddMember("TParameters", "FindParam", "TParameter");
            AddMember("TParameters", "Clear", null);
            AddMember("TParameter", "Name", "string");
            AddMember("TParameter", "Value", null);
            AddMember("TParameter", "DataType", "TFieldType");
            AddMember("TDataSource", "DataSet", "TDataSet");
            AddMember("TDataSource", "Enabled", "Boolean");
            AddMember("TDataSource", "AutoEdit", "Boolean");
            AddMember("TDataSource", "OnDataChange", null);
            AddMember("TDataSource", "OnStateChange", null);
            AddMember("TDataSource", "OnUpdateData", null);
            AddMember("TADOCommand", "Connection", "TADOConnection");
            AddMember("TADOCommand", "ConnectionString", "string");
            AddMember("TADOCommand", "CommandText", "string");
            AddMember("TADOCommand", "Parameters", "TParameters");
            AddMember("TADOCommand", "Execute", "Integer");
            // Delphi DB enum members are unqualified in source
            // (ftString, dsBrowse); qualify them like unit enums.
            foreach (string ft in new[] { "ftUnknown", "ftString",
                    "ftSmallint", "ftInteger", "ftWord", "ftBoolean",
                    "ftFloat", "ftCurrency", "ftBCD", "ftDate",
                    "ftTime", "ftDateTime", "ftBytes", "ftVarBytes",
                    "ftAutoInc", "ftBlob", "ftMemo", "ftGraphic",
                    "ftFmtMemo", "ftFixedChar", "ftWideString",
                    "ftLargeint", "ftVariant", "ftGuid" })
                _enumMembers[ft] = "TFieldType";
            foreach (string dsState in new[] { "dsInactive",
                    "dsBrowse", "dsEdit", "dsInsert", "dsSetKey",
                    "dsCalcFields", "dsFilter" })
                _enumMembers[dsState] = "TDataSetState";

            // Shim types (musedelphic.shims.json): register the
            // common control members under the Delphi class name so
            // 'with SpinEdit1 do Value := 3' qualifies. Only members
            // in the shim contract are listed (see Shims.cs).
            foreach (ShimMapping shim in _context.Shims.Mappings)
            {
                string t = shim.DelphiClass;
                AddMember(t, "Caption", "string");
                AddMember(t, "Text", "string");
                foreach (string m in new[] { "Left", "Top", "Width",
                        "Height", "Value", "MinValue", "MaxValue",
                        "Increment", "Day", "Month", "Year" })
                    AddMember(t, m, "Integer");
                foreach (string m in new[] { "Visible", "Enabled",
                        "EditorEnabled", "UseCurrentDate" })
                    AddMember(t, m, "Boolean");
                AddMember(t, "CalendarDate", null);
                AddMember(t, "StartOfWeek", "string");
                foreach (string m in new[] { "OnClick", "OnChange",
                        "Show", "Hide", "SetFocus" })
                    AddMember(t, m, null);
            }

            // Hybrid generic collections (System.Collections.
            // Generic): common members so 'with names do Add(x)'
            // qualifies like TStringList. BaseTypeName strips the
            // <...> argument list for the lookup.
            foreach (string coll in new[] { "TList", "TObjectList",
                    "List", "TQueue", "Queue", "TStack", "Stack",
                    "THashSet", "HashSet" })
            {
                AddMember(coll, "Count", "Integer");
                foreach (string m in new[] { "Add", "Clear",
                        "Contains", "Remove", "IndexOf", "Sort",
                        "Enqueue", "Dequeue", "Push", "Pop" })
                    AddMember(coll, m, null);
            }
            foreach (string dict in new[] { "TDictionary",
                    "Dictionary" })
            {
                AddMember(dict, "Count", "Integer");
                AddMember(dict, "Keys", null);
                AddMember(dict, "Values", null);
                foreach (string m in new[] { "Add", "Clear",
                        "ContainsKey", "ContainsValue", "Remove",
                        "TryGetValue" })
                    AddMember(dict, m, null);
            }

            foreach (EnumDecl enumDecl in unit.Enums)
                foreach (EnumMemberDecl member in enumDecl.Members)
                    _enumMembers[member.Name] = enumDecl.Name;
            var sb = new StringBuilder();
            sb.AppendLine("// Generated by museDelphi from " + unit.Name +
                (unit.IsProgram ? ".dpr" : ".pas") + ". Do not edit by hand.");
            sb.AppendLine("using System;");
            sb.AppendLine("using System.Collections.Generic;");
            sb.AppendLine("using MuseDelphi.Runtime;");
            sb.AppendLine("using MuseDelphi.Vcl;");
            sb.AppendLine("using MuseDelphi.Indy;");
            sb.AppendLine("using MuseDelphi.Db;");
            sb.AppendLine("using static MuseDelphi.Runtime.SysUtils;");
            // Delphi units expose globals unqualified; using static on the
            // generated static class of each used unit approximates that.
            // Hybrid .NET syntax: uses System.Collections.Generic,
            // System.IO etc. become plain C# using directives.
            var emittedStaticUsings = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var emittedUsings = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase)
            {
                "System", "System.Collections.Generic",
                "MuseDelphi.Runtime", "MuseDelphi.Vcl",
                "MuseDelphi.Indy", "MuseDelphi.Db"
            };
            foreach (UsesEntry entry in unit.Uses)
            {
                // A used project unit (ancestor form, frame, data
                // module, ...) exposes its globals unqualified in
                // Delphi; using static on its generated static class
                // approximates that. Units outside the project keep
                // the old behavior when named with a path.
                bool inProject = _context.UnitNames.Contains(entry.Name);
                bool hasStatic = _context.UnitsWithStaticClass
                    .Contains(entry.Name);
                if ((entry.Path != null && (!inProject || hasStatic)) ||
                    (inProject && hasStatic))
                {
                    if (emittedStaticUsings.Add(entry.Name))
                        sb.AppendLine("using static " + entry.Name + ";");
                    continue;
                }
                if (entry.Path != null || inProject)
                    continue;
                string ns = MapUsesNamespace(entry.Name);
                if (ns == null)
                {
                    // Dotted name that is neither a System.*
                    // namespace nor a known Delphi namespaced
                    // unit: ignore it, but leave a trace in the
                    // generated code instead of guessing a using
                    // that may not exist.
                    sb.AppendLine("// museDelphi: dotted uses '" +
                        entry.Name + "' ignored (not a System.* " +
                        "namespace; use DotNet.Call or a shim)");
                }
                else if (ns.Length > 0 && emittedUsings.Add(ns))
                    sb.AppendLine("using " + ns + ";");
            }
            if (!unit.IsProgram &&
                ProjectContext.HasStaticClass(unit) &&
                emittedStaticUsings.Add(unit.Name))
                sb.AppendLine("using static " + unit.Name + ";");
            sb.AppendLine();

            foreach (TypeAliasDecl alias in unit.Aliases)
            {
                // Set/static-array/dynamic-array aliases cannot be
                // C# using-aliases with their Delphi bounds; MapType
                // resolves those names to the underlying type.
                if (IsSetType(alias.TargetType) ||
                    IsStaticArrayType(alias.TargetType) ||
                    (alias.TargetType != null &&
                     alias.TargetType.EndsWith("[]")))
                    continue;
                string target = MapAliasTarget(alias.TargetType);
                if (target != null)
                    sb.AppendLine("using " + alias.Name + " = " + target + ";");
            }
            if (unit.Aliases.Count > 0) sb.AppendLine();

            foreach (EnumDecl enumDecl in unit.Enums)
            {
                sb.AppendLine("public enum " + enumDecl.Name);
                sb.AppendLine("{");
                for (int i = 0; i < enumDecl.Members.Count; i++)
                {
                    EnumMemberDecl member = enumDecl.Members[i];
                    string line = "    " + member.Name;
                    if (member.Value != null)
                        line += " = " + (member.Value.StartsWith("-$")
                            ? "-0x" + member.Value.Substring(2)
                            : member.Value.StartsWith("$")
                                ? "0x" + member.Value.Substring(1)
                                : member.Value);
                    if (i < enumDecl.Members.Count - 1) line += ",";
                    sb.AppendLine(line);
                }
                sb.AppendLine("}");
                sb.AppendLine();
            }

            foreach (InterfaceDecl iface in unit.Interfaces)
            {
                sb.Append("public interface " + iface.Name);
                if (iface.Bases.Count > 0)
                {
                    var bases = new List<string>();
                    foreach (string b in iface.Bases)
                        bases.Add(MapType(b));
                    sb.Append(" : " + string.Join(", ", bases));
                }
                sb.AppendLine();
                sb.AppendLine("{");
                foreach (ProcDecl method in iface.Methods)
                {
                    string returnType = method.IsFunction
                        ? MapType(method.ReturnType) : "void";
                    sb.AppendLine("    " + returnType + " " + method.Name +
                        "(" + ParamListCode(method) + ");");
                }
                foreach (PropertyDecl prop in iface.Properties)
                {
                    if (prop.IsIndexed) continue;
                    string accessors = "";
                    if (prop.ReadName != null) accessors += "get; ";
                    if (prop.WriteName != null) accessors += "set; ";
                    if (accessors.Length == 0) continue;
                    sb.AppendLine("    " + MapType(prop.TypeName) + " " +
                        prop.Name + " { " + accessors + "}");
                }
                sb.AppendLine("}");
                sb.AppendLine();
            }

            foreach (RecordDecl rec in unit.Records)
            {
                sb.AppendLine("public struct " + rec.Name);
                sb.AppendLine("{");
                bool hasInitField = false;
                foreach (FieldDecl field in rec.Fields)
                {
                    foreach (string name in field.Names)
                        sb.AppendLine("    public " + MapType(field.TypeName) +
                            " " + name + ";");
                    if (DefaultInitializer(field.TypeName) != "")
                        hasInitField = true;
                }
                if (hasInitField)
                {
                    // Delphi strings start as '', sets empty, arrays
                    // allocated; C# struct fields would otherwise be
                    // null/default when created with new T().
                    sb.AppendLine("    public " + rec.Name + "()");
                    sb.AppendLine("    {");
                    foreach (FieldDecl field in rec.Fields)
                    {
                        string init = DefaultInitializer(field.TypeName);
                        if (init == "") continue;
                        foreach (string name in field.Names)
                            sb.AppendLine("        " + name + init + ";");
                    }
                    sb.AppendLine("    }");
                }
                sb.AppendLine("}");
                sb.AppendLine();
            }

            // Implementation methods grouped by owner class.
            var implByClass = new Dictionary<string, List<ProcDecl>>(
                StringComparer.OrdinalIgnoreCase);
            var freeProcs = new List<ProcDecl>();
            foreach (ProcDecl proc in unit.Procs)
            {
                if (proc.OwnerClass != null)
                {
                    List<ProcDecl> list;
                    if (!implByClass.TryGetValue(proc.OwnerClass, out list))
                    {
                        list = new List<ProcDecl>();
                        implByClass[proc.OwnerClass] = list;
                    }
                    list.Add(proc);
                }
                else if (proc.Body != null)
                {
                    freeProcs.Add(proc);
                }
            }

            foreach (ClassDecl cls in unit.Classes)
            {
                List<ProcDecl> impls;
                implByClass.TryGetValue(cls.Name, out impls);
                GenerateClass(sb, cls, impls ?? new List<ProcDecl>(), dfm);
                sb.AppendLine();
            }

            // Global vars/consts/free procedures go into a static class.
            // A program also gets Main() from its begin..end block.
            bool hasGlobals = unit.Vars.Count > 0 || unit.Consts.Count > 0 ||
                freeProcs.Count > 0 || unit.IsProgram;
            if (hasGlobals)
            {
                string className = unit.IsProgram ? "Program" : unit.Name;
                sb.AppendLine("public static class " + className);
                sb.AppendLine("{");
                foreach (ConstDecl c in unit.Consts)
                    sb.AppendLine("    " + ConstLine(c, "public const "));
                foreach (VarDecl v in unit.Vars)
                    foreach (string name in v.Names)
                        sb.AppendLine("    public static " + MapType(v.TypeName) +
                            " " + name + Initializer(v) + ";");
                foreach (ProcDecl proc in freeProcs)
                    GenerateProc(sb, proc, "    public static ");
                if (unit.IsProgram)
                {
                    sb.AppendLine("    [STAThread]");
                    sb.AppendLine("    public static void Main()");
                    sb.AppendLine("    {");
                    if (unit.MainBody != null)
                        foreach (Stmt stmt in unit.MainBody)
                            GenerateStmt(sb, stmt, 2, null);
                    sb.AppendLine("    }");
                }
                sb.AppendLine("}");
            }
            return sb.ToString();
        }

        private static string Lower(string name)
        {
            return (name ?? "").ToLowerInvariant();
        }

        private static string BaseTypeName(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return null;
            string t = typeName;
            while (t.EndsWith("[]")) t = t.Substring(0, t.Length - 2);
            int lt = t.IndexOf('<');
            if (lt >= 0) t = t.Substring(0, lt);
            int dot = t.LastIndexOf('.');
            if (dot >= 0) t = t.Substring(dot + 1);
            return t;
        }

        // ---- encoded structured types (see Parser.ParseTypeName) ----

        private static bool IsSetType(string typeName)
        {
            return typeName != null && typeName.StartsWith("set<");
        }

        private static bool IsStaticArrayType(string typeName)
        {
            return typeName != null && typeName.StartsWith("arr[");
        }

        // Follow type aliases to the underlying encoded type.
        private static string ResolveAlias(string typeName)
        {
            string current = typeName;
            for (int i = 0; i < 16 && current != null; i++)
            {
                string target;
                if (!_aliasTargets.TryGetValue(
                        BaseTypeName(current) ?? "", out target))
                    return current;
                if (string.Equals(target, current,
                        StringComparison.OrdinalIgnoreCase))
                    return current;
                current = target;
            }
            return current;
        }

        // "arr[1..5;0..3]<Elem>" -> dims as [lo,hi] text pairs.
        private static List<string[]> StaticArrayDims(string typeName)
        {
            var dims = new List<string[]>();
            int close = typeName.IndexOf(']');
            if (close < 0) return dims;
            string inside = typeName.Substring(4, close - 4);
            foreach (string dim in inside.Split(';'))
            {
                int dots = dim.IndexOf("..", StringComparison.Ordinal);
                if (dots < 0) continue;
                dims.Add(new[]
                {
                    dim.Substring(0, dots),
                    dim.Substring(dots + 2)
                });
            }
            return dims;
        }

        private static string StaticArrayElem(string typeName)
        {
            int lt = typeName.IndexOf('<');
            int gt = typeName.LastIndexOf('>');
            if (lt < 0 || gt <= lt) return "object";
            return typeName.Substring(lt + 1, gt - lt - 1);
        }

        // Element counts per dimension as C# expressions. Numeric
        // bounds fold to a literal; char/const bounds stay symbolic.
        private static string StaticArrayCounts(string typeName)
        {
            var parts = new List<string>();
            foreach (string[] dim in StaticArrayDims(typeName))
            {
                int lo, hi;
                if (TryBoundValue(dim[0], out lo) &&
                    TryBoundValue(dim[1], out hi))
                    parts.Add(Math.Max(0, hi - lo + 1).ToString());
                else
                    parts.Add("((" + BoundCode(dim[1]) + ") - (" +
                        BoundCode(dim[0]) + ") + 1)");
            }
            return string.Join(", ", parts);
        }

        private static bool TryBoundValue(string bound, out int value)
        {
            value = 0;
            if (bound == null) return false;
            string text = bound.Trim();
            if (text.Length == 3 && text[0] == '\'' && text[2] == '\'')
            {
                value = text[1];
                return true;
            }
            bool hex = text.StartsWith("$") || text.StartsWith("-$");
            if (hex) text = text.Replace("$", "");
            return int.TryParse(text,
                hex ? System.Globalization.NumberStyles.HexNumber
                    : System.Globalization.NumberStyles.Integer,
                System.Globalization.CultureInfo.InvariantCulture,
                out value);
        }

        // Bound text -> C# expression: 'c' stays a char literal,
        // $FF becomes 0xFF, names/numbers pass through.
        private static string BoundCode(string bound)
        {
            string text = (bound ?? "0").Trim();
            if (text.StartsWith("-$")) return "-0x" + text.Substring(2);
            if (text.StartsWith("$")) return "0x" + text.Substring(1);
            return text;
        }

        private static void AddMember(string typeName, string member,
            string memberType)
        {
            string key = Lower(typeName);
            HashSet<string> members;
            if (!_typeMembers.TryGetValue(key, out members))
            {
                members = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                _typeMembers[key] = members;
            }
            members.Add(member);
            if (memberType != null)
            {
                Dictionary<string, string> types;
                if (!_memberTypes.TryGetValue(key, out types))
                {
                    types = new Dictionary<string, string>(
                        StringComparer.OrdinalIgnoreCase);
                    _memberTypes[key] = types;
                }
                types[member] = memberType;
            }
        }

        private static void AddMethodName(string typeName, string method)
        {
            string key = Lower(BaseTypeName(typeName));
            HashSet<string> methods;
            if (!_typeMethods.TryGetValue(key, out methods))
            {
                methods = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);
                _typeMethods[key] = methods;
            }
            methods.Add(method);
        }

        private static void BuildNameMaps(UnitNode unit)
        {
            _withScopes = new List<WithScope>();
            _knownScopes = new List<HashSet<string>>();
            _scopedVarTypes = new List<Dictionary<string, string>>();
            _typeMembers = new Dictionary<string, HashSet<string>>();
            _memberTypes =
                new Dictionary<string, Dictionary<string, string>>();
            _unitVarTypes = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            _procReturnTypes = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            _knownGlobals = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _recordTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            _aliasTargets = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            _typeMethods = new Dictionary<string, HashSet<string>>();
            _currentClassName = null;
            _withCounter = 0;

            foreach (RecordDecl rec in unit.Records)
            {
                _recordTypes.Add(rec.Name);
                _knownGlobals.Add(rec.Name);
                foreach (FieldDecl field in rec.Fields)
                    foreach (string name in field.Names)
                        AddMember(rec.Name, name, field.TypeName);
            }
            foreach (ClassDecl cls in unit.Classes)
            {
                _knownGlobals.Add(cls.Name);
                foreach (FieldDecl field in cls.Fields)
                    foreach (string name in field.Names)
                        AddMember(cls.Name, name, field.TypeName);
                foreach (PropertyDecl prop in cls.Properties)
                    AddMember(cls.Name, prop.Name, prop.TypeName);
                foreach (ProcDecl method in cls.Methods)
                {
                    AddMember(cls.Name, method.Name,
                        method.IsFunction ? method.ReturnType : null);
                    AddMethodName(cls.Name, method.Name);
                }
            }
            // Implementation-only methods (no declaration seen) and
            // free procedures.
            foreach (ProcDecl proc in unit.Procs)
            {
                if (proc.OwnerClass != null)
                {
                    AddMember(proc.OwnerClass, proc.Name,
                        proc.IsFunction ? proc.ReturnType : null);
                    AddMethodName(proc.OwnerClass, proc.Name);
                }
                else
                {
                    _knownGlobals.Add(proc.Name);
                    if (proc.IsFunction)
                        _procReturnTypes[proc.Name] = proc.ReturnType;
                }
            }
            // Inherit members from base classes declared in this unit.
            bool changed = true;
            int guard = 0;
            while (changed && guard++ < 32)
            {
                changed = false;
                foreach (ClassDecl cls in unit.Classes)
                {
                    if (cls.BaseClass == null) continue;
                    HashSet<string> baseMembers;
                    if (!_typeMembers.TryGetValue(
                            Lower(BaseTypeName(cls.BaseClass)), out baseMembers))
                        continue;
                    Dictionary<string, string> baseTypes;
                    _memberTypes.TryGetValue(
                        Lower(BaseTypeName(cls.BaseClass)), out baseTypes);
                    foreach (string member in new List<string>(baseMembers))
                    {
                        HashSet<string> mine;
                        if (!_typeMembers.TryGetValue(Lower(cls.Name), out mine) ||
                            !mine.Contains(member))
                        {
                            string memberType = null;
                            if (baseTypes != null)
                                baseTypes.TryGetValue(member, out memberType);
                            AddMember(cls.Name, member, memberType);
                            changed = true;
                        }
                    }
                }
            }
            // Inherit method names from base classes and interfaces.
            changed = true;
            guard = 0;
            while (changed && guard++ < 32)
            {
                changed = false;
                foreach (ClassDecl cls in unit.Classes)
                {
                    var ancestors = new List<string>();
                    if (cls.BaseClass != null) ancestors.Add(cls.BaseClass);
                    ancestors.AddRange(cls.Interfaces);
                    foreach (string ancestor in ancestors)
                    {
                        HashSet<string> methods;
                        if (!_typeMethods.TryGetValue(
                                Lower(BaseTypeName(ancestor)), out methods))
                            continue;
                        foreach (string method in
                            new List<string>(methods))
                        {
                            HashSet<string> mine;
                            if (!_typeMethods.TryGetValue(
                                    Lower(cls.Name), out mine) ||
                                !mine.Contains(method))
                            {
                                AddMethodName(cls.Name, method);
                                changed = true;
                            }
                        }
                    }
                }
            }
            foreach (EnumDecl enumDecl in unit.Enums)
            {
                _knownGlobals.Add(enumDecl.Name);
                foreach (EnumMemberDecl member in enumDecl.Members)
                    _knownGlobals.Add(member.Name);
            }
            foreach (InterfaceDecl iface in unit.Interfaces)
            {
                _knownGlobals.Add(iface.Name);
                foreach (ProcDecl method in iface.Methods)
                {
                    AddMember(iface.Name, method.Name,
                        method.IsFunction ? method.ReturnType : null);
                    AddMethodName(iface.Name, method.Name);
                }
                foreach (PropertyDecl prop in iface.Properties)
                    AddMember(iface.Name, prop.Name, prop.TypeName);
            }
            foreach (TypeAliasDecl alias in unit.Aliases)
            {
                _knownGlobals.Add(alias.Name);
                _aliasTargets[alias.Name] = alias.TargetType;
            }
            foreach (VarDecl v in unit.Vars)
                foreach (string name in v.Names)
                {
                    _knownGlobals.Add(name);
                    _unitVarTypes[name] = v.TypeName;
                }
            foreach (ConstDecl c in unit.Consts)
            {
                _knownGlobals.Add(c.Name);
                // Typed consts (array/set) need their type known
                // for index offsets and member inference.
                if (c.TypeName != null)
                    _unitVarTypes[c.Name] = c.TypeName;
            }
        }

        // Members of classes declared in other project units
        // (ancestor forms, frames, data modules), including the
        // members a class inherits, so with-qualification,
        // parenthesis-less method calls and type inference see
        // them like same-unit members.
        private static void RegisterContextMembers()
        {
            if (_context == null) return;
            foreach (ClassDecl cls in _context.Classes.Values)
            {
                _knownGlobals.Add(cls.Name);
                var chain = new List<ClassDecl> { cls };
                chain.AddRange(_context.Ancestors(cls));
                foreach (ClassDecl decl in chain)
                {
                    foreach (FieldDecl field in decl.Fields)
                        foreach (string name in field.Names)
                            AddMember(cls.Name, name, field.TypeName);
                    foreach (PropertyDecl prop in decl.Properties)
                        AddMember(cls.Name, prop.Name, prop.TypeName);
                    foreach (ProcDecl method in decl.Methods)
                    {
                        AddMember(cls.Name, method.Name,
                            method.IsFunction
                                ? method.ReturnType : null);
                        AddMethodName(cls.Name, method.Name);
                    }
                }
            }
        }

        private static bool IsKnownName(string name, ProcDecl currentProc)
        {
            return IsKnownName(name, currentProc, true);
        }

        private static bool IsKnownName(string name, ProcDecl currentProc,
            bool includeGlobals)
        {
            if (BuiltinNames.Contains(name)) return true;
            if (includeGlobals && _knownGlobals.Contains(name)) return true;
            foreach (HashSet<string> scope in _knownScopes)
                if (scope.Contains(name)) return true;
            if (currentProc != null)
            {
                if (string.Equals(name, currentProc.Name,
                        StringComparison.OrdinalIgnoreCase))
                    return true;
                foreach (ParamDecl param in currentProc.Params)
                    foreach (string paramName in param.Names)
                        if (string.Equals(name, paramName,
                                StringComparison.OrdinalIgnoreCase))
                            return true;
                foreach (VarDecl v in currentProc.LocalVars)
                    foreach (string localName in v.Names)
                        if (string.Equals(name, localName,
                                StringComparison.OrdinalIgnoreCase))
                            return true;
                foreach (ConstDecl c in currentProc.LocalConsts)
                    if (string.Equals(name, c.Name,
                            StringComparison.OrdinalIgnoreCase))
                        return true;
            }
            return false;
        }

        // Returns "_withN.Name" when Name is a known member of an
        // enclosing with target (innermost first) and not a known
        // local/parameter/global name; otherwise returns Name.
        private static string QualifyWithName(string name, ProcDecl currentProc)
        {
            // Delphi: a with member shadows unit globals (but we keep
            // locals/parameters winning, unlike Delphi, to avoid
            // silently rebinding routine variables).
            if (IsKnownName(name, currentProc, false)) return name;
            for (int i = _withScopes.Count - 1; i >= 0; i--)
                if (_withScopes[i].Members.Contains(name))
                    return _withScopes[i].TempName + "." + name;
            return name;
        }

        private static string InferType(Expr expr, ProcDecl currentProc)
        {
            var ident = expr as IdentExpr;
            if (ident != null)
            {
                for (int i = _scopedVarTypes.Count - 1; i >= 0; i--)
                {
                    string scoped;
                    if (_scopedVarTypes[i].TryGetValue(ident.Name, out scoped))
                        return scoped;
                }
                if (currentProc != null)
                {
                    if (string.Equals(ident.Name, "Result",
                            StringComparison.OrdinalIgnoreCase))
                        return currentProc.ReturnType;
                    foreach (ParamDecl param in currentProc.Params)
                        foreach (string paramName in param.Names)
                            if (string.Equals(ident.Name, paramName,
                                    StringComparison.OrdinalIgnoreCase))
                                return param.TypeName;
                    foreach (VarDecl v in currentProc.LocalVars)
                        foreach (string localName in v.Names)
                            if (string.Equals(ident.Name, localName,
                                    StringComparison.OrdinalIgnoreCase))
                                return v.TypeName;
                    foreach (ConstDecl c in currentProc.LocalConsts)
                        if (string.Equals(ident.Name, c.Name,
                                StringComparison.OrdinalIgnoreCase))
                            return c.TypeName;
                }
                string unitType;
                if (_unitVarTypes.TryGetValue(ident.Name, out unitType))
                    return unitType;
                if (_currentClassName != null)
                {
                    Dictionary<string, string> types;
                    string memberType;
                    if (_memberTypes.TryGetValue(Lower(_currentClassName),
                            out types) &&
                        types.TryGetValue(ident.Name, out memberType))
                        return memberType;
                }
                // A with-qualified member used as a nested with target:
                // with person do with Address do ...
                if (!IsKnownName(ident.Name, currentProc))
                {
                    for (int i = _withScopes.Count - 1; i >= 0; i--)
                    {
                        if (!_withScopes[i].Members.Contains(ident.Name))
                            continue;
                        Dictionary<string, string> types;
                        string memberType;
                        if (_withScopes[i].TypeName != null &&
                            _memberTypes.TryGetValue(
                                Lower(BaseTypeName(_withScopes[i].TypeName)),
                                out types) &&
                            types.TryGetValue(ident.Name, out memberType))
                            return memberType;
                        return null;
                    }
                }
                return null;
            }
            var member = expr as MemberExpr;
            if (member != null)
            {
                if (string.Equals(member.Name, "Create",
                        StringComparison.OrdinalIgnoreCase))
                {
                    // TStringList.Create, TList<string>.Create,
                    // System.Text.StringBuilder.Create: the type
                    // text is the inferred type.
                    string typePath = FlattenPath(member.Target);
                    if (typePath != null) return typePath;
                }
                string targetType = InferType(member.Target, currentProc);
                if (targetType == null) return null;
                Dictionary<string, string> types;
                string memberType;
                if (_memberTypes.TryGetValue(Lower(BaseTypeName(targetType)),
                        out types) &&
                    types.TryGetValue(member.Name, out memberType))
                    return memberType;
                return null;
            }
            var call = expr as CallExpr;
            if (call != null)
            {
                var calleeIdent = call.Callee as IdentExpr;
                if (calleeIdent != null)
                {
                    string returnType;
                    if (_procReturnTypes.TryGetValue(calleeIdent.Name,
                            out returnType))
                        return returnType;
                    return null;
                }
                // Member call: method return type, or X.Create(...) -> X.
                return InferType(call.Callee, currentProc);
            }
            var index = expr as IndexExpr;
            if (index != null)
            {
                string targetType = ResolveAlias(
                    InferType(index.Target, currentProc));
                if (targetType == null) return null;
                if (IsStaticArrayType(targetType))
                    return StaticArrayElem(targetType);
                if (targetType.EndsWith("[]"))
                    return targetType.Substring(0, targetType.Length - 2);
                // Hybrid generic indexer: names[0] is the element
                // type, ages['raven'] the dictionary value type.
                List<string> genericArgs = GenericTypeArgs(targetType);
                if (genericArgs != null && genericArgs.Count > 0)
                {
                    string baseName = BaseTypeName(targetType) ?? "";
                    bool isDictionary =
                        string.Equals(baseName, "TDictionary",
                            StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(baseName, "Dictionary",
                            StringComparison.OrdinalIgnoreCase);
                    return isDictionary && genericArgs.Count > 1
                        ? genericArgs[1] : genericArgs[0];
                }
                return null;
            }
            if (expr is SetLiteralExpr)
                return "set<Integer>";
            return null;
        }

        private static void GenerateClass(
            StringBuilder sb, ClassDecl cls, List<ProcDecl> impls, DfmNode dfm)
        {
            _currentClassName = cls.Name;
            string baseClass = cls.BaseClass == null ? null : MapType(cls.BaseClass);
            var ancestors = new List<string>();
            // class(TObject, IFoo): explicit object base is dropped,
            // C# does not need it next to interface implementations.
            if (baseClass != null && baseClass != "object")
                ancestors.Add(baseClass);
            foreach (string iface in cls.Interfaces)
                ancestors.Add(MapType(iface));
            sb.Append("public class " + cls.Name);
            if (ancestors.Count > 0)
                sb.Append(" : " + string.Join(", ", ancestors));
            sb.AppendLine();
            sb.AppendLine("{");

            var dfmChildren = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (dfm != null)
                foreach (DfmNode child in dfm.Children)
                    dfmChildren.Add(child.Name);

            string classKind = _context == null
                ? null : _context.ClassKind(cls);
            var ancestorFields = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            if (_context != null)
                foreach (ClassDecl ancestor in _context.Ancestors(cls))
                    foreach (FieldDecl field in ancestor.Fields)
                        foreach (string name in field.Names)
                            ancestorFields.Add(name);

            foreach (FieldDecl field in cls.Fields)
            {
                foreach (string name in field.Names)
                {
                    if (ancestorFields.Contains(name))
                    {
                        sb.AppendLine("    // " + name +
                            ": inherited field, declared on the " +
                            "ancestor class");
                        continue;
                    }
                    sb.Append("    public ").Append(MapType(field.TypeName))
                      .Append(' ').Append(name);
                    // Components present in the DFM are created by
                    // InitializeComponent; other fields get their
                    // Delphi zero value ('' / empty set / allocated
                    // array / auto-created known non-visual types).
                    if (!dfmChildren.Contains(name))
                        sb.Append(DefaultInitializer(field.TypeName));
                    sb.AppendLine(";");
                }
            }

            var methodNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            foreach (ProcDecl method in cls.Methods)
                methodNames.Add(method.Name);
            foreach (ProcDecl impl in impls)
                methodNames.Add(impl.Name);
            foreach (PropertyDecl prop in cls.Properties)
            {
                if (prop.IsIndexed)
                {
                    sb.AppendLine("    // TODO museDelphi: indexed property " +
                        prop.Name + " is not supported yet");
                    continue;
                }
                var accessors = new List<string>();
                if (prop.ReadName != null)
                    accessors.Add("get { return " +
                        (methodNames.Contains(prop.ReadName)
                            ? prop.ReadName + "()"
                            : prop.ReadName) + "; }");
                if (prop.WriteName != null)
                    accessors.Add("set { " +
                        (methodNames.Contains(prop.WriteName)
                            ? prop.WriteName + "(value)"
                            : prop.WriteName + " = value") + "; }");
                if (accessors.Count == 0)
                {
                    sb.AppendLine("    // TODO museDelphi: property " +
                        prop.Name + " has no read/write specifier");
                    continue;
                }
                sb.AppendLine("    public " + MapType(prop.TypeName) + " " +
                    prop.Name + " { " + string.Join(" ", accessors) + " }");
            }

            // Delphi exception subclasses are raised as
            // EMy.Create('msg') / EMy.Create, which become
            // new EMy("msg") / new EMy(); emit both constructors so the
            // generated class compiles against the runtime Exception.
            bool isExceptionClass =
                baseClass == "MuseDelphi.Runtime.Exception" ||
                baseClass == "MuseDelphi.Runtime.EConvertError" ||
                baseClass == "MuseDelphi.Runtime.EAccessViolation" ||
                baseClass == "MuseDelphi.Runtime.EDivByZero";
            if (isExceptionClass)
            {
                sb.AppendLine("    public " + cls.Name + "() { }");
                sb.AppendLine("    public " + cls.Name +
                    "(string message) : base(message) { }");
            }

            bool isDfmRoot = dfm != null &&
                string.Equals(dfm.ClassName, cls.Name, StringComparison.OrdinalIgnoreCase);
            if (isDfmRoot)
            {
                sb.AppendLine("    public " + cls.Name + "()");
                sb.AppendLine("    {");
                sb.AppendLine("        InitializeComponent();");
                if (classKind != null)
                {
                    // Delphi fires OnCreate after the whole form
                    // (including inherited parts) is streamed. The
                    // base constructor runs first, so only the
                    // most-derived class invokes it, after its own
                    // InitializeComponent applied the overrides.
                    sb.AppendLine("        if (GetType() == typeof(" +
                        cls.Name + ") && OnCreate != null)");
                    sb.AppendLine("            OnCreate(this);");
                }
                sb.AppendLine("    }");
            }

            var implByName = new Dictionary<string, ProcDecl>(
                StringComparer.OrdinalIgnoreCase);
            foreach (ProcDecl impl in impls)
                implByName[impl.Name] = impl;

            var emitted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ProcDecl sig in cls.Methods)
            {
                ProcDecl impl;
                if (implByName.TryGetValue(sig.Name, out impl))
                {
                    GenerateProc(sb, impl,
                        MethodPrefix(cls, classKind, impl));
                    emitted.Add(sig.Name);
                }
                else
                {
                    // Declared but not implemented: empty body.
                    var empty = new ProcDecl
                    {
                        Name = sig.Name,
                        IsFunction = sig.IsFunction,
                        Params = sig.Params,
                        ReturnType = sig.ReturnType,
                        Body = new List<Stmt>()
                    };
                    GenerateProc(sb, empty,
                        MethodPrefix(cls, classKind, empty));
                    emitted.Add(sig.Name);
                }
            }
            foreach (ProcDecl impl in impls)
                if (!emitted.Contains(impl.Name))
                    GenerateProc(sb, impl,
                        MethodPrefix(cls, classKind, impl));

            if (isDfmRoot)
            {
                var dfmMethodNames = new List<string>();
                foreach (ProcDecl sig in cls.Methods) dfmMethodNames.Add(sig.Name);
                foreach (ProcDecl impl in impls) dfmMethodNames.Add(impl.Name);
                // A derived DFM may restate an event with an
                // ancestor handler name.
                if (_context != null)
                    foreach (ClassDecl ancestor in
                        _context.Ancestors(cls))
                        foreach (ProcDecl sig in ancestor.Methods)
                            dfmMethodNames.Add(sig.Name);
                sb.Append(WinFormsCodeGen.GenerateInitializeComponent(
                    dfm, dfmMethodNames, _context, cls));
            }
            sb.AppendLine("}");
            _currentClassName = null;
        }

        // Form/frame/data-module methods are virtual so an
        // inherited event wired by the base InitializeComponent
        // dispatches to a same-name handler in the derived class,
        // like Delphi's by-name streaming lookup. A method whose
        // signature matches an ancestor method becomes override.
        private static string MethodPrefix(
            ClassDecl cls, string classKind, ProcDecl proc)
        {
            if (classKind == null || _context == null)
                return "    public ";
            foreach (ClassDecl ancestor in _context.Ancestors(cls))
                foreach (ProcDecl sig in ancestor.Methods)
                    if (SameSignature(sig, proc))
                        return "    public override ";
            return "    public virtual ";
        }

        private static bool SameSignature(ProcDecl a, ProcDecl b)
        {
            if (!string.Equals(a.Name, b.Name,
                    StringComparison.OrdinalIgnoreCase))
                return false;
            if (a.IsFunction != b.IsFunction) return false;
            if (a.IsFunction &&
                MapType(a.ReturnType) != MapType(b.ReturnType))
                return false;
            var aParams = new List<string>();
            foreach (ParamDecl param in a.Params)
                foreach (string name in param.Names)
                    aParams.Add((param.ByRef ? "ref " : "") +
                        MapType(param.TypeName));
            var bParams = new List<string>();
            foreach (ParamDecl param in b.Params)
                foreach (string name in param.Names)
                    bParams.Add((param.ByRef ? "ref " : "") +
                        MapType(param.TypeName));
            if (aParams.Count != bParams.Count) return false;
            for (int i = 0; i < aParams.Count; i++)
                if (aParams[i] != bParams[i]) return false;
            return true;
        }

        private static bool NeedsNew(string typeName)
        {
            // Only auto-create a few known non-visual types. Form and
            // component fields are created by CreateForm/InitializeComponent,
            // and other objects follow the Delphi Create/Free pattern.
            switch (typeName)
            {
                case "TStringList":
                case "TIdTCPClient":
                case "TIdTCPServer":
                case "TIdHTTP":
                case "TIdFTP":
                case "TIdSMTP":
                case "TIdPOP3":
                case "TIdMessage":
                case "TIdSSLIOHandlerSocketOpenSSL":
                case "TClientDataSet":
                case "TADOConnection":
                case "TADOQuery":
                case "TADOTable":
                case "TADODataSet":
                case "TADOCommand":
                case "TDataSource":
                    return true;
                default:
                    return false;
            }
        }

        // "new int[5]", "new int[2, 2]", "new int[3][]" (nested):
        // insert the counts into the first bracket pair of the
        // mapped array type.
        private static string ArrayAllocCode(
            string resolvedType, string counts)
        {
            string mapped = MapType(resolvedType);
            int open = mapped.IndexOf('[');
            int close = open < 0 ? -1 : mapped.IndexOf(']', open);
            if (open < 0 || close < 0) return "new " + mapped + "()";
            return "new " + mapped.Substring(0, open) + "[" + counts +
                "]" + mapped.Substring(close + 1);
        }

        // Delphi zero value for a declared type, as " = ..." or "".
        // Dynamic arrays start as an empty array rather than null so
        // Length-style code cannot hit a null reference; Assigned(arr)
        // therefore differs from Delphi for a fresh dynamic array
        // (true here, false in Delphi).
        private static string DefaultInitializer(string typeName)
        {
            string resolved = ResolveAlias(typeName);
            if (resolved == null) return "";
            if (IsSetType(resolved))
                return " = new MuseDelphi.Runtime.TSet()";
            if (IsStaticArrayType(resolved))
                return " = " + ArrayAllocCode(resolved,
                    StaticArrayCounts(resolved));
            if (resolved.EndsWith("[]"))
                return " = " + ArrayAllocCode(resolved, "0");
            if (NeedsNew(typeName) ||
                IsGenericCollection(resolved) ||
                _recordTypes.Contains(BaseTypeName(typeName) ?? ""))
                // Generic collections auto-create like TStringList
                // (Delphi would leave them nil until Create;
                // Assigned(list) therefore differs, as with
                // TStringList and dynamic arrays).
                return " = new " + MapType(typeName) + "()";
            if (MapType(typeName) == "string")
                return " = \"\"";
            return "";
        }

        private static string Initializer(VarDecl v)
        {
            if (v.Initializer != null)
                return " = " + ExprCode(v.Initializer, null);
            return DefaultInitializer(v.TypeName);
        }

        private static string ConstLine(ConstDecl c, string prefix)
        {
            string resolved = ResolveAlias(c.TypeName);
            // Array/set constants cannot be C# const; they become
            // static readonly fields (or plain locals inside a proc).
            if (c.Value is ArrayLiteralExpr && resolved != null &&
                (IsStaticArrayType(resolved) || resolved.EndsWith("[]")))
            {
                string decl = prefix.IndexOf("public") >= 0
                    ? "public static readonly " : "";
                return decl + MapType(c.TypeName) + " " + c.Name +
                    " = " + ArrayLiteralCode(
                        (ArrayLiteralExpr)c.Value, resolved, null) + ";";
            }
            if (c.Value is SetLiteralExpr || IsSetType(resolved))
            {
                string decl = prefix.IndexOf("public") >= 0
                    ? "public static readonly " : "";
                string type = c.TypeName != null
                    ? MapType(c.TypeName) : "MuseDelphi.Runtime.TSet";
                return decl + type + " " + c.Name + " = " +
                    ExprCode(c.Value, null) + ";";
            }
            string constType = c.TypeName != null
                ? MapType(c.TypeName) : InferConstType(c.Value);
            return prefix + constType + " " + c.Name + " = " +
                ExprCode(c.Value, null) + ";";
        }

        private static string InferConstType(Expr value)
        {
            var lit = value as LiteralExpr;
            if (lit != null)
            {
                if (lit.IsString) return "string";
                if (lit.Text == "true" || lit.Text == "false") return "bool";
                if (lit.Text.Contains(".") || lit.Text.Contains("e") ||
                    lit.Text.Contains("E")) return "double";
                return "int";
            }
            return "int";
        }

        private static string ParamListCode(ProcDecl proc)
        {
            var paramParts = new List<string>();
            foreach (ParamDecl param in proc.Params)
            {
                foreach (string name in param.Names)
                {
                    string part = (param.ByRef ? "ref " : "") +
                        MapType(param.TypeName) + " " + name;
                    if (param.DefaultValue != null)
                        part += " = " + ExprCode(param.DefaultValue, null);
                    paramParts.Add(part);
                }
            }
            return string.Join(", ", paramParts);
        }

        private static void GenerateProc(StringBuilder sb, ProcDecl proc, string prefix)
        {
            string returnType = proc.IsFunction ? MapType(proc.ReturnType) : "void";
            sb.AppendLine(prefix + returnType + " " + proc.Name +
                "(" + ParamListCode(proc) + ")");
            sb.AppendLine(IndentOf(prefix) + "{");
            string inner = IndentOf(prefix) + "    ";
            foreach (ConstDecl c in proc.LocalConsts)
                sb.AppendLine(inner + ConstLine(c, "const "));
            foreach (VarDecl v in proc.LocalVars)
                foreach (string name in v.Names)
                    sb.AppendLine(inner + MapType(v.TypeName) + " " + name +
                        Initializer(v) + ";");
            if (proc.IsFunction)
                sb.AppendLine(inner + returnType + " Result = default(" + returnType + ");");
            if (proc.Body != null)
                foreach (Stmt stmt in proc.Body)
                    GenerateStmt(sb, stmt, (inner.Length / 4), proc);
            if (proc.IsFunction)
                sb.AppendLine(inner + "return Result;");
            sb.AppendLine(IndentOf(prefix) + "}");
        }

        private static string IndentOf(string prefix)
        {
            int i = 0;
            while (i < prefix.Length && prefix[i] == ' ') i++;
            return prefix.Substring(0, i);
        }

        private static void GenerateStmt(
            StringBuilder sb, Stmt stmt, int indent, ProcDecl currentProc)
        {
            string pad = new string(' ', indent * 4);

            var block = stmt as BlockStmt;
            if (block != null)
            {
                sb.AppendLine(pad + "{");
                foreach (Stmt s in block.Statements)
                    GenerateStmt(sb, s, indent + 1, currentProc);
                sb.AppendLine(pad + "}");
                return;
            }
            var assign = stmt as AssignStmt;
            if (assign != null)
            {
                string valueCode = ExprCode(assign.Value, currentProc);
                // Variant -> typed variable needs the explicit
                // conversion operator: x := v becomes x = (int)v.
                string valueType = ResolveAlias(
                    InferType(assign.Value, currentProc));
                string targetType = ResolveAlias(
                    InferType(assign.Target, currentProc));
                if (valueType != null && targetType != null &&
                    (string.Equals(valueType, "Variant",
                         StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(valueType, "OleVariant",
                         StringComparison.OrdinalIgnoreCase)) &&
                    !string.Equals(targetType, "Variant",
                         StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(targetType, "OleVariant",
                         StringComparison.OrdinalIgnoreCase))
                    valueCode = "(" + MapType(targetType) + ")(" +
                        valueCode + ")";
                sb.AppendLine(pad + TargetCode(assign.Target, currentProc) +
                    " = " + valueCode + ";");
                return;
            }
            var ifStmt = stmt as IfStmt;
            if (ifStmt != null)
            {
                sb.AppendLine(pad + "if (" + ExprCode(ifStmt.Condition, currentProc) + ")");
                GenerateBranch(sb, ifStmt.ThenBranch, indent, currentProc);
                if (ifStmt.ElseBranch != null)
                {
                    sb.AppendLine(pad + "else");
                    GenerateBranch(sb, ifStmt.ElseBranch, indent, currentProc);
                }
                return;
            }
            var whileStmt = stmt as WhileStmt;
            if (whileStmt != null)
            {
                sb.AppendLine(pad + "while (" + ExprCode(whileStmt.Condition, currentProc) + ")");
                GenerateBranch(sb, whileStmt.Body, indent, currentProc);
                return;
            }
            var forStmt = stmt as ForStmt;
            if (forStmt != null)
            {
                string cmp = forStmt.DownTo ? ">=" : "<=";
                string step = forStmt.DownTo ? "--" : "++";
                string forVar = QualifyWithName(forStmt.Variable, currentProc);
                sb.AppendLine(pad + "for (" + forVar + " = " +
                    ExprCode(forStmt.From, currentProc) + "; " + forVar +
                    " " + cmp + " " + ExprCode(forStmt.To, currentProc) + "; " +
                    forVar + step + ")");
                GenerateBranch(sb, forStmt.Body, indent, currentProc);
                return;
            }
            var repeat = stmt as RepeatStmt;
            if (repeat != null)
            {
                sb.AppendLine(pad + "do");
                sb.AppendLine(pad + "{");
                foreach (Stmt s in repeat.Body)
                    GenerateStmt(sb, s, indent + 1, currentProc);
                sb.AppendLine(pad + "} while (!(" +
                    ExprCode(repeat.Condition, currentProc) + "));");
                return;
            }
            var tryStmt = stmt as TryStmt;
            if (tryStmt != null)
            {
                sb.AppendLine(pad + "try");
                sb.AppendLine(pad + "{");
                foreach (Stmt s in tryStmt.Body)
                    GenerateStmt(sb, s, indent + 1, currentProc);
                sb.AppendLine(pad + "}");
                foreach (ExceptHandler handler in tryStmt.Handlers)
                {
                    sb.AppendLine(pad + "catch (" + MapType(handler.TypeName) +
                        (handler.VarName != null ? " " + handler.VarName : "") + ")");
                    sb.AppendLine(pad + "{");
                    if (handler.VarName != null)
                    {
                        _knownScopes.Add(new HashSet<string>(
                            StringComparer.OrdinalIgnoreCase) { handler.VarName });
                        _scopedVarTypes.Add(new Dictionary<string, string>(
                            StringComparer.OrdinalIgnoreCase)
                            { { handler.VarName, handler.TypeName } });
                    }
                    GenerateStmt(sb, handler.Body, indent + 1, currentProc);
                    if (handler.VarName != null)
                    {
                        _knownScopes.RemoveAt(_knownScopes.Count - 1);
                        _scopedVarTypes.RemoveAt(_scopedVarTypes.Count - 1);
                    }
                    sb.AppendLine(pad + "}");
                }
                if (tryStmt.ElseBody != null)
                {
                    sb.AppendLine(pad + "catch (System.Exception)");
                    sb.AppendLine(pad + "{");
                    foreach (Stmt s in tryStmt.ElseBody)
                        GenerateStmt(sb, s, indent + 1, currentProc);
                    sb.AppendLine(pad + "}");
                }
                if (tryStmt.FinallyBody != null)
                {
                    sb.AppendLine(pad + "finally");
                    sb.AppendLine(pad + "{");
                    foreach (Stmt s in tryStmt.FinallyBody)
                        GenerateStmt(sb, s, indent + 1, currentProc);
                    sb.AppendLine(pad + "}");
                }
                return;
            }
            var raiseStmt = stmt as RaiseStmt;
            if (raiseStmt != null)
            {
                sb.AppendLine(pad + (raiseStmt.Value == null
                    ? "throw;"
                    : "throw " + ExprCode(raiseStmt.Value, currentProc) + ";"));
                return;
            }
            var caseStmt = stmt as CaseStmt;
            if (caseStmt != null)
            {
                GenerateCaseStmt(sb, caseStmt, indent, currentProc);
                return;
            }
            var withStmt = stmt as WithStmt;
            if (withStmt != null)
            {
                GenerateWithStmt(sb, withStmt, 0, indent, currentProc);
                return;
            }
            var callStmt = stmt as CallStmt;
            if (callStmt != null)
            {
                sb.AppendLine(pad + CallStmtCode(callStmt.Call, currentProc) + ";");
                return;
            }
            sb.AppendLine(pad + "// TODO museDelphi: unsupported statement");
        }

        private static void GenerateWithStmt(
            StringBuilder sb, WithStmt withStmt, int targetIndex,
            int indent, ProcDecl currentProc)
        {
            string pad = new string(' ', indent * 4);
            if (targetIndex >= withStmt.Targets.Count)
            {
                GenerateStmt(sb, withStmt.Body, indent, currentProc);
                return;
            }
            Expr target = withStmt.Targets[targetIndex];
            string targetType = InferType(target, currentProc);
            string tempName = "_with" + _withCounter++;
            bool isRecord = targetType != null &&
                _recordTypes.Contains(BaseTypeName(targetType) ?? "");
            bool isLValue = target is IdentExpr || target is MemberExpr ||
                target is IndexExpr;
            // Records are structs: a plain temp would be a copy and
            // member assignments would be lost, so alias by ref when
            // the target is an lvalue. A non-lvalue record target
            // (function result) gets a copy; writes to it are lost.
            string decl = isRecord && isLValue
                ? "ref var " + tempName + " = ref "
                : "var " + tempName + " = ";
            sb.AppendLine(pad + "{");
            sb.AppendLine(pad + "    " + decl +
                ExprCode(target, currentProc) + ";");
            var scope = new WithScope
            {
                TempName = tempName,
                TypeName = targetType,
                Members = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase)
            };
            HashSet<string> members;
            if (targetType != null &&
                _typeMembers.TryGetValue(Lower(BaseTypeName(targetType)),
                    out members))
                foreach (string member in members)
                    scope.Members.Add(member);
            _withScopes.Add(scope);
            GenerateWithStmt(sb, withStmt, targetIndex + 1,
                indent + 1, currentProc);
            _withScopes.RemoveAt(_withScopes.Count - 1);
            sb.AppendLine(pad + "}");
        }

        private static void GenerateBranch(
            StringBuilder sb, Stmt branch, int indent, ProcDecl currentProc)
        {
            if (branch is BlockStmt)
                GenerateStmt(sb, branch, indent, currentProc);
            else
                GenerateStmt(sb, branch, indent + 1, currentProc);
        }

        private static void GenerateCaseStmt(
            StringBuilder sb, CaseStmt caseStmt, int indent, ProcDecl currentProc)
        {
            string pad = new string(' ', indent * 4);
            string innerPad = new string(' ', (indent + 1) * 4);
            sb.AppendLine(pad + "switch (" +
                ExprCode(caseStmt.Selector, currentProc) + ")");
            sb.AppendLine(pad + "{");
            int branchIndex = 0;
            foreach (CaseBranch branch in caseStmt.Branches)
            {
                int labelIndex = 0;
                foreach (CaseLabel label in branch.Labels)
                {
                    if (label.High == null)
                    {
                        sb.AppendLine(innerPad + "case " +
                            LabelCode(label.Low, currentProc) + ":");
                        labelIndex++;
                        continue;
                    }
                    // Range label: expand literal ranges, otherwise use
                    // a when-pattern (enum/const bounds).
                    int lo, hi;
                    bool loChar, hiChar;
                    if (TryLabelOrdinal(label.Low, out lo, out loChar) &&
                        TryLabelOrdinal(label.High, out hi, out hiChar) &&
                        loChar == hiChar && hi >= lo && hi - lo <= 256)
                    {
                        for (int v = lo; v <= hi; v++)
                            sb.AppendLine(innerPad + "case " +
                                (loChar ? CharLiteral((char)v) : v.ToString()) + ":");
                    }
                    else
                    {
                        string varName = "_case" + branchIndex + "_" + labelIndex;
                        sb.AppendLine(innerPad + "case var " + varName +
                            " when " + varName + " >= " +
                            LabelCode(label.Low, currentProc) + " && " +
                            varName + " <= " +
                            LabelCode(label.High, currentProc) + ":");
                    }
                    labelIndex++;
                }
                GenerateStmt(sb, branch.Body, indent + 2, currentProc);
                sb.AppendLine(innerPad + "    break;");
                branchIndex++;
            }
            if (caseStmt.ElseBody != null)
            {
                sb.AppendLine(innerPad + "default:");
                foreach (Stmt s in caseStmt.ElseBody)
                    GenerateStmt(sb, s, indent + 2, currentProc);
                sb.AppendLine(innerPad + "    break;");
            }
            sb.AppendLine(pad + "}");
        }

        private static string LabelCode(Expr label, ProcDecl currentProc)
        {
            // Delphi char labels are string literals: case 'a' of ...
            var lit = label as LiteralExpr;
            if (lit != null && lit.IsString && lit.Text.Length == 1)
                return CharLiteral(lit.Text[0]);
            return ExprCode(label, currentProc);
        }

        private static string CharLiteral(char c)
        {
            switch (c)
            {
                case '\'': return "'\\''";
                case '\\': return "'\\\\'";
                case '\r': return "'\\r'";
                case '\n': return "'\\n'";
                case '\t': return "'\\t'";
                default:
                    if (c < 0x20)
                        return "'\\u" + ((int)c).ToString("x4") + "'";
                    return "'" + c + "'";
            }
        }

        private static bool TryLabelOrdinal(Expr label, out int value, out bool isChar)
        {
            value = 0;
            isChar = false;
            var lit = label as LiteralExpr;
            if (lit != null)
            {
                if (lit.IsString && lit.Text.Length == 1)
                {
                    value = lit.Text[0];
                    isChar = true;
                    return true;
                }
                if (!lit.IsString)
                {
                    string text = lit.Text.StartsWith("$")
                        ? lit.Text.Substring(1) : lit.Text;
                    System.Globalization.NumberStyles style =
                        lit.Text.StartsWith("$")
                        ? System.Globalization.NumberStyles.HexNumber
                        : System.Globalization.NumberStyles.Integer;
                    return int.TryParse(text, style,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out value);
                }
                return false;
            }
            var unary = label as UnaryExpr;
            if (unary != null && unary.Op == "-" &&
                TryLabelOrdinal(unary.Operand, out value, out isChar) && !isChar)
            {
                value = -value;
                return true;
            }
            return false;
        }

        private static string CallStmtCode(Expr expr, ProcDecl currentProc)
        {
            var call = expr as CallExpr;
            var ident = expr as IdentExpr;
            var memberOnly = expr as MemberExpr;
            // DotNet.Call as a statement: a valid target becomes
            // the direct call via ExprCode below; an invalid one
            // must be a bare comment (null; would not compile).
            if (call != null && IsDotNetCall(call) &&
                !IsValidDotNetCall(call))
                return "/* TODO museDelphi: DotNet.Call needs a " +
                    "string literal target like 'System.Math.Max' */";
            if (memberOnly != null &&
                string.Equals(memberOnly.Name, "Call",
                    StringComparison.OrdinalIgnoreCase) &&
                string.Equals(RootIdentName(memberOnly.Target),
                    "DotNet", StringComparison.OrdinalIgnoreCase))
                return "/* TODO museDelphi: DotNet.Call needs a " +
                    "string literal target like 'System.Math.Max' */";
            if (memberOnly != null &&
                string.Equals(memberOnly.Name, "Free", StringComparison.OrdinalIgnoreCase))
                return "/* " + ExprCode(memberOnly.Target, currentProc) + ".Free() */";
            if (memberOnly != null)
            {
                // Parameterless call without parentheses, e.g.
                // Application.Initialize; / Application.Run;
                // (ExprCode already adds () for known methods.)
                string code = ExprCode(memberOnly, currentProc);
                return code.EndsWith("()") ? code : code + "()";
            }
            if (ident != null)
            {
                switch (ident.Name.ToLowerInvariant())
                {
                    case "exit":
                        return currentProc != null && currentProc.IsFunction
                            ? "return Result" : "return";
                    case "break": return "break";
                    case "continue": return "continue";
                    case "readln": return "Console.ReadLine()";
                    case "writeln": return "Console.WriteLine()";
                    case "free":
                        // Bare Free; inside with: GC no-op, like obj.Free.
                        if (_withScopes.Count > 0) return "/* Free() */";
                        break;
                }
                return QualifyWithName(ident.Name, currentProc) + "()";
            }
            if (call != null)
            {
                var calleeIdent = call.Callee as IdentExpr;
                if (calleeIdent != null)
                {
                    string name = calleeIdent.Name.ToLowerInvariant();
                    if ((name == "include" || name == "exclude") &&
                        call.Args.Count == 2)
                    {
                        // Value semantics: S := S.With(x).
                        string target = TargetCode(call.Args[0], currentProc);
                        string method = name == "include"
                            ? ".With(" : ".Without(";
                        return target + " = " + target + method +
                            OrdinalCode(call.Args[1], currentProc) + ")";
                    }
                    if (name == "setlength" && call.Args.Count >= 2)
                    {
                        string targetType = ResolveAlias(
                            InferType(call.Args[0], currentProc));
                        if (string.Equals(targetType, "string",
                                StringComparison.OrdinalIgnoreCase) &&
                            call.Args.Count == 2)
                        {
                            string target = TargetCode(
                                call.Args[0], currentProc);
                            return target + " = SysUtils.SetLength(" +
                                target + ", " +
                                ExprCode(call.Args[1], currentProc) + ")";
                        }
                        if (call.Args.Count > 2)
                            // Multi-dim SetLength is not supported.
                            return "/* TODO museDelphi: multi-dim " +
                                "SetLength is not supported yet */";
                        return "System.Array.Resize(ref " +
                            TargetCode(call.Args[0], currentProc) + ", " +
                            ExprCode(call.Args[1], currentProc) + ")";
                    }
                    if (name == "writeln")
                        return "Console.WriteLine(" + ArgsCode(call, currentProc) + ")";
                    if (name == "write")
                        return "Console.Write(" + ArgsCode(call, currentProc) + ")";
                    if (name == "readln" && call.Args.Count == 1)
                        return TargetCode(call.Args[0], currentProc) + " = Console.ReadLine()";
                    if (name == "showmessage")
                        return "Dialogs.ShowMessage(" + ArgsCode(call, currentProc) + ")";
                    if (name == "inc" && call.Args.Count >= 1)
                        return call.Args.Count == 1
                            ? TargetCode(call.Args[0], currentProc) + "++"
                            : TargetCode(call.Args[0], currentProc) + " += " +
                              ExprCode(call.Args[1], currentProc);
                    if (name == "dec" && call.Args.Count >= 1)
                        return call.Args.Count == 1
                            ? TargetCode(call.Args[0], currentProc) + "--"
                            : TargetCode(call.Args[0], currentProc) + " -= " +
                              ExprCode(call.Args[1], currentProc);
                }
                var member = call.Callee as MemberExpr;
                if (member != null &&
                    string.Equals(member.Name, "Free", StringComparison.OrdinalIgnoreCase))
                {
                    // Delphi Free: no-op under GC in the skeleton.
                    return "/* " + ExprCode(member.Target, currentProc) + ".Free() */";
                }
                if (member != null &&
                    string.Equals(member.Name, "CreateForm", StringComparison.OrdinalIgnoreCase) &&
                    call.Args.Count == 2)
                {
                    // Application.CreateForm(TForm1, Form1)
                    return ExprCode(member.Target, currentProc) +
                        ".CreateForm<" + ExprCode(call.Args[0], currentProc) +
                        ">(out " + TargetCode(call.Args[1], currentProc) + ")";
                }
            }
            return ExprCode(expr, currentProc);
        }

        private static string ArgsCode(CallExpr call, ProcDecl currentProc)
        {
            var parts = new List<string>();
            foreach (Expr arg in call.Args)
                parts.Add(ExprCode(arg, currentProc));
            return string.Join(", ", parts);
        }

        private static string TargetCode(Expr target, ProcDecl currentProc)
        {
            var ident = target as IdentExpr;
            if (ident != null && currentProc != null && currentProc.IsFunction &&
                string.Equals(ident.Name, currentProc.Name, StringComparison.OrdinalIgnoreCase))
                return "Result";
            return ExprCode(target, currentProc);
        }

        // Flatten an identifier/member chain to dotted text
        // (System.Text.StringBuilder), or null when the target is
        // not a plain path (call/index result, generic type text
        // is an IdentExpr and flattens to itself).
        private static string FlattenPath(Expr expr)
        {
            var ident = expr as IdentExpr;
            if (ident != null) return ident.Name;
            var member = expr as MemberExpr;
            if (member != null)
            {
                string target = FlattenPath(member.Target);
                if (target != null) return target + "." + member.Name;
            }
            return null;
        }

        private static string RootIdentName(Expr expr)
        {
            var ident = expr as IdentExpr;
            if (ident != null) return ident.Name;
            var member = expr as MemberExpr;
            if (member != null) return RootIdentName(member.Target);
            return null;
        }

        private static bool IsDotNetCall(CallExpr call)
        {
            var member = call != null ? call.Callee as MemberExpr : null;
            if (member == null ||
                !string.Equals(member.Name, "Call",
                    StringComparison.OrdinalIgnoreCase))
                return false;
            var root = member.Target as IdentExpr;
            return root != null &&
                string.Equals(root.Name, "DotNet",
                    StringComparison.OrdinalIgnoreCase);
        }

        // 'System.Math.Max' style target: dot-separated
        // identifiers only. Anything else (spaces, operators,
        // generic brackets) is rejected so the escape hatch
        // cannot smuggle arbitrary C# into the output.
        private static bool IsDottedIdentPath(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            foreach (string segment in text.Split('.'))
            {
                if (segment.Length == 0) return false;
                if (!char.IsLetter(segment[0]) && segment[0] != '_')
                    return false;
                foreach (char c in segment)
                    if (!char.IsLetterOrDigit(c) && c != '_')
                        return false;
            }
            return true;
        }

        // DotNet.Call('System.Math.Max', a, b) -> the direct C#
        // call System.Math.Max(a, b). The first argument must be
        // a string literal naming the target; otherwise a TODO
        // comment plus null (statement context is handled in
        // CallStmtCode, where null; would not compile).
        private static string DotNetCallCode(
            CallExpr call, ProcDecl currentProc)
        {
            var target = call.Args.Count > 0
                ? call.Args[0] as LiteralExpr : null;
            if (target == null || !target.IsString ||
                !IsDottedIdentPath(target.Text))
                return "null /* TODO museDelphi: DotNet.Call " +
                    "needs a string literal target like " +
                    "'System.Math.Max' */";
            var parts = new List<string>();
            for (int i = 1; i < call.Args.Count; i++)
                parts.Add(ExprCode(call.Args[i], currentProc));
            return target.Text + "(" +
                string.Join(", ", parts) + ")";
        }

        private static bool IsValidDotNetCall(CallExpr call)
        {
            var target = call.Args.Count > 0
                ? call.Args[0] as LiteralExpr : null;
            return target != null && target.IsString &&
                IsDottedIdentPath(target.Text);
        }

        internal static string ExprCode(Expr expr, ProcDecl currentProc)
        {
            var lit = expr as LiteralExpr;
            if (lit != null)
            {
                if (lit.IsString) return Quote(lit.Text);
                if (lit.Text.StartsWith("$"))
                    return "0x" + lit.Text.Substring(1);
                return lit.Text;
            }
            var ident = expr as IdentExpr;
            if (ident != null)
            {
                if (currentProc != null && currentProc.IsFunction &&
                    string.Equals(ident.Name, currentProc.Name, StringComparison.OrdinalIgnoreCase))
                    return "Result";
                string enumType;
                if (_enumMembers.TryGetValue(ident.Name, out enumType))
                    return enumType + "." + ident.Name;
                if (!IsKnownName(ident.Name, currentProc, false))
                {
                    if (string.Equals(ident.Name, "Null",
                            StringComparison.OrdinalIgnoreCase))
                        return "MuseDelphi.Runtime.Variant.Null";
                    if (string.Equals(ident.Name, "Unassigned",
                            StringComparison.OrdinalIgnoreCase))
                        return "MuseDelphi.Runtime.Variant.Unassigned";
                }
                string qualified = QualifyWithName(ident.Name, currentProc);
                if (qualified.IndexOf('.') >= 0 &&
                    ParameterlessMethods.Contains(ident.Name))
                    return qualified + "()";
                // Parenthesis-less function call: s := GetLabel;
                // (free function, own-class method, or with member).
                // A local/parameter of the same name wins.
                if (!IsKnownName(ident.Name, currentProc, false) &&
                    (_procReturnTypes.ContainsKey(ident.Name) ||
                     IsOwnMethod(ident.Name) ||
                     IsWithMethod(ident.Name)))
                    return qualified + "()";
                return qualified;
            }
            var member = expr as MemberExpr;
            if (member != null)
            {
                // Parameterless constructor: TStringList.Create,
                // TList<string>.Create (generic type text rides
                // in the IdentExpr name), and dotted .NET types:
                // System.Text.StringBuilder.Create. A dotted path
                // whose root is a known variable is a member
                // access, not a type, so it is left alone.
                if (string.Equals(member.Name, "Create",
                        StringComparison.OrdinalIgnoreCase))
                {
                    string typePath = FlattenPath(member.Target);
                    string rootName = RootIdentName(member.Target);
                    bool rootIsVariable = rootName != null &&
                        !string.Equals(rootName, "System",
                            StringComparison.OrdinalIgnoreCase) &&
                        (IsKnownName(rootName, currentProc, false) ||
                         _unitVarTypes.ContainsKey(rootName));
                    bool typeLike = member.Target is IdentExpr ||
                        string.Equals(rootName, "System",
                            StringComparison.OrdinalIgnoreCase) ||
                        (_context != null && rootName != null &&
                         _context.FindClass(rootName) != null) ||
                        !IsKnownName(rootName ?? "", currentProc, true);
                    if (typePath != null && !rootIsVariable && typeLike)
                        return "new " + MapType(typePath) + "()";
                }
                string memberCode = ExprCode(member.Target, currentProc) +
                    "." + member.Name;
                // Hybrid static .NET access passes through as-is:
                // System.DateTime.Now must not gain () from the
                // parameterless-method table.
                bool isSystemPath = string.Equals(
                    RootIdentName(member.Target), "System",
                    StringComparison.OrdinalIgnoreCase);
                if (!isSystemPath &&
                    (ParameterlessMethods.Contains(member.Name) ||
                     IsKnownMethodCall(member, currentProc)))
                    memberCode += "()";
                return memberCode;
            }
            var call = expr as CallExpr;
            if (call != null)
            {
                // Hybrid escape hatch: DotNet.Call('System.Math.
                // Max', a, b) becomes the direct C# call.
                if (IsDotNetCall(call))
                    return DotNetCallCode(call, currentProc);
                var calleeIdent = call.Callee as IdentExpr;
                if (calleeIdent != null)
                {
                    string name = calleeIdent.Name.ToLowerInvariant();
                    if (name == "readln") return "Console.ReadLine()";
                    if (name == "assigned" && call.Args.Count == 1)
                        return "(" + ExprCode(call.Args[0], currentProc) + " != null)";
                    if (name == "length" && call.Args.Count == 1)
                        return "SysUtils.Length(" + ExprCode(call.Args[0], currentProc) + ")";
                    if ((name == "low" || name == "high") &&
                        call.Args.Count == 1)
                        return LowHighCode(name == "high",
                            call.Args[0], currentProc);
                    if ((name == "vartostr" || name == "varisnull" ||
                         name == "varisempty" || name == "varisclear") &&
                        call.Args.Count == 1)
                    {
                        string fn = name == "vartostr" ? "VarToStr"
                            : name == "varisnull" ? "VarIsNull"
                            : name == "varisempty" ? "VarIsEmpty"
                            : "VarIsClear";
                        return "SysUtils." + fn + "(" +
                            ExprCode(call.Args[0], currentProc) + ")";
                    }
                    if (name == "vartostrdef" && call.Args.Count == 2)
                        return "SysUtils.VarToStrDef(" +
                            ArgsCode(call, currentProc) + ")";
                    if (name == "supports" && call.Args.Count == 2)
                        return "(" + ExprCode(call.Args[0], currentProc) +
                            " is " + ExprCode(call.Args[1], currentProc) + ")";
                    if (name == "supports" && call.Args.Count == 3)
                        return "((" + TargetCode(call.Args[2], currentProc) +
                            " = " + ExprCode(call.Args[0], currentProc) +
                            " as " + ExprCode(call.Args[1], currentProc) +
                            ") != null)";
                    if (name == "ord" && call.Args.Count == 1)
                        return OrdinalCode(call.Args[0], currentProc);
                }
                var memberCallee = call.Callee as MemberExpr;
                if (memberCallee != null &&
                    string.Equals(memberCallee.Name, "Create", StringComparison.OrdinalIgnoreCase) &&
                    FlattenPath(memberCallee.Target) != null)
                {
                    // Delphi constructor pattern: TStringList.Create,
                    // TForm1.Create(nil), TList<string>.Create,
                    // System.Text.StringBuilder.Create(100). Owner
                    // arguments are dropped, but a string argument
                    // is an exception message: raise Exception.
                    // Create('msg'). For generic and dotted .NET
                    // types, non-nil arguments are constructor
                    // arguments and pass through (capacity etc.).
                    string typePath = FlattenPath(memberCallee.Target);
                    string rootName = RootIdentName(memberCallee.Target);
                    bool rootIsVariable = rootName != null &&
                        !string.Equals(rootName, "System",
                            StringComparison.OrdinalIgnoreCase) &&
                        (IsKnownName(rootName, currentProc, false) ||
                         _unitVarTypes.ContainsKey(rootName));
                    if (!rootIsVariable)
                    {
                        string typeCode = MapType(typePath);
                        var message = call.Args.Count == 1
                            ? call.Args[0] as LiteralExpr : null;
                        if (message != null && message.IsString)
                            return "new " + typeCode + "(" +
                                ExprCode(call.Args[0], currentProc) + ")";
                        bool hybridType =
                            typePath.IndexOf('<') >= 0 ||
                            typePath.IndexOf('.') >= 0;
                        bool nilOnly = call.Args.Count == 1 &&
                            call.Args[0] is LiteralExpr &&
                            ((LiteralExpr)call.Args[0]).Text == "null";
                        if (hybridType && call.Args.Count > 0 &&
                            !nilOnly)
                            return "new " + typeCode + "(" +
                                ArgsCode(call, currentProc) + ")";
                        return "new " + typeCode + "()";
                    }
                }
                // A parenthesis-less member (Items.Add) gets "()"
                // appended by ExprCode; when it is actually called
                // with arguments, that empty pair must not remain
                // (Add()("a") instead of Add("a")).
                string calleeCode = ExprCode(call.Callee, currentProc);
                string calleeName = memberCallee != null
                    ? memberCallee.Name
                    : calleeIdent != null ? calleeIdent.Name : null;
                if (calleeName != null &&
                    ParameterlessMethods.Contains(calleeName) &&
                    calleeCode.EndsWith("()"))
                    calleeCode = calleeCode.Substring(
                        0, calleeCode.Length - 2);
                return calleeCode +
                    "(" + ArgsCode(call, currentProc) + ")";
            }
            var index = expr as IndexExpr;
            if (index != null)
            {
                // Static arrays keep Delphi bounds in the type;
                // the C# array is 0-based, so subtract the low
                // bound of each dimension at the index site.
                string targetType = ResolveAlias(
                    InferType(index.Target, currentProc));
                List<string[]> dims = IsStaticArrayType(targetType)
                    ? StaticArrayDims(targetType) : null;
                var parts = new List<string>();
                for (int i = 0; i < index.Args.Count; i++)
                {
                    string argCode = ExprCode(index.Args[i], currentProc);
                    if (dims != null && i < dims.Count)
                    {
                        int loValue;
                        bool loIsZero = TryBoundValue(dims[i][0],
                            out loValue) && loValue == 0;
                        if (!loIsZero)
                            argCode = "(" + argCode + " - (" +
                                BoundCode(dims[i][0]) + "))";
                    }
                    parts.Add(argCode);
                }
                return ExprCode(index.Target, currentProc) +
                    "[" + string.Join(", ", parts) + "]";
            }
            var setLit = expr as SetLiteralExpr;
            if (setLit != null)
                return SetLiteralCode(setLit, currentProc);
            var arrayLit = expr as ArrayLiteralExpr;
            if (arrayLit != null)
                return ArrayLiteralCode(arrayLit, null, currentProc);
            var unary = expr as UnaryExpr;
            if (unary != null)
            {
                string op = unary.Op == "not" ? "!" : unary.Op;
                return "(" + op + ExprCode(unary.Operand, currentProc) + ")";
            }
            var binary = expr as BinaryExpr;
            if (binary != null)
            {
                if (binary.Op == "in")
                    return "(" + ExprCode(binary.Right, currentProc) +
                        ".Contains(" +
                        OrdinalCode(binary.Left, currentProc) + "))";
                if (binary.Op == "as")
                    return "((" + ExprCode(binary.Right, currentProc) +
                        ")(" + ExprCode(binary.Left, currentProc) + "))";
                string op;
                switch (binary.Op)
                {
                    case "=": op = "=="; break;
                    case "<>": op = "!="; break;
                    case "div": op = "/"; break;
                    case "mod": op = "%"; break;
                    case "and": op = "&&"; break;
                    case "or": op = "||"; break;
                    case "xor": op = "^"; break;
                    case "is": op = "is"; break;
                    default: op = binary.Op; break;
                }
                return "(" + ExprCode(binary.Left, currentProc) + " " + op + " " +
                    ExprCode(binary.Right, currentProc) + ")";
            }
            return "null /* unsupported expression */";
        }

        private static bool IsKnownMethodCall(
            MemberExpr member, ProcDecl currentProc)
        {
            string targetType = InferType(member.Target, currentProc);
            if (targetType == null) return false;
            HashSet<string> methods;
            return _typeMethods.TryGetValue(
                    Lower(BaseTypeName(ResolveAlias(targetType))),
                    out methods) &&
                methods.Contains(member.Name);
        }

        private static bool IsOwnMethod(string name)
        {
            if (_currentClassName == null) return false;
            HashSet<string> methods;
            return _typeMethods.TryGetValue(
                    Lower(_currentClassName), out methods) &&
                methods.Contains(name);
        }

        private static bool IsWithMethod(string name)
        {
            for (int i = _withScopes.Count - 1; i >= 0; i--)
            {
                if (!_withScopes[i].Members.Contains(name)) continue;
                if (_withScopes[i].TypeName == null) return false;
                HashSet<string> methods;
                return _typeMethods.TryGetValue(
                        Lower(BaseTypeName(
                            ResolveAlias(_withScopes[i].TypeName))),
                        out methods) &&
                    methods.Contains(name);
            }
            return false;
        }

        // Ordinal value of a set element / Ord() argument as C#:
        // enum and char become (int) casts, a one-character string
        // literal becomes a char literal, True/False become 1/0.
        private static string OrdinalCode(Expr expr, ProcDecl currentProc)
        {
            var lit = expr as LiteralExpr;
            if (lit != null && lit.IsString && lit.Text.Length == 1)
                return "((int)" + CharLiteral(lit.Text[0]) + ")";
            if (lit != null && !lit.IsString &&
                (lit.Text == "true" || lit.Text == "false"))
                return lit.Text == "true" ? "1" : "0";
            return "((int)(" + ExprCode(expr, currentProc) + "))";
        }

        private static string SetLiteralCode(
            SetLiteralExpr setLit, ProcDecl currentProc)
        {
            if (setLit.Elements.Count == 0)
                return "new MuseDelphi.Runtime.TSet()";
            var singles = new List<string>();
            var ranges = new List<string>();
            foreach (SetElement element in setLit.Elements)
            {
                if (element.High == null)
                    singles.Add(OrdinalCode(element.Low, currentProc));
                else
                    ranges.Add("MuseDelphi.Runtime.TSet.Range(" +
                        OrdinalCode(element.Low, currentProc) + ", " +
                        OrdinalCode(element.High, currentProc) + ")");
            }
            var parts = new List<string>();
            if (singles.Count > 0)
                parts.Add("new MuseDelphi.Runtime.TSet(" +
                    string.Join(", ", singles) + ")");
            parts.AddRange(ranges);
            return "(" + string.Join(" + ", parts) + ")";
        }

        // Array constant literal. arrayType is the encoded array
        // type when known (typed const), otherwise null and the
        // element type is left to C# inference (new[] { ... }).
        private static string ArrayLiteralCode(
            ArrayLiteralExpr arrayLit, string arrayType,
            ProcDecl currentProc)
        {
            string resolved = ResolveAlias(arrayType);
            if (IsStaticArrayType(resolved) &&
                StaticArrayDims(resolved).Count > 1)
            {
                // Multi-dim: new int[,] { { 1, 2 }, { 3, 4 } }
                var rows = new List<string>();
                foreach (Expr element in arrayLit.Elements)
                {
                    var sub = element as ArrayLiteralExpr;
                    if (sub == null)
                    {
                        rows.Add(ExprCode(element, currentProc));
                        continue;
                    }
                    var cells = new List<string>();
                    foreach (Expr cell in sub.Elements)
                        cells.Add(ExprCode(cell, currentProc));
                    rows.Add("{ " + string.Join(", ", cells) + " }");
                }
                return "new " + MapType(resolved) + " { " +
                    string.Join(", ", rows) + " }";
            }
            string elemType = null;
            if (IsStaticArrayType(resolved))
                elemType = StaticArrayElem(resolved);
            else if (resolved != null && resolved.EndsWith("[]"))
                elemType = resolved.Substring(0, resolved.Length - 2);
            var parts = new List<string>();
            foreach (Expr element in arrayLit.Elements)
            {
                var sub = element as ArrayLiteralExpr;
                parts.Add(sub != null
                    ? ArrayLiteralCode(sub, elemType, currentProc)
                    : ExprCode(element, currentProc));
            }
            if (elemType == null)
                return "new[] { " + string.Join(", ", parts) + " }";
            return "new " + MapType(elemType) + "[] { " +
                string.Join(", ", parts) + " }";
        }

        private static string LowHighCode(
            bool high, Expr arg, ProcDecl currentProc)
        {
            string argType = ResolveAlias(InferType(arg, currentProc));
            if (IsStaticArrayType(argType))
            {
                List<string[]> dims = StaticArrayDims(argType);
                if (dims.Count > 0)
                    return BoundCode(dims[0][high ? 1 : 0]);
            }
            if (argType != null && argType.EndsWith("[]"))
                return high
                    ? "(SysUtils.Length(" +
                        ExprCode(arg, currentProc) + ") - 1)"
                    : "0";
            if (string.Equals(argType, "string",
                    StringComparison.OrdinalIgnoreCase))
                return high
                    ? "SysUtils.Length(" + ExprCode(arg, currentProc) + ")"
                    : "1";
            // Unknown type: assume a dynamic array.
            return high
                ? "(SysUtils.Length(" + ExprCode(arg, currentProc) +
                    ") - 1)"
                : "0";
        }

        internal static string Quote(string value)
        {
            var sb = new StringBuilder();
            sb.Append('"');
            foreach (char c in value ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }

        // Hybrid uses clause -> C# namespace. Returns the
        // namespace to emit as a using directive, "" for a known
        // Delphi (namespaced) unit that needs no using because the
        // compatibility runtime covers it, or null for a dotted
        // name we do not recognize (caller leaves a comment).
        // Plain Delphi unit names (SysUtils, Forms, ...) return "".
        private static string MapUsesNamespace(string usesName)
        {
            string name = usesName ?? "";
            int dot = name.IndexOf('.');
            if (dot < 0)
            {
                // uses System; is already in the generated header.
                return "";
            }
            string lower = name.ToLowerInvariant();
            // Delphi Generics.Collections is the .NET generic
            // collections namespace in hybrid code.
            if (lower == "generics.collections" ||
                lower == "generics.defaults" ||
                lower == "system.generics.collections" ||
                lower == "system.generics.defaults")
                return "System.Collections.Generic";
            if (lower.StartsWith("system."))
            {
                // Delphi XE namespaced RTL units that happen to
                // start with System. are not .NET namespaces
                // (System.Math is a Delphi unit here, not the
                // .NET class; write System.Math.Max in code).
                string rest = lower.Substring("system.".Length);
                switch (rest)
                {
                    case "sysutils":
                    case "classes":
                    case "types":
                    case "variants":
                    case "strutils":
                    case "dateutils":
                    case "character":
                    case "uitypes":
                    case "rtti":
                    case "typinfo":
                    case "syncobjs":
                    case "contnrs":
                    case "math":
                    case "ioutils":
                    case "netencoding":
                        return "";
                }
                return ProperNamespaceCase(name);
            }
            // Other Delphi namespaced units (Vcl.Forms,
            // Winapi.Windows, Data.DB, Xml.XMLDoc, ...): covered
            // by the compatibility runtime, no using needed.
            string root = lower.Substring(0, dot);
            switch (root)
            {
                case "vcl":
                case "winapi":
                case "fmx":
                case "data":
                case "datasnap":
                case "web":
                case "soap":
                case "xml":
                case "ibx":
                case "bde":
                    return "";
            }
            return null;
        }

        // C# namespaces are case-sensitive; Delphi uses is not.
        // Fix the casing of common System.* namespaces, keep the
        // rest as written (with a capital System root).
        private static string ProperNamespaceCase(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "system.collections.generic":
                    return "System.Collections.Generic";
                case "system.collections":
                    return "System.Collections";
                case "system.io": return "System.IO";
                case "system.text": return "System.Text";
                case "system.net": return "System.Net";
                case "system.net.http": return "System.Net.Http";
                case "system.threading": return "System.Threading";
                case "system.threading.tasks":
                    return "System.Threading.Tasks";
                case "system.linq": return "System.Linq";
                case "system.diagnostics":
                    return "System.Diagnostics";
                case "system.globalization":
                    return "System.Globalization";
                case "system.security.cryptography":
                    return "System.Security.Cryptography";
                case "system.xml": return "System.Xml";
                case "system.data": return "System.Data";
                case "system.drawing": return "System.Drawing";
                case "system.windows.forms":
                    return "System.Windows.Forms";
                case "system.reflection":
                    return "System.Reflection";
                case "system.runtime.interopservices":
                    return "System.Runtime.InteropServices";
                default:
                    return "System" + name.Substring(
                        name.IndexOf('.'));
            }
        }

        // Split "string, TList<Integer>, array[1..2] of string"
        // style generic argument text at top-level commas.
        private static List<string> SplitTypeArgs(string argsText)
        {
            var args = new List<string>();
            int depth = 0;
            int start = 0;
            for (int i = 0; i < argsText.Length; i++)
            {
                char c = argsText[i];
                if (c == '<' || c == '[' || c == '(') depth++;
                else if (c == '>' || c == ']' || c == ')') depth--;
                else if (c == ',' && depth == 0)
                {
                    args.Add(argsText.Substring(
                        start, i - start).Trim());
                    start = i + 1;
                }
            }
            string lastArg = argsText.Substring(start).Trim();
            if (lastArg.Length > 0) args.Add(lastArg);
            return args;
        }

        // Generic type arguments of an encoded type, or null when
        // the type is not generic (set/static-array encodings
        // excluded; they have their own helpers).
        private static List<string> GenericTypeArgs(string typeName)
        {
            if (string.IsNullOrEmpty(typeName) ||
                IsSetType(typeName) || IsStaticArrayType(typeName))
                return null;
            int lt = typeName.IndexOf('<');
            if (lt <= 0 || !typeName.EndsWith(">")) return null;
            return SplitTypeArgs(typeName.Substring(
                lt + 1, typeName.Length - lt - 2));
        }

        // Delphi Generics.Collections names and the plain .NET
        // names both map to the fully qualified .NET type, so
        // hybrid code works with or without the uses clause.
        private static string MapGenericBase(string baseName)
        {
            string last = baseName;
            int dot = baseName.LastIndexOf('.');
            if (dot >= 0) last = baseName.Substring(dot + 1);
            switch (last.ToLowerInvariant())
            {
                case "tlist":
                case "tobjectlist":
                case "list":
                    return "System.Collections.Generic.List";
                case "tdictionary":
                case "dictionary":
                    return "System.Collections.Generic.Dictionary";
                case "tqueue":
                case "queue":
                    return "System.Collections.Generic.Queue";
                case "tstack":
                case "stack":
                    return "System.Collections.Generic.Stack";
                case "thashset":
                case "hashset":
                    return "System.Collections.Generic.HashSet";
                default:
                    return baseName;
            }
        }

        private static bool IsGenericCollection(string typeName)
        {
            if (GenericTypeArgs(typeName) == null) return false;
            string mapped = MapGenericBase(
                typeName.Substring(0, typeName.IndexOf('<')));
            return mapped.StartsWith(
                "System.Collections.Generic.");
        }

        public static string MapType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "object";
            if (IsSetType(typeName))
                return "MuseDelphi.Runtime.TSet";
            if (IsStaticArrayType(typeName))
            {
                int dims = StaticArrayDims(typeName).Count;
                return MapType(StaticArrayElem(typeName)) + "[" +
                    new string(',', Math.Max(0, dims - 1)) + "]";
            }
            if (typeName.EndsWith("[]"))
                return MapType(typeName.Substring(0, typeName.Length - 2)) + "[]";
            // Hybrid generic type: TList<string>,
            // Dictionary<string, Integer>, nested generics.
            // Type arguments go through MapType recursively, so
            // Delphi names (Integer, string, TDateTime, ...)
            // convert inside the angle brackets too.
            List<string> genericArgs = GenericTypeArgs(typeName);
            if (genericArgs != null)
            {
                string baseName = typeName.Substring(
                    0, typeName.IndexOf('<'));
                var mappedArgs = new List<string>();
                foreach (string arg in genericArgs)
                    mappedArgs.Add(MapType(arg));
                return MapGenericBase(baseName) + "<" +
                    string.Join(", ", mappedArgs) + ">";
            }
            // Set/array aliases resolve to the underlying type;
            // simple aliases keep their name (using-alias emitted).
            // Generic and System.* aliases cannot be using-aliases
            // here, so they resolve to the target type as well.
            string aliasTarget;
            if (_aliasTargets.TryGetValue(BaseTypeName(typeName) ?? "",
                    out aliasTarget) &&
                (IsSetType(aliasTarget) ||
                 IsStaticArrayType(aliasTarget) ||
                 aliasTarget.EndsWith("[]") ||
                 aliasTarget.IndexOf('<') >= 0 ||
                 aliasTarget.StartsWith("System.",
                     StringComparison.OrdinalIgnoreCase)))
                return MapType(aliasTarget);
            string last = typeName;
            int dot = typeName.LastIndexOf('.');
            if (dot >= 0) last = typeName.Substring(dot + 1);
            // Third-party shim mapping (musedelphic.shims.json): a
            // source-less Delphi class becomes its C# shim type,
            // unless the project declares a class of the same name
            // (then the project's own class wins).
            if (_context != null &&
                _context.FindClass(last) == null)
            {
                ShimMapping shim = _context.Shims.Find(last);
                if (shim != null) return shim.CSharpType;
            }
            switch (last.ToLowerInvariant())
            {
                case "integer": return "int";
                case "int64": return "long";
                case "smallint": return "short";
                case "byte": return "byte";
                case "word": return "ushort";
                case "cardinal": return "uint";
                case "string":
                case "ansistring":
                case "shortstring": return "string";
                case "boolean": return "bool";
                case "double":
                case "real":
                case "extended": return "double";
                case "single": return "float";
                case "currency": return "decimal";
                case "char":
                case "ansichar": return "char";
                case "tobject": return "object";
                case "variant":
                case "olevariant": return "MuseDelphi.Runtime.Variant";
                case "tinterfacedobject":
                    return "MuseDelphi.Runtime.TInterfacedObject";
                case "iinterface":
                case "iunknown":
                    return "MuseDelphi.Runtime.IInterface";
                case "pointer": return "object";
                case "tdatetime": return "System.DateTime";
                case "exception": return "MuseDelphi.Runtime.Exception";
                case "econverterror": return "MuseDelphi.Runtime.EConvertError";
                case "eaccessviolation": return "MuseDelphi.Runtime.EAccessViolation";
                case "edivbyzero": return "MuseDelphi.Runtime.EDivByZero";
                default: return typeName;
            }
        }

        private static string MapAliasTarget(string typeName)
        {
            if (IsSetType(typeName) || IsStaticArrayType(typeName))
                return null;
            switch ((typeName ?? "").ToLowerInvariant())
            {
                case "integer": return "System.Int32";
                case "int64": return "System.Int64";
                case "string": return "System.String";
                case "boolean": return "System.Boolean";
                case "double":
                case "real": return "System.Double";
                case "char": return "System.Char";
                case "tobject": return "System.Object";
                case "object": return "System.Object";
                default:
                    // Only simple names can be alias targets in C# using.
                    if (typeName != null && typeName.IndexOf('.') < 0 &&
                        typeName.IndexOf('<') < 0 && typeName.IndexOf('[') < 0)
                        return typeName;
                    return null;
            }
        }
    }
}
