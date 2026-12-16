using System;
using System.IO;
using MuseDelphi.Compiler.Core;
using MuseDelphi.Designer.Core;
using MuseDelphi.IDE.Core;
using MuseDelphi.Runtime;

namespace MuseDelphi.Conformance
{
    /// <summary>
    /// Conformance harness: transpiler fragments, DFM roundtrip,
    /// .dpr parsing, encoding, runtime and designer session checks.
    /// Prints pass/fail counts; exit code 0 only when all pass.
    /// </summary>
    internal static class Program
    {
        private static int _pass;
        private static int _fail;

        private static void Check(string name, bool condition)
        {
            if (condition)
            {
                _pass++;
                Console.WriteLine("PASS " + name);
            }
            else
            {
                _fail++;
                Console.WriteLine("FAIL " + name);
            }
        }

        private static string Transpile(string source, DfmNode dfm = null)
        {
            return CodeGen.Generate(new Parser(source).ParseUnit(), dfm);
        }

        private static int Main()
        {
            // Console program: WriteLn, for, function, Result
            string hello = Transpile(
                "program Hello;\n" +
                "{$APPTYPE CONSOLE}\n" +
                "uses SysUtils;\n" +
                "var i: Integer;\n" +
                "function Square(x: Integer): Integer;\n" +
                "begin Result := x * x; end;\n" +
                "begin\n" +
                "  WriteLn('Hello');\n" +
                "  for i := 1 to 5 do WriteLn(IntToStr(Square(i)));\n" +
                "end.\n");
            Check("hello: Main generated", hello.Contains("public static void Main()"));
            Check("hello: STAThread", hello.Contains("[STAThread]"));
            Check("hello: WriteLn", hello.Contains("Console.WriteLine(\"Hello\")"));
            Check("hello: for loop", hello.Contains("for (i = 1; i <= 5; i++)"));
            Check("hello: Result", hello.Contains("return Result;"));

            // Statements and operators
            string stmts = Transpile(
                "program T;\n" +
                "var x: Integer; s: string;\n" +
                "begin\n" +
                "  x := 0;\n" +
                "  while x < 10 do Inc(x);\n" +
                "  if (x = 10) and not False then s := 'ten' else s := 'other';\n" +
                "  repeat Dec(x); until x = 0;\n" +
                "  WriteLn(s + IntToStr(x div 2) + IntToStr(x mod 2));\n" +
                "end.\n");
            Check("stmts: while", stmts.Contains("while ((x < 10))"));
            Check("stmts: Inc", stmts.Contains("x++;"));
            Check("stmts: and/not", stmts.Contains("&&") && stmts.Contains("(!false)"));
            Check("stmts: repeat", stmts.Contains("do") && stmts.Contains("while (!((x == 0)))"));
            Check("stmts: div/mod", stmts.Contains("(x / 2)") && stmts.Contains("(x % 2)"));

            // TStringList.Create / Free pattern
            string list = Transpile(
                "program T;\n" +
                "var list: TStringList;\n" +
                "begin\n" +
                "  list := TStringList.Create;\n" +
                "  list.Add('a');\n" +
                "  WriteLn(list[0]);\n" +
                "  list.Free;\n" +
                "end.\n");
            Check("list: Create -> new", list.Contains("new TStringList()"));
            Check("list: index", list.Contains("list[0]"));

            // Form unit + DFM -> InitializeComponent + event wiring
            string dfmText =
                "object Form1: TForm1\r\n" +
                "  Left = 100\r\n" +
                "  Top = 100\r\n" +
                "  Width = 320\r\n" +
                "  Height = 200\r\n" +
                "  Caption = 'Calc'\r\n" +
                "  object Button1: TButton\r\n" +
                "    Left = 16\r\n" +
                "    Top = 16\r\n" +
                "    Width = 75\r\n" +
                "    Height = 25\r\n" +
                "    Caption = 'Add'\r\n" +
                "    OnClick = Button1Click\r\n" +
                "  end\r\n" +
                "end\r\n";
            DfmNode dfm = DfmModel.Parse(dfmText);
            Check("dfm: root", dfm.Name == "Form1" && dfm.ClassName == "TForm1");
            Check("dfm: child", dfm.Children.Count == 1 &&
                dfm.Children[0].GetProperty("Caption") == "'Add'");
            Check("dfm: roundtrip", DfmModel.Serialize(dfm) == dfmText);
            Check("dfm: serialize stable",
                DfmModel.Serialize(DfmModel.Parse(DfmModel.Serialize(dfm))) == dfmText);

            string form = Transpile(
                "unit Unit1;\n" +
                "interface\n" +
                "uses SysUtils, Forms, StdCtrls;\n" +
                "type\n" +
                "  TForm1 = class(TForm)\n" +
                "    Button1: TButton;\n" +
                "    procedure Button1Click(Sender: TObject);\n" +
                "  end;\n" +
                "var Form1: TForm1;\n" +
                "implementation\n" +
                "{$R *.dfm}\n" +
                "procedure TForm1.Button1Click(Sender: TObject);\n" +
                "begin\n" +
                "  Button1.Caption := 'Clicked';\n" +
                "end;\n" +
                "end.\n", dfm);
            Check("form: class", form.Contains("public class TForm1 : TForm"));
            Check("form: InitializeComponent", form.Contains("InitializeComponent()"));
            Check("form: create button", form.Contains("this.Button1 = new TButton();"));
            Check("form: caption", form.Contains("this.Caption = \"Calc\";"));
            Check("form: event wiring",
                form.Contains("this.Button1.OnClick = Button1Click;"));
            Check("form: handler body", form.Contains("Button1.Caption = \"Clicked\";"));

            // .dpr parsing with form comment
            DprModel dpr = DprModel.Parse(
                "program Calculator;\n" +
                "uses\n" +
                "  Forms,\n" +
                "  Unit1 in 'Unit1.pas' {Form1};\n" +
                "{$R *.res}\n" +
                "begin\n" +
                "  Application.Initialize;\n" +
                "  Application.CreateForm(TForm1, Form1);\n" +
                "  Application.Run;\n" +
                "end.\n");
            Check("dpr: name", dpr.Name == "Calculator");
            Check("dpr: unit path", dpr.Units.Count == 2 &&
                dpr.Units[1].Path == "Unit1.pas");
            Check("dpr: form name", dpr.Units[1].FormName == "Form1");
            Check("dpr: not console", !dpr.IsConsole);

            string app = Transpile(
                "program Calculator;\n" +
                "uses Forms, Unit1 in 'Unit1.pas' {Form1};\n" +
                "begin\n" +
                "  Application.Initialize;\n" +
                "  Application.CreateForm(TForm1, Form1);\n" +
                "  Application.Run;\n" +
                "end.\n");
            Check("app: CreateForm",
                app.Contains("Application.CreateForm<TForm1>(out Form1);"));
            Check("app: Initialize/Run calls",
                app.Contains("Application.Initialize();") &&
                app.Contains("Application.Run();"));
            Check("app: using static unit", app.Contains("using static Unit1;"));

            // try/except with on-handler, else, raise
            string tryExcept = Transpile(
                "program T;\n" +
                "var x: Integer;\n" +
                "begin\n" +
                "  try\n" +
                "    x := StrToInt('abc');\n" +
                "  except\n" +
                "    on E: EConvertError do WriteLn(E.Message);\n" +
                "  else\n" +
                "    raise;\n" +
                "  end;\n" +
                "end.\n");
            Check("try: except on handler",
                tryExcept.Contains("catch (MuseDelphi.Runtime.EConvertError E)"));
            Check("try: handler body", tryExcept.Contains("Console.WriteLine(E.Message);"));
            Check("try: except else catch-all",
                tryExcept.Contains("catch (System.Exception)"));
            Check("raise: rethrow", tryExcept.Contains("throw;"));

            // try/finally and raise with message
            string tryFinally = Transpile(
                "program T;\n" +
                "begin\n" +
                "  try\n" +
                "    raise Exception.Create('boom');\n" +
                "  finally\n" +
                "    WriteLn('done');\n" +
                "  end;\n" +
                "end.\n");
            Check("try: finally", tryFinally.Contains("finally"));
            Check("raise: Exception.Create message",
                tryFinally.Contains(
                    "throw new MuseDelphi.Runtime.Exception(\"boom\");"));

            // Plain except body is a catch-all
            string tryPlain = Transpile(
                "program T;\n" +
                "begin\n" +
                "  try WriteLn('x');\n" +
                "  except WriteLn('failed');\n" +
                "  end;\n" +
                "end.\n");
            Check("try: plain except catch-all",
                tryPlain.Contains("catch (System.Exception)") &&
                tryPlain.Contains("Console.WriteLine(\"failed\");"));

            // case with comma labels, range, else
            string caseStmt = Transpile(
                "program T;\n" +
                "var x: Integer; s: string;\n" +
                "begin\n" +
                "  case x of\n" +
                "    0: s := 'zero';\n" +
                "    1, 2: s := 'small';\n" +
                "    3..5: s := 'mid';\n" +
                "  else\n" +
                "    s := 'big';\n" +
                "  end;\n" +
                "end.\n");
            Check("case: switch", caseStmt.Contains("switch (x)"));
            Check("case: comma labels",
                caseStmt.Contains("case 1:") && caseStmt.Contains("case 2:"));
            Check("case: range expanded",
                caseStmt.Contains("case 3:") && caseStmt.Contains("case 4:") &&
                caseStmt.Contains("case 5:"));
            Check("case: else default", caseStmt.Contains("default:"));

            // Enumeration type, member qualification, Ord, case range
            string enumCode = Transpile(
                "program T;\n" +
                "type\n" +
                "  TDay = (dMon, dTue, dWed, dThu, dFri);\n" +
                "var day: TDay; n: Integer;\n" +
                "begin\n" +
                "  day := dWed;\n" +
                "  if day = dWed then n := Ord(day);\n" +
                "  case day of\n" +
                "    dMon..dFri: WriteLn('weekday');\n" +
                "  end;\n" +
                "end.\n");
            Check("enum: declaration",
                enumCode.Contains("public enum TDay") &&
                enumCode.Contains("dMon,"));
            Check("enum: member qualified",
                enumCode.Contains("day = TDay.dWed;") &&
                enumCode.Contains("(day == TDay.dWed)"));
            Check("enum: Ord cast",
                enumCode.Contains("n = ((int)(day));"));
            Check("enum: case range when-pattern",
                enumCode.Contains("when _case0_0 >= TDay.dMon && " +
                    "_case0_0 <= TDay.dFri"));

            // User-defined exception subclass: Create('msg') and Create
            // both need a matching generated constructor.
            string excCode = Transpile(
                "program T;\n" +
                "type\n" +
                "  EMyError = class(Exception);\n" +
                "begin\n" +
                "  try\n" +
                "    raise EMyError.Create('bad');\n" +
                "  except\n" +
                "    on E: EMyError do WriteLn(E.Message);\n" +
                "  end;\n" +
                "  try\n" +
                "    raise Exception.Create;\n" +
                "  except\n" +
                "    WriteLn('caught');\n" +
                "  end;\n" +
                "end.\n");
            Check("exception: subclass message constructor",
                excCode.Contains(
                    "public EMyError(string message) : base(message)"));
            Check("exception: raise Create without message",
                excCode.Contains(
                    "throw new MuseDelphi.Runtime.Exception();"));

            // Record type -> struct, field access
            string recordCode = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPoint = record\n" +
                "    X, Y: Integer;\n" +
                "    Name: string;\n" +
                "  end;\n" +
                "var p: TPoint;\n" +
                "begin\n" +
                "  p.X := 3;\n" +
                "  p.Name := 'origin';\n" +
                "  WriteLn(IntToStr(p.X));\n" +
                "end.\n");
            Check("record: struct declaration",
                recordCode.Contains("public struct TPoint") &&
                recordCode.Contains("public int X;") &&
                recordCode.Contains("public int Y;"));
            Check("record: string field initialized",
                recordCode.Contains("public TPoint()") &&
                recordCode.Contains("Name = \"\";"));
            Check("record: field assign",
                recordCode.Contains("p.X = 3;") &&
                recordCode.Contains("p.Name = \"origin\";"));

            // Properties: field read/write, method write, read-only
            // method, published section
            string propCode = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPerson = class\n" +
                "  private\n" +
                "    FName: string;\n" +
                "    FAge: Integer;\n" +
                "    FCode: Integer;\n" +
                "  public\n" +
                "    function GetLabel: string;\n" +
                "    procedure SetAge(Value: Integer);\n" +
                "    property Name: string read FName write FName;\n" +
                "    property Age: Integer read FAge write SetAge;\n" +
                "    property LabelText: string read GetLabel;\n" +
                "  published\n" +
                "    property Code: Integer read FCode write FCode;\n" +
                "  end;\n" +
                "var person: TPerson;\n" +
                "function TPerson.GetLabel: string;\n" +
                "begin Result := FName; end;\n" +
                "procedure TPerson.SetAge(Value: Integer);\n" +
                "begin FAge := Value; end;\n" +
                "begin\n" +
                "  person := TPerson.Create;\n" +
                "  person.Name := 'raven';\n" +
                "  person.Age := 30;\n" +
                "  WriteLn(person.LabelText);\n" +
                "end.\n");
            Check("property: field read/write",
                propCode.Contains("public string Name { get { return FName; } " +
                    "set { FName = value; } }"));
            Check("property: method write",
                propCode.Contains("public int Age { get { return FAge; } " +
                    "set { SetAge(value); } }"));
            Check("property: read-only method",
                propCode.Contains(
                    "public string LabelText { get { return GetLabel(); } }"));
            Check("property: published",
                propCode.Contains("public int Code { get { return FCode; } " +
                    "set { FCode = value; } }"));

            // with on a record: ref alias, member qualification
            string withRecord = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPoint = record X, Y: Integer; end;\n" +
                "var p: TPoint; n: Integer;\n" +
                "begin\n" +
                "  n := 4;\n" +
                "  with p do\n" +
                "  begin\n" +
                "    X := 3;\n" +
                "    Y := n;\n" +
                "  end;\n" +
                "end.\n");
            Check("with: record ref alias",
                withRecord.Contains("ref var _with0 = ref p;"));
            Check("with: record members qualified",
                withRecord.Contains("_with0.X = 3;") &&
                withRecord.Contains("_with0.Y = n;"));

            // with on a class: property assign and bare method call
            string withClass = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPerson = class\n" +
                "    FName: string;\n" +
                "    procedure Greet;\n" +
                "    property Name: string read FName write FName;\n" +
                "  end;\n" +
                "var person: TPerson;\n" +
                "procedure TPerson.Greet;\n" +
                "begin WriteLn(FName); end;\n" +
                "begin\n" +
                "  person := TPerson.Create;\n" +
                "  with person do\n" +
                "  begin\n" +
                "    Name := 'raven';\n" +
                "    Greet;\n" +
                "  end;\n" +
                "end.\n");
            Check("with: class temp alias",
                withClass.Contains("var _with0 = person;"));
            Check("with: class property and method qualified",
                withClass.Contains("_with0.Name = \"raven\";") &&
                withClass.Contains("_with0.Greet();"));

            // with with multiple targets and nested with
            string withMulti = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPoint = record X, Y: Integer; end;\n" +
                "  TPerson = class\n" +
                "    FName: string;\n" +
                "    property Name: string read FName write FName;\n" +
                "  end;\n" +
                "var p: TPoint; person: TPerson;\n" +
                "begin\n" +
                "  person := TPerson.Create;\n" +
                "  with p, person do\n" +
                "  begin\n" +
                "    X := 1;\n" +
                "    Name := 'a';\n" +
                "  end;\n" +
                "  with p do\n" +
                "    with person do\n" +
                "    begin\n" +
                "      Y := 2;\n" +
                "      Name := 'b';\n" +
                "    end;\n" +
                "end.\n");
            Check("with: multiple targets",
                withMulti.Contains("_with0.X = 1;") &&
                withMulti.Contains("_with1.Name = \"a\";"));
            Check("with: nested",
                withMulti.Contains("_with2.Y = 2;") &&
                withMulti.Contains("_with3.Name = \"b\";"));

            // Known local names are not qualified inside with
            string withKnown = Transpile(
                "program T;\n" +
                "type\n" +
                "  TPoint = record X, Y: Integer; end;\n" +
                "var p: TPoint;\n" +
                "procedure Test;\n" +
                "var X: Integer;\n" +
                "begin\n" +
                "  with p do\n" +
                "  begin\n" +
                "    X := 1;\n" +
                "    Y := 2;\n" +
                "  end;\n" +
                "end;\n" +
                "begin\n" +
                "  Test;\n" +
                "end.\n");
            Check("with: local name not qualified",
                withKnown.Contains("X = 1;") &&
                !withKnown.Contains("_with0.X"));
            Check("with: other member still qualified",
                withKnown.Contains("_with0.Y = 2;"));

            // A with member shadows a unit global of the same name
            // (case-insensitive), as in Delphi: global x vs field X.
            string withShadow = Transpile(
                "program T;\n" +
                "type TPoint = record X, Y: Integer; end;\n" +
                "var x: Integer; point: TPoint;\n" +
                "begin\n" +
                "  with point do X := 3;\n" +
                "end.\n");
            Check("with: member shadows global",
                withShadow.Contains("_with0.X = 3;"));

            // with on a runtime type uses the built-in member table;
            // an unknown type qualifies nothing.
            string withRuntime = Transpile(
                "program T;\n" +
                "var list: TStringList; obj: TObject;\n" +
                "begin\n" +
                "  list := TStringList.Create;\n" +
                "  with list do\n" +
                "  begin\n" +
                "    Add('a');\n" +
                "    WriteLn(IntToStr(Count));\n" +
                "  end;\n" +
                "  with obj do\n" +
                "    Caption := 'x';\n" +
                "end.\n");
            Check("with: runtime type members qualified",
                withRuntime.Contains("_with0.Add(\"a\");") &&
                withRuntime.Contains("IntToStr(_with0.Count)"));
            Check("with: unknown type not qualified",
                withRuntime.Contains("Caption = \"x\";") &&
                !withRuntime.Contains("_with1.Caption"));

            // Encoding: CP949 bytes for a Korean word, UTF-8 BOM
            string korean = SourceText.Decode(new byte[] { 0xC7, 0xD1, 0xB1, 0xB9 });
            Check("encoding: CP949", korean.Length == 2 && korean[0] == '\uD55C');
            string bom = SourceText.Decode(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 });
            Check("encoding: UTF-8 BOM", bom == "A");

            // Runtime
            Check("runtime: Copy", SysUtils.Copy("hello", 2, 3) == "ell");
            Check("runtime: Pos", SysUtils.Pos("ll", "hello") == 3);
            Check("runtime: StrToIntDef", SysUtils.StrToIntDef("x", 42) == 42);
            var strings = new TStringList();
            strings.Add("a");
            strings.Add("b");
            Check("runtime: TStringList", strings.Count == 2 && strings[1] == "b");

            // Designer session
            DesignerSession session = DesignerSession.Open(dfmText);
            DfmNode added = session.AddControl("TEdit");
            Check("designer: add", added.Name == "Edit1" &&
                session.Root.Children.Count == 2);
            session.MoveSelected(40, 50);
            Check("designer: move", added.GetProperty("Left") == "40");
            Check("designer: delete", session.DeleteSelected() &&
                session.Root.Children.Count == 1);

            // IDE core build command
            string cmd = BuildCommandBuilder.BuildCommand(
                "musedelphic", "C:\\proj\\App.dpr", "out");
            Check("ide: build command", cmd.Contains("App.dpr") && cmd.Contains("--emit-cs"));

            // Full project conversion into a temp folder
            string tempDir = Path.Combine(Path.GetTempPath(),
                "musedelphi-conformance-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string dprPath = Path.Combine(tempDir, "Hello.dpr");
                File.WriteAllText(dprPath,
                    "program Hello;\n{$APPTYPE CONSOLE}\n" +
                    "begin WriteLn('hi'); end.\n");
                CompileResult result = MuseDelphi.Compiler.Core.Compiler.CompileProject(
                    dprPath, Path.Combine(tempDir, "out"),
                    new CompilerOptions { EmitCs = true });
                Check("compiler: csproj", File.Exists(result.ProjectFile));
                string csproj = File.ReadAllText(result.ProjectFile);
                Check("compiler: csproj obj glob",
                    csproj.Contains("obj\\*.cs") && !csproj.Contains("obj\\**"));
                string generated = File.ReadAllText(
                    Path.Combine(tempDir, "out", "obj", "Hello.cs"));
                Check("compiler: generated code",
                    generated.Contains("Console.WriteLine(\"hi\")"));
            }
            finally
            {
                try { Directory.Delete(tempDir, true); } catch { }
            }

            Console.WriteLine("conformance: " + _pass + " passed, " + _fail + " failed");
            return _fail == 0 ? 0 : 1;
        }
    }
}
