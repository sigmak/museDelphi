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
        private static string _currentClassName;
        private static int _withCounter;

        // Known parameterless methods of the compatibility types.
        // Delphi allows calling them without parentheses even in an
        // expression (s := Client.ReadLn), so ExprCode adds ().
        private static readonly HashSet<string> ParameterlessMethods =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "ReadLn", "ReadChar", "CheckMessages", "Execute",
                "ShowModal", "ExecSQL"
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
                "Result", "Self", "this", "True", "False", "nil"
            };

        public static string Generate(UnitNode unit, DfmNode dfm = null)
        {
            _enumMembers = new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);
            BuildNameMaps(unit);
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
            foreach (string control in new[] { "TForm", "TButton",
                    "TEdit", "TLabel", "TMemo", "TCheckBox", "TPanel",
                    "TGroupBox", "TRadioButton", "TComboBox", "TListBox",
                    "TImage", "TShape", "TBevel", "TStaticText",
                    "TProgressBar", "TTrackBar", "TUpDown",
                    "TDateTimePicker", "TPageControl", "TTabSheet" })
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
            foreach (UsesEntry entry in unit.Uses)
                if (entry.Path != null)
                    sb.AppendLine("using static " + entry.Name + ";");
            if (!unit.IsProgram)
                sb.AppendLine("using static " + unit.Name + ";");
            sb.AppendLine();

            foreach (TypeAliasDecl alias in unit.Aliases)
            {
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

            foreach (RecordDecl rec in unit.Records)
            {
                sb.AppendLine("public struct " + rec.Name);
                sb.AppendLine("{");
                bool hasStringField = false;
                foreach (FieldDecl field in rec.Fields)
                {
                    foreach (string name in field.Names)
                        sb.AppendLine("    public " + MapType(field.TypeName) +
                            " " + name + ";");
                    if (MapType(field.TypeName) == "string")
                        hasStringField = true;
                }
                if (hasStringField)
                {
                    // Delphi strings start as ''; C# struct fields would
                    // otherwise be null when created with new T().
                    sb.AppendLine("    public " + rec.Name + "()");
                    sb.AppendLine("    {");
                    foreach (FieldDecl field in rec.Fields)
                        if (MapType(field.TypeName) == "string")
                            foreach (string name in field.Names)
                                sb.AppendLine("        " + name + " = \"\";");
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
                    AddMember(cls.Name, method.Name,
                        method.IsFunction ? method.ReturnType : null);
            }
            // Implementation-only methods (no declaration seen) and
            // free procedures.
            foreach (ProcDecl proc in unit.Procs)
            {
                if (proc.OwnerClass != null)
                    AddMember(proc.OwnerClass, proc.Name,
                        proc.IsFunction ? proc.ReturnType : null);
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
            foreach (EnumDecl enumDecl in unit.Enums)
            {
                _knownGlobals.Add(enumDecl.Name);
                foreach (EnumMemberDecl member in enumDecl.Members)
                    _knownGlobals.Add(member.Name);
            }
            foreach (TypeAliasDecl alias in unit.Aliases)
                _knownGlobals.Add(alias.Name);
            foreach (VarDecl v in unit.Vars)
                foreach (string name in v.Names)
                {
                    _knownGlobals.Add(name);
                    _unitVarTypes[name] = v.TypeName;
                }
            foreach (ConstDecl c in unit.Consts)
                _knownGlobals.Add(c.Name);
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
                var targetIdent = member.Target as IdentExpr;
                if (targetIdent != null &&
                    string.Equals(member.Name, "Create",
                        StringComparison.OrdinalIgnoreCase))
                    return targetIdent.Name;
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
                string targetType = InferType(index.Target, currentProc);
                if (targetType != null && targetType.EndsWith("[]"))
                    return targetType.Substring(0, targetType.Length - 2);
                return null;
            }
            return null;
        }

        private static void GenerateClass(
            StringBuilder sb, ClassDecl cls, List<ProcDecl> impls, DfmNode dfm)
        {
            _currentClassName = cls.Name;
            string baseClass = cls.BaseClass == null ? null : MapType(cls.BaseClass);
            sb.Append("public class ").Append(cls.Name);
            if (baseClass != null) sb.Append(" : ").Append(baseClass);
            sb.AppendLine();
            sb.AppendLine("{");

            var dfmChildren = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (dfm != null)
                foreach (DfmNode child in dfm.Children)
                    dfmChildren.Add(child.Name);

            foreach (FieldDecl field in cls.Fields)
            {
                foreach (string name in field.Names)
                {
                    sb.Append("    public ").Append(MapType(field.TypeName))
                      .Append(' ').Append(name);
                    // Components present in the DFM are created by
                    // InitializeComponent; other object fields are created here.
                    if (!dfmChildren.Contains(name) &&
                        (NeedsNew(field.TypeName) ||
                         _recordTypes.Contains(BaseTypeName(field.TypeName) ?? "")))
                        sb.Append(" = new ").Append(MapType(field.TypeName)).Append("()");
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
                    GenerateProc(sb, impl, "    public ");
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
                    GenerateProc(sb, empty, "    public ");
                    emitted.Add(sig.Name);
                }
            }
            foreach (ProcDecl impl in impls)
                if (!emitted.Contains(impl.Name))
                    GenerateProc(sb, impl, "    public ");

            if (isDfmRoot)
            {
                var dfmMethodNames = new List<string>();
                foreach (ProcDecl sig in cls.Methods) dfmMethodNames.Add(sig.Name);
                foreach (ProcDecl impl in impls) dfmMethodNames.Add(impl.Name);
                sb.Append(WinFormsCodeGen.GenerateInitializeComponent(dfm, dfmMethodNames));
            }
            sb.AppendLine("}");
            _currentClassName = null;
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

        private static string Initializer(VarDecl v)
        {
            if (v.Initializer != null)
                return " = " + ExprCode(v.Initializer, null);
            if (NeedsNew(v.TypeName) ||
                _recordTypes.Contains(BaseTypeName(v.TypeName) ?? ""))
                return " = new " + MapType(v.TypeName) + "()";
            if (MapType(v.TypeName) == "string")
                return " = \"\"";
            return "";
        }

        private static string ConstLine(ConstDecl c, string prefix)
        {
            string type = c.TypeName != null ? MapType(c.TypeName) : InferConstType(c.Value);
            return prefix + type + " " + c.Name + " = " + ExprCode(c.Value, null) + ";";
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

        private static void GenerateProc(StringBuilder sb, ProcDecl proc, string prefix)
        {
            string returnType = proc.IsFunction ? MapType(proc.ReturnType) : "void";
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
            sb.AppendLine(prefix + returnType + " " + proc.Name +
                "(" + string.Join(", ", paramParts) + ")");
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
                sb.AppendLine(pad + TargetCode(assign.Target, currentProc) +
                    " = " + ExprCode(assign.Value, currentProc) + ";");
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
                string qualified = QualifyWithName(ident.Name, currentProc);
                if (qualified.IndexOf('.') >= 0 &&
                    ParameterlessMethods.Contains(ident.Name))
                    return qualified + "()";
                return qualified;
            }
            var member = expr as MemberExpr;
            if (member != null)
            {
                // Parameterless constructor: TStringList.Create
                var createTarget = member.Target as IdentExpr;
                if (createTarget != null &&
                    string.Equals(member.Name, "Create",
                        StringComparison.OrdinalIgnoreCase))
                    return "new " + MapType(createTarget.Name) + "()";
                string memberCode = ExprCode(member.Target, currentProc) +
                    "." + member.Name;
                if (ParameterlessMethods.Contains(member.Name))
                    memberCode += "()";
                return memberCode;
            }
            var call = expr as CallExpr;
            if (call != null)
            {
                var calleeIdent = call.Callee as IdentExpr;
                if (calleeIdent != null)
                {
                    string name = calleeIdent.Name.ToLowerInvariant();
                    if (name == "readln") return "Console.ReadLine()";
                    if (name == "assigned" && call.Args.Count == 1)
                        return "(" + ExprCode(call.Args[0], currentProc) + " != null)";
                    if (name == "length" && call.Args.Count == 1)
                        return "SysUtils.Length(" + ExprCode(call.Args[0], currentProc) + ")";
                    if (name == "ord" && call.Args.Count == 1)
                        return "((int)(" + ExprCode(call.Args[0], currentProc) + "))";
                }
                var memberCallee = call.Callee as MemberExpr;
                if (memberCallee != null &&
                    string.Equals(memberCallee.Name, "Create", StringComparison.OrdinalIgnoreCase) &&
                    memberCallee.Target is IdentExpr)
                {
                    // Delphi constructor pattern: TStringList.Create,
                    // TForm1.Create(nil). Owner arguments are dropped,
                    // but a string argument is an exception message:
                    // raise Exception.Create('msg').
                    string typeCode = MapType(
                        ((IdentExpr)memberCallee.Target).Name);
                    var message = call.Args.Count == 1
                        ? call.Args[0] as LiteralExpr : null;
                    if (message != null && message.IsString)
                        return "new " + typeCode + "(" +
                            ExprCode(call.Args[0], currentProc) + ")";
                    return "new " + typeCode + "()";
                }
                return ExprCode(call.Callee, currentProc) +
                    "(" + ArgsCode(call, currentProc) + ")";
            }
            var index = expr as IndexExpr;
            if (index != null)
            {
                var parts = new List<string>();
                foreach (Expr arg in index.Args)
                    parts.Add(ExprCode(arg, currentProc));
                return ExprCode(index.Target, currentProc) +
                    "[" + string.Join(", ", parts) + "]";
            }
            var unary = expr as UnaryExpr;
            if (unary != null)
            {
                string op = unary.Op == "not" ? "!" : unary.Op;
                return "(" + op + ExprCode(unary.Operand, currentProc) + ")";
            }
            var binary = expr as BinaryExpr;
            if (binary != null)
            {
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

        public static string MapType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return "object";
            if (typeName.EndsWith("[]"))
                return MapType(typeName.Substring(0, typeName.Length - 2)) + "[]";
            string last = typeName;
            int dot = typeName.LastIndexOf('.');
            if (dot >= 0) last = typeName.Substring(dot + 1);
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
                case "variant": return "object";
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
