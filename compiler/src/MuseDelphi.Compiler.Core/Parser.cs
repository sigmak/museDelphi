using System;
using System.Collections.Generic;

namespace MuseDelphi.Compiler.Core
{
    public class ParseException : Exception
    {
        public ParseException(string message) : base(message) { }
    }

    /// <summary>
    /// Hand-written recursive descent parser for the Object Pascal subset
    /// described in compiler/README.md. No ANTLR dependency (see
    /// MuseDelphi-COMPILER-DESIGN.md).
    /// </summary>
    public class Parser
    {
        private readonly List<Token> _tokens;
        private int _pos;
        // Interface names declared so far in this unit, so that
        // class(IFoo) is not mistaken for a base class.
        private readonly HashSet<string> _interfaceNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public Parser(string source)
        {
            _tokens = Lexer.Tokenize(source);
        }

        private Token Peek
        {
            get { return _tokens[Math.Min(_pos, _tokens.Count - 1)]; }
        }

        private Token Next()
        {
            Token t = Peek;
            if (_pos < _tokens.Count - 1) _pos++;
            return t;
        }

        private bool IsKeyword(string kw) { return Peek.IsKeyword(kw); }

        private bool MatchKeyword(string kw)
        {
            if (!IsKeyword(kw)) return false;
            Next();
            return true;
        }

        private void ExpectKeyword(string kw)
        {
            if (!MatchKeyword(kw)) throw Error("expected '" + kw + "'");
        }

        private bool IsSymbol(string s)
        {
            return Peek.Kind == TokenKind.Symbol && Peek.Text == s;
        }

        private bool MatchSymbol(string s)
        {
            if (!IsSymbol(s)) return false;
            Next();
            return true;
        }

        private void ExpectSymbol(string s)
        {
            if (!MatchSymbol(s)) throw Error("expected '" + s + "'");
        }

        private string ExpectIdent()
        {
            if (Peek.Kind != TokenKind.Ident) throw Error("expected identifier");
            return Next().Text;
        }

        private ParseException Error(string message)
        {
            return new ParseException(message + " at " + Peek.Line + ":" + Peek.Column +
                " near '" + Peek.Text + "'");
        }

        public UnitNode ParseUnit()
        {
            var unit = new UnitNode();
            SkipDirectives(unit);
            if (MatchKeyword("program")) unit.IsProgram = true;
            else ExpectKeyword("unit");
            unit.Name = ExpectIdent();
            ExpectSymbol(";");
            SkipDirectives(unit);

            while (Peek.Kind != TokenKind.Eof)
            {
                SkipDirectives(unit);
                if (Peek.Kind == TokenKind.Eof) break;
                if (MatchKeyword("interface") || MatchKeyword("implementation"))
                {
                    continue;
                }
                if (IsKeyword("uses"))
                {
                    ParseUses(unit);
                    continue;
                }
                if (IsKeyword("var"))
                {
                    Next();
                    ParseVarSection(unit.Vars);
                    continue;
                }
                if (IsKeyword("const"))
                {
                    Next();
                    ParseConstSection(unit.Consts);
                    continue;
                }
                if (IsKeyword("type"))
                {
                    Next();
                    ParseTypeSection(unit);
                    continue;
                }
                if (IsKeyword("procedure") || IsKeyword("function") ||
                    IsKeyword("constructor") || IsKeyword("destructor"))
                {
                    unit.Procs.Add(ParseProc());
                    continue;
                }
                if (IsKeyword("begin"))
                {
                    Next();
                    unit.MainBody = ParseStmtList();
                    ExpectKeyword("end");
                    MatchSymbol(".");
                    break;
                }
                if (IsKeyword("end"))
                {
                    Next();
                    MatchSymbol(".");
                    break;
                }
                if (IsKeyword("initialization") || IsKeyword("finalization"))
                {
                    // Skeleton: treat initialization as main body.
                    Next();
                    unit.MainBody = ParseStmtList();
                    continue;
                }
                throw Error("unexpected token in unit");
            }
            return unit;
        }

        private void SkipDirectives(UnitNode unit)
        {
            while (Peek.Kind == TokenKind.Directive)
            {
                string text = Next().Text;
                if (text.IndexOf("APPTYPE", StringComparison.OrdinalIgnoreCase) >= 0 &&
                    text.IndexOf("CONSOLE", StringComparison.OrdinalIgnoreCase) >= 0)
                    unit.IsConsole = true;
                // {$R *.dfm} and friends are ignored in the skeleton.
            }
        }

        private void ParseUses(UnitNode unit)
        {
            ExpectKeyword("uses");
            while (true)
            {
                var entry = new UsesEntry();
                entry.Name = ExpectIdent();
                while (MatchSymbol("."))
                    entry.Name += "." + ExpectIdent();
                if (MatchKeyword("in"))
                {
                    if (Peek.Kind != TokenKind.StringLiteral)
                        throw Error("expected file path string in uses clause");
                    entry.Path = Next().Text;
                }
                unit.Uses.Add(entry);
                if (!MatchSymbol(",")) break;
            }
            ExpectSymbol(";");
        }

        private bool AtSectionEnd()
        {
            return Peek.Kind == TokenKind.Eof ||
                IsKeyword("var") || IsKeyword("const") || IsKeyword("type") ||
                IsKeyword("procedure") || IsKeyword("function") ||
                IsKeyword("constructor") || IsKeyword("destructor") ||
                IsKeyword("begin") || IsKeyword("end") ||
                IsKeyword("interface") || IsKeyword("implementation") ||
                IsKeyword("uses") || IsKeyword("initialization") ||
                IsKeyword("finalization");
        }

        private void ParseVarSection(List<VarDecl> vars)
        {
            while (!AtSectionEnd())
            {
                var decl = new VarDecl();
                decl.Names.Add(ExpectIdent());
                while (MatchSymbol(","))
                    decl.Names.Add(ExpectIdent());
                ExpectSymbol(":");
                decl.TypeName = ParseTypeName();
                if (MatchSymbol("="))
                    decl.Initializer = ParseExpr();
                ExpectSymbol(";");
                vars.Add(decl);
            }
        }

        private void ParseConstSection(List<ConstDecl> consts)
        {
            while (!AtSectionEnd())
            {
                var decl = new ConstDecl();
                decl.Name = ExpectIdent();
                if (MatchSymbol(":"))
                    decl.TypeName = ParseTypeName();
                ExpectSymbol("=");
                decl.Value = ParseExpr();
                ExpectSymbol(";");
                consts.Add(decl);
            }
        }

        // Type names are encoded as text for CodeGen:
        //   dynamic array   -> "Elem[]"
        //   static array    -> "arr[lo..hi;lo2..hi2]<Elem>"
        //   set             -> "set<Elem>"
        // Bounds keep their source text (number, $hex, 'c', const
        // name, optionally signed) so CodeGen can emit offsets.
        private string ParseTypeName()
        {
            if (MatchKeyword("set"))
            {
                ExpectKeyword("of");
                // set of 1..10 / set of 'a'..'z': subrange element.
                if (Peek.Kind == TokenKind.Number ||
                    Peek.Kind == TokenKind.StringLiteral ||
                    IsSymbol("-") || IsSymbol("+"))
                {
                    bool isChar = Peek.Kind == TokenKind.StringLiteral;
                    ParseOrdinalBound();
                    ExpectSymbol("..");
                    ParseOrdinalBound();
                    return isChar ? "set<Char>" : "set<Integer>";
                }
                return "set<" + ParseTypeName() + ">";
            }
            if (MatchKeyword("array"))
            {
                string bounds = null;
                if (MatchSymbol("["))
                {
                    var dims = new List<string>();
                    bool ok = true;
                    while (true)
                    {
                        string lo = ParseOrdinalBound();
                        if (lo == null || !MatchSymbol(".."))
                        {
                            // array[TDay] / array[Boolean]: ordinal
                            // type bounds are not supported yet; the
                            // type degrades to a dynamic array.
                            ok = false;
                            break;
                        }
                        string hi = ParseOrdinalBound();
                        if (hi == null) { ok = false; break; }
                        dims.Add(lo + ".." + hi);
                        if (!MatchSymbol(",")) break;
                    }
                    if (ok && MatchSymbol("]"))
                        bounds = string.Join(";", dims);
                    else
                    {
                        // Skip to the closing bracket.
                        int depth = 1;
                        while (depth > 0 && Peek.Kind != TokenKind.Eof)
                        {
                            if (IsSymbol("[")) depth++;
                            else if (IsSymbol("]")) depth--;
                            if (depth > 0) Next();
                        }
                        MatchSymbol("]");
                    }
                }
                ExpectKeyword("of");
                if (MatchKeyword("const"))
                    // array of const (open array): Variant elements.
                    // Passing a [..] literal is not supported yet.
                    return "Variant[]";
                string elem = ParseTypeName();
                return bounds == null
                    ? elem + "[]"
                    : "arr[" + bounds + "]<" + elem + ">";
            }
            if (MatchSymbol("^"))
                return "object"; // pointer types are not supported yet
            string name = ExpectIdent();
            while (MatchSymbol("."))
                name += "." + ExpectIdent();
            if (MatchSymbol("<"))
            {
                // Generic type arguments are kept as text; code generation
                // passes them through. Not part of Delphi 7 syntax.
                var args = new List<string>();
                args.Add(ParseTypeName());
                while (MatchSymbol(","))
                    args.Add(ParseTypeName());
                ExpectSymbol(">");
                name += "<" + string.Join(", ", args) + ">";
            }
            return name;
        }

        // One static-array/set bound: [-]number, $hex, 'c' or a
        // constant identifier. Returns source text, or null when the
        // next token cannot start a bound (nothing consumed then,
        // except a sign, which only precedes a number).
        private string ParseOrdinalBound()
        {
            string sign = "";
            if (IsSymbol("-") || IsSymbol("+"))
            {
                sign = Next().Text;
                if (Peek.Kind != TokenKind.Number) return null;
                return sign + Next().Text;
            }
            if (Peek.Kind == TokenKind.Number)
                return Next().Text;
            if (Peek.Kind == TokenKind.StringLiteral)
            {
                string text = Next().Text;
                return "'" + text.Replace("'", "''") + "'";
            }
            if (Peek.Kind == TokenKind.Ident)
                return Next().Text;
            return null;
        }

        private void ParseTypeSection(UnitNode unit)
        {
            while (!AtSectionEnd())
            {
                string name = ExpectIdent();
                ExpectSymbol("=");
                if (MatchKeyword("class"))
                {
                    var cls = new ClassDecl();
                    cls.Name = name;
                    if (MatchSymbol("("))
                    {
                        var ancestors = new List<string>();
                        ancestors.Add(ParseTypeName());
                        while (MatchSymbol(","))
                            ancestors.Add(ParseTypeName());
                        ExpectSymbol(")");
                        // class(TBase, IFoo, IBar) or class(IFoo):
                        // the first name is the base class unless it
                        // is a known interface (declared above, or
                        // the IName convention).
                        int first = 0;
                        if (!IsInterfaceName(ancestors[0]))
                        {
                            cls.BaseClass = ancestors[0];
                            first = 1;
                        }
                        for (int i = first; i < ancestors.Count; i++)
                            cls.Interfaces.Add(ancestors[i]);
                    }
                    if (MatchSymbol(";"))
                    {
                        // forward declaration
                        unit.Classes.Add(cls);
                        continue;
                    }
                    ParseClassMembers(cls);
                    ExpectKeyword("end");
                    ExpectSymbol(";");
                    unit.Classes.Add(cls);
                }
                else if (MatchKeyword("interface"))
                {
                    var iface = new InterfaceDecl { Name = name };
                    _interfaceNames.Add(name);
                    if (MatchSymbol("("))
                    {
                        iface.Bases.Add(ParseTypeName());
                        while (MatchSymbol(","))
                            iface.Bases.Add(ParseTypeName());
                        ExpectSymbol(")");
                    }
                    // GUID literal: ['{...}'] - parsed and skipped;
                    // interface identity is by C# type, not GUID.
                    if (MatchSymbol("["))
                    {
                        while (!IsSymbol("]") && Peek.Kind != TokenKind.Eof)
                            Next();
                        ExpectSymbol("]");
                    }
                    ParseInterfaceMembers(iface);
                    ExpectKeyword("end");
                    ExpectSymbol(";");
                    unit.Interfaces.Add(iface);
                }
                else if (IsKeyword("record") ||
                    (IsKeyword("packed") && PeekAheadIsRecord()))
                {
                    MatchKeyword("packed");
                    ExpectKeyword("record");
                    var rec = new RecordDecl { Name = name };
                    ParseRecordFields(rec);
                    ExpectKeyword("end");
                    ExpectSymbol(";");
                    unit.Records.Add(rec);
                }
                else if (IsKeyword("object"))
                {
                    // Old-style object types are not supported; skip.
                    SkipToMatchingEnd();
                    ExpectSymbol(";");
                    unit.Aliases.Add(new TypeAliasDecl { Name = name, TargetType = "object" });
                }
                else if (MatchSymbol("("))
                {
                    // Enumeration: TDay = (dMon, dTue = 5, dWed);
                    var enumDecl = new EnumDecl { Name = name };
                    while (!IsSymbol(")") && Peek.Kind != TokenKind.Eof)
                    {
                        var member = new EnumMemberDecl { Name = ExpectIdent() };
                        if (MatchSymbol("="))
                        {
                            string sign = MatchSymbol("-") ? "-" : "";
                            if (Peek.Kind != TokenKind.Number)
                                throw Error("expected ordinal value in enumeration");
                            member.Value = sign + Next().Text;
                        }
                        enumDecl.Members.Add(member);
                        if (!MatchSymbol(",")) break;
                    }
                    ExpectSymbol(")");
                    ExpectSymbol(";");
                    unit.Enums.Add(enumDecl);
                }
                else
                {
                    string target = ParseTypeName();
                    ExpectSymbol(";");
                    unit.Aliases.Add(new TypeAliasDecl { Name = name, TargetType = target });
                }
            }
        }

        private void SkipToMatchingEnd()
        {
            int depth = 0;
            while (Peek.Kind != TokenKind.Eof)
            {
                if (IsKeyword("record") || IsKeyword("object") ||
                    IsKeyword("class") || IsKeyword("begin") || IsKeyword("case"))
                    depth++;
                else if (IsKeyword("end"))
                {
                    depth--;
                    Next();
                    if (depth <= 0) return;
                    continue;
                }
                Next();
            }
        }

        private bool PeekAheadIsRecord()
        {
            int idx = System.Math.Min(_pos + 1, _tokens.Count - 1);
            return _tokens[idx].IsKeyword("record");
        }

        private bool IsInterfaceName(string typeName)
        {
            string baseName = typeName ?? "";
            int dot = baseName.LastIndexOf('.');
            if (dot >= 0) baseName = baseName.Substring(dot + 1);
            if (_interfaceNames.Contains(baseName)) return true;
            if (string.Equals(baseName, "IInterface",
                    StringComparison.OrdinalIgnoreCase) ||
                string.Equals(baseName, "IUnknown",
                    StringComparison.OrdinalIgnoreCase))
                return true;
            // Delphi convention: IFoo. TInterfacedObject starts
            // with T, so this does not misfire on base classes in
            // practice; a base class literally named I* would.
            return baseName.Length > 1 && baseName[0] == 'I' &&
                char.IsUpper(baseName[1]);
        }

        private void ParseInterfaceMembers(InterfaceDecl iface)
        {
            while (!IsKeyword("end") && Peek.Kind != TokenKind.Eof)
            {
                if (MatchKeyword("private") || MatchKeyword("protected") ||
                    MatchKeyword("public") || MatchKeyword("published") ||
                    MatchKeyword("strict"))
                    continue;
                if (IsKeyword("procedure") || IsKeyword("function"))
                {
                    iface.Methods.Add(ParseProcSignatureOnly());
                    continue;
                }
                if (MatchKeyword("property"))
                {
                    PropertyDecl prop = ParseProperty();
                    if (prop != null) iface.Properties.Add(prop);
                    continue;
                }
                throw Error("unexpected token in interface");
            }
        }

        private void ParseRecordFields(RecordDecl rec)
        {
            while (!IsKeyword("end") && Peek.Kind != TokenKind.Eof)
            {
                if (MatchKeyword("private") || MatchKeyword("protected") ||
                    MatchKeyword("public") || MatchKeyword("published") ||
                    MatchKeyword("strict"))
                    continue;
                if (IsKeyword("case"))
                {
                    // Variant part: not supported. Skip it; the 'end'
                    // that closes the record is left for the caller.
                    SkipVariantPart();
                    break;
                }
                if (IsKeyword("procedure") || IsKeyword("function") ||
                    IsKeyword("constructor") || IsKeyword("destructor"))
                {
                    // Record methods (Delphi 2006+) are not supported.
                    ParseProcSignatureOnly();
                    continue;
                }
                if (MatchKeyword("property"))
                {
                    while (!IsSymbol(";") && Peek.Kind != TokenKind.Eof) Next();
                    ExpectSymbol(";");
                    continue;
                }
                if (MatchKeyword("const"))
                {
                    // Record constants are not supported; skip one decl.
                    while (!IsSymbol(";") && Peek.Kind != TokenKind.Eof) Next();
                    ExpectSymbol(";");
                    continue;
                }
                var field = new FieldDecl();
                field.Names.Add(ExpectIdent());
                while (MatchSymbol(","))
                    field.Names.Add(ExpectIdent());
                ExpectSymbol(":");
                if (IsKeyword("record"))
                {
                    // Nested anonymous record field: not supported.
                    SkipToMatchingEnd();
                    field.TypeName = "object";
                }
                else
                {
                    field.TypeName = ParseTypeName();
                }
                ExpectSymbol(";");
                rec.Fields.Add(field);
            }
        }

        private void SkipVariantPart()
        {
            // case Tag: T of 0: (A: Integer); 1: (B: string); <end>
            // Skip up to (not past) the record-closing 'end'.
            int depth = 0;
            while (Peek.Kind != TokenKind.Eof)
            {
                if (IsKeyword("record") || IsKeyword("object") ||
                    IsKeyword("class") || IsKeyword("begin"))
                    depth++;
                else if (IsKeyword("end"))
                {
                    if (depth == 0) return;
                    depth--;
                }
                Next();
            }
        }

        private PropertyDecl ParseProperty()
        {
            // 'property' already consumed by the caller.
            var prop = new PropertyDecl { Name = ExpectIdent() };
            if (MatchSymbol("["))
            {
                // Indexed property: parse and mark; code generation
                // emits only a comment (not supported yet).
                prop.IsIndexed = true;
                int depth = 1;
                while (depth > 0 && Peek.Kind != TokenKind.Eof)
                {
                    if (IsSymbol("[")) depth++;
                    else if (IsSymbol("]")) depth--;
                    Next();
                }
            }
            if (!MatchSymbol(":"))
            {
                // Redeclaration to change visibility: property Caption;
                while (!IsSymbol(";") && Peek.Kind != TokenKind.Eof) Next();
                ExpectSymbol(";");
                return null;
            }
            prop.TypeName = ParseTypeName();
            while (!IsSymbol(";") && Peek.Kind != TokenKind.Eof)
            {
                if (MatchKeyword("read"))
                    prop.ReadName = ExpectIdent();
                else if (MatchKeyword("write"))
                    prop.WriteName = ExpectIdent();
                else if (MatchKeyword("index") || MatchKeyword("stored") ||
                         MatchKeyword("default"))
                {
                    // index 0 / stored True / default 'x': skip the value.
                    if (!IsSymbol(";") && !IsKeyword("read") &&
                        !IsKeyword("write"))
                    {
                        if (IsSymbol("-") || IsSymbol("+")) Next();
                        if (Peek.Kind != TokenKind.Eof) Next();
                    }
                }
                else if (MatchKeyword("nodefault"))
                {
                    // no value follows
                }
                else
                {
                    Next(); // unknown specifier token: skip
                }
            }
            ExpectSymbol(";");
            return prop;
        }

        private void ParseClassMembers(ClassDecl cls)
        {
            while (!IsKeyword("end") && Peek.Kind != TokenKind.Eof)
            {
                if (MatchKeyword("private") || MatchKeyword("protected") ||
                    MatchKeyword("public") || MatchKeyword("published") ||
                    MatchKeyword("strict"))
                    continue;
                if (IsKeyword("procedure") || IsKeyword("function") ||
                    IsKeyword("constructor") || IsKeyword("destructor"))
                {
                    cls.Methods.Add(ParseProcSignatureOnly());
                    continue;
                }
                if (MatchKeyword("property"))
                {
                    PropertyDecl prop = ParseProperty();
                    if (prop != null) cls.Properties.Add(prop);
                    continue;
                }
                if (MatchKeyword("default"))
                {
                    // Default-property directive after an indexed
                    // property declaration; not supported yet.
                    ExpectSymbol(";");
                    continue;
                }
                if (MatchKeyword("class"))
                    continue; // class procedure/var: treated as instance member
                var field = new FieldDecl();
                field.Names.Add(ExpectIdent());
                while (MatchSymbol(","))
                    field.Names.Add(ExpectIdent());
                ExpectSymbol(":");
                field.TypeName = ParseTypeName();
                ExpectSymbol(";");
                cls.Fields.Add(field);
            }
        }

        private ProcDecl ParseProcSignatureOnly()
        {
            var proc = ParseProcHeader();
            ExpectSymbol(";");
            SkipProcDirectives();
            return proc;
        }

        private void SkipProcDirectives()
        {
            // override; virtual; abstract; overload; message WM_X; etc.
            while (Peek.Kind == TokenKind.Ident &&
                   (IsKeyword("override") || IsKeyword("virtual") ||
                    IsKeyword("abstract") || IsKeyword("overload") ||
                    IsKeyword("reintroduce") || IsKeyword("stdcall") ||
                    IsKeyword("cdecl") || IsKeyword("safecall") ||
                    IsKeyword("register") || IsKeyword("pascal") ||
                    IsKeyword("dynamic") || IsKeyword("message") ||
                    IsKeyword("forward") || IsKeyword("external")))
            {
                Next();
                // message/external may carry an argument before ';'
                while (!IsSymbol(";") && Peek.Kind != TokenKind.Eof &&
                       Peek.Kind != TokenKind.Ident)
                    Next();
                if (IsSymbol(";")) Next();
                else break;
            }
        }

        private ProcDecl ParseProcHeader()
        {
            var proc = new ProcDecl();
            if (MatchKeyword("function")) proc.IsFunction = true;
            else if (MatchKeyword("procedure")) proc.IsFunction = false;
            else if (MatchKeyword("constructor")) proc.IsFunction = false;
            else if (MatchKeyword("destructor")) proc.IsFunction = false;
            else throw Error("expected procedure/function");

            string first = ExpectIdent();
            if (MatchSymbol("."))
            {
                proc.OwnerClass = first;
                proc.Name = ExpectIdent();
            }
            else
            {
                proc.Name = first;
            }

            if (MatchSymbol("("))
            {
                if (!IsSymbol(")"))
                {
                    while (true)
                    {
                        var param = new ParamDecl();
                        if (MatchKeyword("var") || MatchKeyword("out"))
                            param.ByRef = true;
                        else
                            MatchKeyword("const");
                        param.Names.Add(ExpectIdent());
                        while (MatchSymbol(","))
                            param.Names.Add(ExpectIdent());
                        ExpectSymbol(":");
                        param.TypeName = ParseTypeName();
                        if (MatchSymbol("="))
                            param.DefaultValue = ParseExpr();
                        proc.Params.Add(param);
                        if (!MatchSymbol(";")) break;
                    }
                }
                ExpectSymbol(")");
            }

            if (proc.IsFunction)
            {
                ExpectSymbol(":");
                proc.ReturnType = ParseTypeName();
            }
            return proc;
        }

        private ProcDecl ParseProc()
        {
            var proc = ParseProcHeader();
            ExpectSymbol(";");
            SkipProcDirectives();

            // Local declarations, then body. Without a body this is a
            // declaration (interface section or forward).
            while (IsKeyword("var") || IsKeyword("const"))
            {
                if (MatchKeyword("var")) ParseVarSection(proc.LocalVars);
                else { Next(); ParseConstSection(proc.LocalConsts); }
            }
            if (IsKeyword("begin"))
            {
                Next();
                proc.Body = ParseStmtList();
                ExpectKeyword("end");
                ExpectSymbol(";");
            }
            return proc;
        }

        // ---- Statements ----

        private List<Stmt> ParseStmtList()
        {
            var list = new List<Stmt>();
            while (!IsKeyword("end") && !IsKeyword("until") &&
                   !IsKeyword("else") && !IsKeyword("except") &&
                   !IsKeyword("finally") && Peek.Kind != TokenKind.Eof)
            {
                if (MatchSymbol(";")) continue;
                list.Add(ParseStmt());
                MatchSymbol(";");
            }
            return list;
        }

        private Stmt ParseStmt()
        {
            if (MatchKeyword("begin"))
            {
                var block = new BlockStmt();
                block.Statements = ParseStmtList();
                ExpectKeyword("end");
                return block;
            }
            if (MatchKeyword("if"))
            {
                var stmt = new IfStmt();
                stmt.Condition = ParseExpr();
                ExpectKeyword("then");
                stmt.ThenBranch = ParseStmt();
                if (MatchKeyword("else"))
                    stmt.ElseBranch = ParseStmt();
                return stmt;
            }
            if (MatchKeyword("while"))
            {
                var stmt = new WhileStmt();
                stmt.Condition = ParseExpr();
                ExpectKeyword("do");
                stmt.Body = ParseStmt();
                return stmt;
            }
            if (MatchKeyword("for"))
            {
                var stmt = new ForStmt();
                stmt.Variable = ExpectIdent();
                ExpectSymbol(":=");
                stmt.From = ParseExpr();
                if (MatchKeyword("downto")) stmt.DownTo = true;
                else ExpectKeyword("to");
                stmt.To = ParseExpr();
                ExpectKeyword("do");
                stmt.Body = ParseStmt();
                return stmt;
            }
            if (MatchKeyword("repeat"))
            {
                var stmt = new RepeatStmt();
                stmt.Body = ParseStmtList();
                ExpectKeyword("until");
                stmt.Condition = ParseExpr();
                return stmt;
            }
            if (MatchKeyword("try"))
                return ParseTryStmt();
            if (MatchKeyword("case"))
                return ParseCaseStmt();
            if (MatchKeyword("raise"))
            {
                var raise = new RaiseStmt();
                // raise; rethrows; anything else is the exception expr.
                if (!IsSymbol(";") && !IsKeyword("end") &&
                    !IsKeyword("else") && !IsKeyword("except") &&
                    !IsKeyword("finally") && !IsKeyword("until"))
                    raise.Value = ParseExpr();
                return raise;
            }
            if (MatchKeyword("with"))
            {
                var withStmt = new WithStmt();
                withStmt.Targets.Add(ParseExpr());
                while (MatchSymbol(","))
                    withStmt.Targets.Add(ParseExpr());
                ExpectKeyword("do");
                withStmt.Body = ParseStmt();
                return withStmt;
            }

            Expr expr = ParseExpr();
            if (MatchSymbol(":="))
            {
                var assign = new AssignStmt();
                assign.Target = expr;
                assign.Value = ParseExpr();
                return assign;
            }
            return new CallStmt { Call = expr };
        }

        private TryStmt ParseTryStmt()
        {
            var stmt = new TryStmt();
            stmt.Body = ParseStmtList();
            if (MatchKeyword("finally"))
            {
                stmt.FinallyBody = ParseStmtList();
                ExpectKeyword("end");
                return stmt;
            }
            ExpectKeyword("except");
            if (IsKeyword("on"))
            {
                while (MatchKeyword("on"))
                {
                    var handler = new ExceptHandler();
                    string first = ExpectIdent();
                    if (MatchSymbol(":"))
                    {
                        handler.VarName = first;
                        handler.TypeName = ParseTypeName();
                    }
                    else
                    {
                        handler.TypeName = first;
                        while (MatchSymbol("."))
                            handler.TypeName += "." + ExpectIdent();
                    }
                    ExpectKeyword("do");
                    handler.Body = ParseStmt();
                    stmt.Handlers.Add(handler);
                    MatchSymbol(";");
                }
                if (MatchKeyword("else"))
                    stmt.ElseBody = ParseStmtList();
            }
            else
            {
                // Plain except body: catch-all.
                stmt.ElseBody = ParseStmtList();
            }
            ExpectKeyword("end");
            return stmt;
        }

        private CaseStmt ParseCaseStmt()
        {
            var stmt = new CaseStmt();
            stmt.Selector = ParseExpr();
            ExpectKeyword("of");
            while (!IsKeyword("end") && !IsKeyword("else") &&
                   Peek.Kind != TokenKind.Eof)
            {
                if (MatchSymbol(";")) continue;
                var branch = new CaseBranch();
                branch.Labels.Add(ParseCaseLabel());
                while (MatchSymbol(","))
                    branch.Labels.Add(ParseCaseLabel());
                ExpectSymbol(":");
                branch.Body = IsSymbol(";")
                    ? (Stmt)new BlockStmt()
                    : ParseStmt();
                stmt.Branches.Add(branch);
                MatchSymbol(";");
            }
            if (MatchKeyword("else"))
                stmt.ElseBody = ParseStmtList();
            ExpectKeyword("end");
            return stmt;
        }

        private CaseLabel ParseCaseLabel()
        {
            var label = new CaseLabel { Low = ParseUnary() };
            if (MatchSymbol(".."))
                label.High = ParseUnary();
            return label;
        }

        // ---- Expressions ----

        public Expr ParseExpr()
        {
            return ParseOr();
        }

        private Expr ParseOr()
        {
            Expr left = ParseAnd();
            while (IsKeyword("or") || IsKeyword("xor"))
            {
                string op = Next().Text.ToLowerInvariant();
                left = new BinaryExpr { Op = op, Left = left, Right = ParseAnd() };
            }
            return left;
        }

        private Expr ParseAnd()
        {
            Expr left = ParseComparison();
            while (IsKeyword("and"))
            {
                Next();
                left = new BinaryExpr { Op = "and", Left = left, Right = ParseComparison() };
            }
            return left;
        }

        private Expr ParseComparison()
        {
            Expr left = ParseAdditive();
            while (true)
            {
                string op = null;
                if (IsSymbol("=") || IsSymbol("<>") || IsSymbol("<") ||
                    IsSymbol(">") || IsSymbol("<=") || IsSymbol(">="))
                    op = Next().Text;
                else if (IsKeyword("is"))
                {
                    Next();
                    op = "is";
                }
                else if (IsKeyword("in"))
                {
                    Next();
                    op = "in";
                }
                else if (IsKeyword("as"))
                {
                    Next();
                    op = "as";
                }
                else break;
                left = new BinaryExpr { Op = op, Left = left, Right = ParseAdditive() };
            }
            return left;
        }

        private Expr ParseAdditive()
        {
            Expr left = ParseMultiplicative();
            while (IsSymbol("+") || IsSymbol("-"))
            {
                string op = Next().Text;
                left = new BinaryExpr { Op = op, Left = left, Right = ParseMultiplicative() };
            }
            return left;
        }

        private Expr ParseMultiplicative()
        {
            Expr left = ParseUnary();
            while (true)
            {
                string op = null;
                if (IsSymbol("*") || IsSymbol("/")) op = Next().Text;
                else if (IsKeyword("div")) { Next(); op = "div"; }
                else if (IsKeyword("mod")) { Next(); op = "mod"; }
                else break;
                left = new BinaryExpr { Op = op, Left = left, Right = ParseUnary() };
            }
            return left;
        }

        private Expr ParseUnary()
        {
            if (IsSymbol("-") || IsSymbol("+"))
            {
                string op = Next().Text;
                return new UnaryExpr { Op = op, Operand = ParseUnary() };
            }
            if (MatchKeyword("not"))
                return new UnaryExpr { Op = "not", Operand = ParseUnary() };
            if (MatchSymbol("@"))
                return ParseUnary(); // address-of: passed through in skeleton
            return ParsePostfix();
        }

        private Expr ParsePostfix()
        {
            Expr expr = ParsePrimary();
            while (true)
            {
                if (MatchSymbol("."))
                {
                    string name = ExpectIdent();
                    expr = new MemberExpr { Target = expr, Name = name };
                }
                else if (MatchSymbol("("))
                {
                    var call = new CallExpr { Callee = expr };
                    if (!IsSymbol(")"))
                    {
                        call.Args.Add(ParseExpr());
                        while (MatchSymbol(","))
                            call.Args.Add(ParseExpr());
                    }
                    ExpectSymbol(")");
                    expr = call;
                }
                else if (MatchSymbol("["))
                {
                    var index = new IndexExpr { Target = expr };
                    index.Args.Add(ParseExpr());
                    while (MatchSymbol(","))
                        index.Args.Add(ParseExpr());
                    ExpectSymbol("]");
                    expr = index;
                }
                else if (MatchSymbol("^"))
                {
                    // pointer dereference: passed through in skeleton
                }
                else if (IsSymbol("<"))
                {
                    // Hybrid generic type expression:
                    // TList<string>.Create, Dictionary<string,
                    // Integer>.Create, TFoo<Integer>.Bar(...).
                    // Speculative: only when <type, ...> is
                    // immediately followed by '.' is it a generic
                    // type; otherwise
                    // restore and let ParseComparison see the '<'
                    // (a < b, a < b > c, Foo(a < b, c) stay
                    // comparisons). The type text is carried in an
                    // IdentExpr name for CodeGen.MapType.
                    int save = _pos;
                    string typeText = TryParseGenericTypeText(expr);
                    if (typeText == null)
                    {
                        _pos = save;
                        break;
                    }
                    expr = new IdentExpr { Name = typeText };
                }
                else break;
            }
            return expr;
        }

        // Flatten an identifier/member chain (System.Text.
        // StringBuilder) to its dotted text, or null when the
        // expression is not a plain type path.
        private static string TypePathText(Expr expr)
        {
            var ident = expr as IdentExpr;
            if (ident != null) return ident.Name;
            var member = expr as MemberExpr;
            if (member != null)
            {
                string target = TypePathText(member.Target);
                if (target != null) return target + "." + member.Name;
            }
            return null;
        }

        // At '<': parse <type, ...> and require '.' right
        // after '>'. ('(' is not accepted: Foo(a < b, c > (d))
        // is two comparisons, not a generic cast.)
        // Returns "Base<Arg, Arg>" text, or null (the
        // caller restores the position) when this is really a
        // comparison. Type arguments use ParseTypeName, so nested
        // generics (TList<TList<Integer>>) work: the lexer emits
        // '>' '>' as two tokens.
        private string TryParseGenericTypeText(Expr expr)
        {
            string basePath = TypePathText(expr);
            if (basePath == null) return null;
            try
            {
                ExpectSymbol("<");
                var args = new List<string>();
                args.Add(ParseTypeName());
                while (MatchSymbol(","))
                    args.Add(ParseTypeName());
                ExpectSymbol(">");
                if (!IsSymbol("."))
                    return null;
                return basePath + "<" + string.Join(", ", args) + ">";
            }
            catch (ParseException)
            {
                return null;
            }
        }

        private Expr ParsePrimary()
        {
            Token t = Peek;
            if (t.Kind == TokenKind.Number)
            {
                Next();
                return new LiteralExpr { Text = t.Text, IsString = false };
            }
            if (t.Kind == TokenKind.StringLiteral)
            {
                Next();
                return new LiteralExpr { Text = t.Text, IsString = true };
            }
            if (MatchSymbol("["))
            {
                // Set literal: [dMon, dWed..dFri] or [].
                var setLit = new SetLiteralExpr();
                if (!IsSymbol("]"))
                {
                    while (true)
                    {
                        var element = new SetElement
                        {
                            Low = ParseExpr()
                        };
                        if (MatchSymbol(".."))
                            element.High = ParseExpr();
                        setLit.Elements.Add(element);
                        if (!MatchSymbol(",")) break;
                    }
                }
                ExpectSymbol("]");
                return setLit;
            }
            if (MatchSymbol("("))
            {
                Expr inner = ParseExpr();
                if (MatchSymbol(","))
                {
                    // Array constant: (10, 20, 30).
                    var arrayLit = new ArrayLiteralExpr();
                    arrayLit.Elements.Add(inner);
                    arrayLit.Elements.Add(ParseExpr());
                    while (MatchSymbol(","))
                        arrayLit.Elements.Add(ParseExpr());
                    ExpectSymbol(")");
                    return arrayLit;
                }
                ExpectSymbol(")");
                return inner;
            }
            if (t.Kind == TokenKind.Ident)
            {
                Next();
                if (string.Equals(t.Text, "True", StringComparison.OrdinalIgnoreCase))
                    return new LiteralExpr { Text = "true" };
                if (string.Equals(t.Text, "False", StringComparison.OrdinalIgnoreCase))
                    return new LiteralExpr { Text = "false" };
                if (string.Equals(t.Text, "nil", StringComparison.OrdinalIgnoreCase))
                    return new LiteralExpr { Text = "null" };
                if (string.Equals(t.Text, "Self", StringComparison.OrdinalIgnoreCase))
                    return new IdentExpr { Name = "this" };
                return new IdentExpr { Name = t.Text };
            }
            throw Error("expected expression");
        }
    }
}
