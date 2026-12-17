using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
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


        // Synthetic binary DFM builders (see bindfm checks in Main).
        private static void BinShort(List<byte> b, string s)
        {
            b.Add((byte)s.Length);
            foreach (char c in s) b.Add((byte)c);
        }

        private static void BinShortBytes(List<byte> b, byte[] raw)
        {
            b.Add((byte)raw.Length);
            b.AddRange(raw);
        }

        private static void BinInt16(List<byte> b, int v)
        {
            b.Add((byte)v);
            b.Add((byte)(v >> 8));
        }

        private static void BinInt32(List<byte> b, int v)
        {
            for (int i = 0; i < 4; i++) b.Add((byte)(v >> (8 * i)));
        }

        private static void BinInt64(List<byte> b, long v)
        {
            for (int i = 0; i < 8; i++) b.Add((byte)(v >> (8 * i)));
        }

        private static DfmProperty FindProp(DfmNode node, string name)
        {
            foreach (DfmProperty prop in node.Properties)
                if (string.Equals(prop.Name, name,
                        StringComparison.OrdinalIgnoreCase))
                    return prop;
            return null;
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
            // Expanded VCL controls: containers, items, menu tree,
            // non-visual components (timer/dialog/popup).
            string ctlDfmText =
                "object Form1: TForm1\r\n" +
                "  Caption = 'Ctl'\r\n" +
                "  Menu = MainMenu1\r\n" +
                "  object MainMenu1: TMainMenu\r\n" +
                "    object File1: TMenuItem\r\n" +
                "      Caption = 'File'\r\n" +
                "      object Exit1: TMenuItem\r\n" +
                "        Caption = 'Exit'\r\n" +
                "        OnClick = Exit1Click\r\n" +
                "      end\r\n" +
                "    end\r\n" +
                "  end\r\n" +
                "  object GroupBox1: TGroupBox\r\n" +
                "    Caption = 'Speed'\r\n" +
                "    object RadioButton1: TRadioButton\r\n" +
                "      Caption = 'Fast'\r\n" +
                "      Checked = True\r\n" +
                "    end\r\n" +
                "  end\r\n" +
                "  object ComboBox1: TComboBox\r\n" +
                "    ItemIndex = 1\r\n" +
                "    Items.Strings = (\r\n" +
                "      'Apple'\r\n" +
                "      'Banana')\r\n" +
                "  end\r\n" +
                "  object ListBox1: TListBox\r\n" +
                "    Items.Strings = (\r\n" +
                "      'Red'\r\n" +
                "      'Green')\r\n" +
                "  end\r\n" +
                "  object PageControl1: TPageControl\r\n" +
                "    ActivePage = TabSheet2\r\n" +
                "    object TabSheet1: TTabSheet\r\n" +
                "      Caption = 'One'\r\n" +
                "    end\r\n" +
                "    object TabSheet2: TTabSheet\r\n" +
                "      Caption = 'Two'\r\n" +
                "    end\r\n" +
                "  end\r\n" +
                "  object ProgressBar1: TProgressBar\r\n" +
                "    Max = 50\r\n" +
                "    Position = 10\r\n" +
                "  end\r\n" +
                "  object PopupMenu1: TPopupMenu\r\n" +
                "    object Pop1: TMenuItem\r\n" +
                "      Caption = 'Pop'\r\n" +
                "    end\r\n" +
                "  end\r\n" +
                "  object Timer1: TTimer\r\n" +
                "    Interval = 250\r\n" +
                "    OnTimer = Timer1Timer\r\n" +
                "    Left = 8\r\n" +
                "    Top = 8\r\n" +
                "  end\r\n" +
                "  object OpenDialog1: TOpenDialog\r\n" +
                "    Filter = 'Text (*.txt)|*.txt'\r\n" +
                "    Title = 'Open'\r\n" +
                "  end\r\n" +
                "end\r\n";
            string ctlForm = Transpile(
                "unit Unit1;\n" +
                "interface\n" +
                "uses SysUtils, Forms, StdCtrls, ExtCtrls, ComCtrls, Menus, Dialogs;\n" +
                "type\n" +
                "  TForm1 = class(TForm)\n" +
                "    MainMenu1: TMainMenu;\n" +
                "    File1: TMenuItem;\n" +
                "    Exit1: TMenuItem;\n" +
                "    GroupBox1: TGroupBox;\n" +
                "    RadioButton1: TRadioButton;\n" +
                "    ComboBox1: TComboBox;\n" +
                "    ListBox1: TListBox;\n" +
                "    PageControl1: TPageControl;\n" +
                "    TabSheet1: TTabSheet;\n" +
                "    TabSheet2: TTabSheet;\n" +
                "    ProgressBar1: TProgressBar;\n" +
                "    PopupMenu1: TPopupMenu;\n" +
                "    Pop1: TMenuItem;\n" +
                "    Timer1: TTimer;\n" +
                "    OpenDialog1: TOpenDialog;\n" +
                "    procedure Exit1Click(Sender: TObject);\n" +
                "    procedure Timer1Timer(Sender: TObject);\n" +
                "  end;\n" +
                "var Form1: TForm1;\n" +
                "implementation\n" +
                "{$R *.dfm}\n" +
                "procedure TForm1.Exit1Click(Sender: TObject);\n" +
                "begin\n" +
                "  Close;\n" +
                "end;\n" +
                "procedure TForm1.Timer1Timer(Sender: TObject);\n" +
                "begin\n" +
                "  ProgressBar1.Position := ProgressBar1.Position + 1;\n" +
                "end;\n" +
                "end.\n", DfmModel.Parse(ctlDfmText));
            Check("ctl: groupbox create",
                ctlForm.Contains("this.GroupBox1 = new TGroupBox();"));
            Check("ctl: radio in groupbox",
                ctlForm.Contains(
                    "this.GroupBox1.Controls.Add(this.RadioButton1);"));
            Check("ctl: radio checked",
                ctlForm.Contains("this.RadioButton1.Checked = true;"));
            Check("ctl: combo items",
                ctlForm.Contains("this.ComboBox1.Items.Add(\"Apple\");") &&
                ctlForm.Contains("this.ComboBox1.Items.Add(\"Banana\");"));
            Check("ctl: combo itemindex",
                ctlForm.Contains("this.ComboBox1.ItemIndex = 1;"));
            // Items must be added before ItemIndex is set, or
            // WinForms throws on the empty combo box at startup.
            Check("ctl: combo items before itemindex",
                ctlForm.IndexOf("this.ComboBox1.Items.Add") >= 0 &&
                ctlForm.IndexOf("this.ComboBox1.Items.Add") <
                    ctlForm.IndexOf("this.ComboBox1.ItemIndex"));
            Check("ctl: listbox items",
                ctlForm.Contains("this.ListBox1.Items.Add(\"Red\");"));
            Check("ctl: tabsheet in pagecontrol",
                ctlForm.Contains(
                    "this.PageControl1.Controls.Add(this.TabSheet1);"));
            Check("ctl: active page",
                ctlForm.Contains(
                    "this.PageControl1.SelectedTab = this.TabSheet2;"));
            Check("ctl: progress position",
                ctlForm.Contains("this.ProgressBar1.Max = 50;") &&
                ctlForm.Contains("this.ProgressBar1.Position = 10;"));
            Check("ctl: menu item tree",
                ctlForm.Contains("this.MainMenu1.Items.Add(this.File1);") &&
                ctlForm.Contains("this.File1.DropDownItems.Add(this.Exit1);"));
            Check("ctl: main menu strip",
                ctlForm.Contains("this.MainMenuStrip = this.MainMenu1;"));
            Check("ctl: controls shifted below menu",
                ctlForm.Contains("c.Top += menuHeight;"));
            Check("ctl: menu click wiring",
                ctlForm.Contains("this.Exit1.OnClick = Exit1Click;"));
            Check("ctl: popup items, not a control",
                ctlForm.Contains("this.PopupMenu1.Items.Add(this.Pop1);") &&
                !ctlForm.Contains("Controls.Add(this.PopupMenu1)"));
            Check("ctl: timer wiring, not a control",
                ctlForm.Contains("this.Timer1.Interval = 250;") &&
                ctlForm.Contains("this.Timer1.OnTimer = Timer1Timer;") &&
                !ctlForm.Contains("Controls.Add(this.Timer1)") &&
                !ctlForm.Contains("this.Timer1.Left"));
            Check("ctl: dialog filter, not a control",
                ctlForm.Contains(
                    "this.OpenDialog1.Filter = \"Text (*.txt)|*.txt\";") &&
                !ctlForm.Contains("Controls.Add(this.OpenDialog1)"));


            // Binary DFM (TPF0): synthetic stream covering the Delphi 7
            // value types, filer flags, CP949 strings and collections.
            var bin = new List<byte>();
            bin.AddRange(Encoding.ASCII.GetBytes("TPF0"));
            BinShort(bin, "TForm1"); BinShort(bin, "Form1");
            BinShort(bin, "Left"); bin.Add(3); BinInt16(bin, 100);   // vaInt16
            BinShort(bin, "Top"); bin.Add(2); bin.Add(50);            // vaInt8
            BinShort(bin, "Width"); bin.Add(4); BinInt32(bin, 320);   // vaInt32
            BinShort(bin, "Caption"); bin.Add(6); BinShort(bin, "Calc");
            BinShort(bin, "Color"); bin.Add(7); BinShort(bin, "clBtnFace");
            BinShort(bin, "Font.Style"); bin.Add(11);                 // vaSet
            BinShort(bin, "fsBold"); BinShort(bin, "fsItalic"); bin.Add(0);
            BinShort(bin, "Visible"); bin.Add(9);                     // vaTrue
            BinShort(bin, "Enabled"); bin.Add(8);                     // vaFalse
            BinShort(bin, "Ratio"); bin.Add(5);                       // vaExtended 1.5
            bin.AddRange(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0xC0, 0xFF, 0x3F });
            BinShort(bin, "Half"); bin.Add(15);                       // vaSingle
            bin.AddRange(BitConverter.GetBytes(0.5f));
            BinShort(bin, "Price"); bin.Add(16); BinInt64(bin, 123400); // vaCurrency
            BinShort(bin, "When"); bin.Add(17);                       // vaDate
            bin.AddRange(BitConverter.GetBytes(44927.5));
            BinShort(bin, "Big"); bin.Add(19); BinInt64(bin, 5000000000L);
            BinShort(bin, "WideCaption"); bin.Add(18); BinInt32(bin, 2);
            bin.AddRange(Encoding.Unicode.GetBytes("\uD55C\uAE00"));
            BinShort(bin, "Utf8Caption"); bin.Add(20);
            byte[] utf8 = Encoding.UTF8.GetBytes("\uD55C\uAE00");
            BinInt32(bin, utf8.Length); bin.AddRange(utf8);
            BinShort(bin, "LongText"); bin.Add(12);                   // vaLString
            byte[] longText = Encoding.ASCII.GetBytes("a longer string value");
            BinInt32(bin, longText.Length); bin.AddRange(longText);
            BinShort(bin, "Lines.Strings"); bin.Add(1);               // vaList
            bin.Add(6); BinShort(bin, "a");
            bin.Add(6); BinShort(bin, "b");
            bin.Add(0);
            BinShort(bin, "Glyph.Data"); bin.Add(10); BinInt32(bin, 3);
            bin.AddRange(new byte[] { 1, 2, 3 });                     // vaBinary
            BinShort(bin, "Columns"); bin.Add(14);                    // vaCollection
            bin.Add(1);
            BinShort(bin, "Caption"); bin.Add(6); BinShort(bin, "x");
            BinShort(bin, "Width"); bin.Add(2); bin.Add(10);
            bin.Add(0);
            bin.Add(2); bin.Add(5);                                   // item index
            bin.Add(1);
            BinShort(bin, "Caption"); bin.Add(6); BinShort(bin, "y");
            bin.Add(0);
            bin.Add(0);
            BinShort(bin, "Nothing"); bin.Add(13);                    // vaNil
            BinShort(bin, "Empty"); bin.Add(0);                       // vaNull
            bin.Add(0);                                               // end of props
            BinShort(bin, "TButton"); BinShort(bin, "Button1");
            BinShort(bin, "Left"); bin.Add(2); bin.Add(16);
            BinShort(bin, "Caption"); bin.Add(6); BinShort(bin, "Add");
            BinShort(bin, "OnClick"); bin.Add(7); BinShort(bin, "Button1Click");
            bin.Add(0); bin.Add(0);
            BinShort(bin, "TGroupBox"); BinShort(bin, "GroupBox1");
            BinShort(bin, "Caption"); bin.Add(6); BinShort(bin, "Group");
            bin.Add(0);
            BinShort(bin, "TEdit"); BinShort(bin, "Edit1");
            BinShort(bin, "Text"); bin.Add(6); BinShort(bin, "0");
            bin.Add(0); bin.Add(0);
            bin.Add(0);
            bin.Add(0xF1);                                            // inherited
            BinShort(bin, "TLabel"); BinShort(bin, "Label1");
            BinShort(bin, "Caption"); bin.Add(6);
            BinShortBytes(bin, new byte[] { 176, 232, 187, 234 });    // CP949
            bin.Add(0); bin.Add(0);
            bin.Add(0xF6); bin.Add(2); bin.Add(3);                    // inline+childpos
            BinShort(bin, "TPanel"); BinShort(bin, "Panel2");
            bin.Add(0); bin.Add(0);
            bin.Add(0);                                               // end of children
            byte[] binBytes = bin.ToArray();
            DfmNode binDfm = DfmModel.ParseBytes(binBytes);
            Check("bindfm: root", binDfm.Name == "Form1" &&
                binDfm.ClassName == "TForm1" && binDfm.Children.Count == 4);
            Check("bindfm: integer widths", binDfm.GetProperty("Left") == "100" &&
                binDfm.GetProperty("Top") == "50" &&
                binDfm.GetProperty("Width") == "320");
            Check("bindfm: caption string",
                binDfm.GetProperty("Caption") == "'Calc'");
            Check("bindfm: ident and set",
                binDfm.GetProperty("Color") == "clBtnFace" &&
                binDfm.GetProperty("Font.Style") == "[fsBold, fsItalic]");
            Check("bindfm: booleans", binDfm.GetProperty("Visible") == "True" &&
                binDfm.GetProperty("Enabled") == "False");
            DfmProperty ratio = FindProp(binDfm, "Ratio");
            Check("bindfm: extended float", ratio != null &&
                ratio.Data.Kind == DfmValueKind.Float && ratio.Data.Float == 1.5);
            DfmProperty price = FindProp(binDfm, "Price");
            DfmProperty when = FindProp(binDfm, "When");
            DfmProperty half = FindProp(binDfm, "Half");
            Check("bindfm: currency date single", price != null &&
                price.Data.Kind == DfmValueKind.Currency &&
                Math.Abs(price.Data.Float - 12.34) < 0.0001 &&
                when != null && when.Data.Kind == DfmValueKind.Date &&
                when.Data.Float == 44927.5 &&
                half != null && half.Data.Float == 0.5);
            Check("bindfm: int64", binDfm.GetProperty("Big") == "5000000000");
            Check("bindfm: wide utf8 lstring",
                binDfm.GetProperty("WideCaption") == "'\uD55C\uAE00'" &&
                binDfm.GetProperty("Utf8Caption") == "'\uD55C\uAE00'" &&
                binDfm.GetProperty("LongText") == "'a longer string value'");
            Check("bindfm: cp949 caption",
                binDfm.Children[2].GetProperty("Caption") ==
                    "'\uACC4\uC0B0'");
            DfmProperty glyph = FindProp(binDfm, "Glyph.Data");
            Check("bindfm: binary data", glyph != null &&
                glyph.Data.Kind == DfmValueKind.Binary &&
                glyph.Data.Binary.Length == 3 && glyph.Data.Binary[2] == 3 &&
                glyph.Value == "{010203}");
            DfmProperty linesProp = FindProp(binDfm, "Lines.Strings");
            Check("bindfm: list", linesProp != null &&
                linesProp.Data.Kind == DfmValueKind.List &&
                linesProp.Data.Items.Count == 2 &&
                linesProp.Data.Items[1].Text == "b");
            DfmProperty columns = FindProp(binDfm, "Columns");
            Check("bindfm: collection", columns != null &&
                columns.Data.Kind == DfmValueKind.Collection &&
                columns.Data.Items.Count == 2 &&
                columns.Data.Items[0].Properties[0].Value == "'x'" &&
                columns.Data.Items[1].HasIndex &&
                columns.Data.Items[1].Index == 5);
            DfmProperty nothing = FindProp(binDfm, "Nothing");
            DfmProperty empty = FindProp(binDfm, "Empty");
            Check("bindfm: nil and null", nothing != null &&
                nothing.Data.Kind == DfmValueKind.Nil && empty != null &&
                empty.Data.Kind == DfmValueKind.Null);
            Check("bindfm: filer flags", binDfm.Children[2].Inherited &&
                binDfm.Children[3].Inline && binDfm.Children[3].ChildPos == 3);
            string binText = DfmModel.Serialize(binDfm);
            Check("bindfm: serialize to text",
                binText.Contains("Caption = 'Calc'") &&
                binText.Contains("Font.Style = [fsBold, fsItalic]") &&
                binText.Contains("inherited Label1: TLabel") &&
                binText.Contains("inline Panel2: TPanel") &&
                DfmModel.Serialize(DfmModel.Parse(binText)) == binText);
            var wrapped = new List<byte>();
            wrapped.AddRange(new byte[] { 0xFF, 0x0A, 0x00 });
            wrapped.AddRange(Encoding.ASCII.GetBytes("TFORM1"));
            wrapped.Add(0); wrapped.Add(0x30); wrapped.Add(0x10);
            BinInt32(wrapped, binBytes.Length);
            wrapped.AddRange(binBytes);
            Check("bindfm: resource wrapper",
                DfmModel.ParseBytes(wrapped.ToArray()).Name == "Form1");
            Check("bindfm: text dispatch",
                DfmModel.ParseBytes(Encoding.UTF8.GetBytes(dfmText)).Name ==
                    "Form1");
            bool truncatedThrew = false;
            try
            {
                var cut = new byte[20];
                Array.Copy(binBytes, cut, 20);
                DfmModel.ParseBytes(cut);
            }
            catch (FormatException) { truncatedThrew = true; }
            Check("bindfm: truncated throws", truncatedThrew);
            string binForm = Transpile(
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
                "end.\n", binDfm);
            Check("bindfm: codegen caption and wiring",
                binForm.Contains("this.Caption = \"Calc\";") &&
                binForm.Contains("this.Button1.Caption = \"Add\";") &&
                binForm.Contains("this.Button1.OnClick = Button1Click;"));
            // GroupBox is a supported container now: the nested
            // Edit1 is created inside it instead of surfacing.
            Check("bindfm: codegen nested in groupbox",
                binForm.Contains("this.GroupBox1 = new TGroupBox();") &&
                binForm.Contains("this.Edit1 = new TEdit();") &&
                binForm.Contains(
                    "this.GroupBox1.Controls.Add(this.Edit1);"));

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

            // Designer canvas session (stage 3 first batch)
            DesignerSession canvas = DesignerSession.NewForm();
            DfmNode button1 = canvas.AddControl("TButton", 13, 21);
            Check("designer: add at position snaps to grid",
                button1.Name == "Button1" &&
                button1.GetProperty("Left") == "16" &&
                button1.GetProperty("Top") == "24" &&
                button1.GetProperty("Caption") == "'Button1'");
            DfmNode button2 = canvas.AddControl("TButton", 16, 64);
            Check("designer: unique names",
                button2.Name == "Button2" &&
                canvas.Selected == button2);
            canvas.MoveSelected(41, 47);
            Check("designer: move snaps",
                button2.GetProperty("Left") == "40" &&
                button2.GetProperty("Top") == "48");
            canvas.SnapEnabled = false;
            canvas.MoveSelected(41, 47);
            Check("designer: move without snap",
                button2.GetProperty("Left") == "41" &&
                button2.GetProperty("Top") == "47");
            canvas.SnapEnabled = true;
            canvas.ResizeSelected(101, 33);
            Check("designer: resize snaps",
                button2.GetProperty("Width") == "104" &&
                button2.GetProperty("Height") == "32");
            canvas.SetSelectedProperty("Caption", "'Run'");
            canvas.SetSelectedProperty("Enabled", "False");
            Check("designer: property set",
                button2.GetProperty("Caption") == "'Run'" &&
                button2.GetProperty("Enabled") == "False" &&
                canvas.Modified);
            Check("designer: rename rejects duplicate",
                !canvas.RenameSelected("Button1") &&
                canvas.RenameSelected("RunButton") &&
                button2.Name == "RunButton");
            DfmNode group = canvas.AddControl("TGroupBox", 16, 112);
            DfmNode nested = canvas.AddControl(group, "TEdit", 8, 24);
            Check("designer: add into container",
                nested.Name == "Edit1" &&
                canvas.ParentOf(nested) == group &&
                group.Children.Count == 1);
            Check("designer: delete nested selects parent",
                canvas.DeleteSelected() &&
                group.Children.Count == 0 &&
                canvas.Selected == group);
            string savedDfm = canvas.Save();
            Check("designer: save serializes edits",
                !canvas.Modified &&
                savedDfm.Contains("object RunButton: TButton") &&
                savedDfm.Contains("Caption = 'Run'") &&
                savedDfm.Contains("object GroupBox1: TGroupBox"));
            Check("designer: snap pure function",
                DesignerSession.SnapToGrid(0) == 0 &&
                DesignerSession.SnapToGrid(11) == 8 &&
                DesignerSession.SnapToGrid(13) == 16 &&
                DesignerSession.SnapToGrid(-5) == 0);
            Check("designer: select by name",
                canvas.Select("Button1") &&
                canvas.Selected == button1 &&
                !canvas.Select("NoSuchControl"));

            // Designer editing batch (stage 3 second batch)
            DesignerSession edit = DesignerSession.NewForm();
            DfmNode editB1 = edit.AddControl("TButton", 16, 16);
            DfmNode editB2 = edit.AddControl("TButton", 16, 64);
            DfmNode editE1 = edit.AddControl("TEdit", 160, 16);
            edit.SelectNode(editB1);
            edit.ToggleSelection(editB2);
            Check("designer: multi select toggle",
                edit.SelectionCount == 2 &&
                edit.Selected == editB2 &&
                edit.IsSelected(editB1));
            edit.ToggleSelection(editB2);
            Check("designer: rubber band select",
                edit.SelectInRectangle(edit.Root, 0, 0, 120, 120,
                    false) == 2 &&
                edit.SelectionCount == 2 &&
                !edit.IsSelected(editE1));
            edit.MoveSelectionBy(8, 8);
            Check("designer: group move",
                editB1.GetProperty("Left") == "24" &&
                editB1.GetProperty("Top") == "24" &&
                editB2.GetProperty("Left") == "24" &&
                editB2.GetProperty("Top") == "72");
            edit.BeginTransaction();
            edit.MoveSelectionBy(8, 0);
            edit.MoveSelectionBy(8, 0);
            edit.EndTransaction();
            Check("designer: transaction is one undo step",
                editB1.GetProperty("Left") == "40" &&
                edit.Undo() &&
                edit.Root.Find("Button1").GetProperty("Left") == "24" &&
                edit.Redo() &&
                edit.Root.Find("Button1").GetProperty("Left") == "40");

            DesignerSession align = DesignerSession.NewForm();
            DfmNode alignA = align.AddControl("TButton", 16, 16);
            DfmNode alignB = align.AddControl("TButton", 64, 64);
            DfmNode alignC = align.AddControl("TButton", 160, 16);
            align.SelectAll();
            Check("designer: align left to primary",
                align.AlignSelection(AlignMode.Left) &&
                alignA.GetProperty("Left") == "160" &&
                alignB.GetProperty("Left") == "160");
            Check("designer: undo and redo align",
                align.Undo() &&
                align.Root.Find("Button1").GetProperty("Left") == "16" &&
                align.Redo() &&
                align.Root.Find("Button1").GetProperty("Left") == "160");
            Check("designer: align top",
                align.AlignSelection(AlignMode.Top) &&
                align.Root.Find("Button2").GetProperty("Top") == "16");
            DfmNode alignEdit = align.AddControl("TEdit", 16, 128);
            align.SelectNode(alignA);
            align.AddToSelection(alignEdit);
            Check("designer: make same width",
                align.MakeSameSize(true, false) &&
                align.Root.Find("Button1").GetProperty("Width") == "121" &&
                align.Root.Find("Button1").GetProperty("Height") == "25");

            DesignerSession spread = DesignerSession.NewForm();
            spread.AddControl("TButton", 16, 16);
            DfmNode spreadMid = spread.AddControl("TButton", 40, 16);
            spread.AddControl("TButton", 240, 16);
            spread.SelectAll();
            Check("designer: distribute horizontally",
                spread.DistributeSelection(true) &&
                spreadMid.GetProperty("Left") == "128");

            edit.SelectNode(editB1);
            string clipboard = edit.CopySelection();
            Check("designer: copy and paste renames",
                clipboard != null &&
                clipboard.StartsWith(
                    DesignerSession.ClipboardMarker) &&
                edit.Paste(clipboard) == 1 &&
                edit.Selected.Name == "Button3" &&
                edit.Selected.GetProperty("Left") == "56");
            Check("designer: duplicate",
                edit.DuplicateSelection() &&
                edit.Selected.Name == "Button4");
            string cutText = edit.CutSelection();
            Check("designer: cutText removes",
                cutText != null && edit.Root.Find("Button4") == null &&
                edit.Paste("not a fragment") == 0);

            edit.SelectNode(editB1);
            edit.ToggleLockSelection();
            string lockedLeft =
                edit.Root.Find("Button1").GetProperty("Left");
            edit.MoveSelected(200, 200);
            Check("designer: locked cannot move or delete",
                edit.IsLocked(edit.Root.Find("Button1")) &&
                edit.Root.Find("Button1").GetProperty("Left") ==
                    lockedLeft &&
                !edit.DeleteSelected());
            edit.ToggleLockSelection();
            Check("designer: unlock",
                !edit.IsLocked(edit.Root.Find("Button1")) &&
                edit.DeleteSelected());

            DesignerSession order = DesignerSession.NewForm();
            DfmNode orderA = order.AddControl("TButton", 16, 16);
            order.AddControl("TButton", 16, 64);
            order.AddControl("TButton", 16, 112);
            order.SelectNode(orderA);
            Check("designer: bring to front and send to back",
                order.BringSelectionToFront() &&
                order.Root.Children[2] == orderA &&
                order.SendSelectionToBack() &&
                order.Root.Children[0] == orderA);

            // Resize handles: centers sit outside the bounds
            // (border inflate 3), tolerance 7, nearest wins.
            Check("designer: handle hit outside bounds",
                HandleHitTest.Hit(216, 16, 160, 23, 213, 13) == 0 &&
                HandleHitTest.Hit(216, 16, 160, 23, 379, 42) == 4 &&
                HandleHitTest.Hit(216, 16, 160, 23, 296, 13) == 1);
            Check("designer: handle hit edge centers",
                HandleHitTest.Hit(216, 16, 160, 23, 379, 27) == 3 &&
                HandleHitTest.Hit(216, 16, 160, 23, 213, 27) == 7 &&
                HandleHitTest.Hit(216, 16, 160, 23, 296, 42) == 5);
            Check("designer: handle miss inside control",
                HandleHitTest.Hit(216, 16, 160, 23, 296, 27) == -1 &&
                HandleHitTest.Hit(216, 16, 160, 23, 200, 13) == -1);
            Check("designer: handle nearest wins on small control",
                HandleHitTest.Hit(16, 16, 65, 17, 13, 30) == 6 &&
                HandleHitTest.Hit(16, 16, 65, 17, 13, 20) == 0);

            // Property catalog covers every palette component.
            bool catalogCoversAll = true;
            foreach (ControlInfo info in ControlCatalog.Controls)
            {
                if (PropertyCatalog.ForClass(
                        info.ClassName, false).Count < 4)
                    catalogCoversAll = false;
            }
            Check("designer: property catalog covers palette",
                catalogCoversAll);
            List<PropertyInfo> comboProps =
                PropertyCatalog.ForClass("TComboBox", false);
            Check("designer: combo catalog properties",
                comboProps.Exists(delegate(PropertyInfo i)
                    { return i.Name == "Items.Strings" &&
                        i.Kind == PropertyKind.StringList; }) &&
                comboProps.Exists(delegate(PropertyInfo i)
                    { return i.Name == "ItemIndex" &&
                        i.DefaultRaw == "-1"; }) &&
                comboProps.Exists(delegate(PropertyInfo i)
                    { return i.Name == "Style" &&
                        i.Kind == PropertyKind.Enum &&
                        i.Options != null &&
                        i.Options.Length >= 3; }) &&
                comboProps.Exists(delegate(PropertyInfo i)
                    { return i.Name == "Anchors" &&
                        i.DefaultRaw == "[akLeft, akTop]"; }));
            Check("designer: root catalog properties",
                PropertyCatalog.ForClass("TForm1", true).Exists(
                    delegate(PropertyInfo i)
                    { return i.Name == "Caption"; }) &&
                PropertyCatalog.ForClass("TForm1", true).Exists(
                    delegate(PropertyInfo i)
                    { return i.Name == "BorderStyle" &&
                        i.Kind == PropertyKind.Enum; }));
            Check("designer: common catalog for multi-select",
                PropertyCatalog.CommonForClasses(
                    new List<string> { "TButton", "TEdit" })
                    .Exists(delegate(PropertyInfo i)
                    { return i.Name == "Left"; }) &&
                !PropertyCatalog.CommonForClasses(
                    new List<string> { "TButton", "TEdit" })
                    .Exists(delegate(PropertyInfo i)
                    { return i.Name == "Caption"; }));

            // Event catalog: only wrapper-implemented events.
            Check("designer: event catalog button and timer",
                PropertyCatalog.EventsForClass("TButton", false)
                    .Exists(delegate(EventInfo i)
                    { return i.Name == "OnClick"; }) &&
                PropertyCatalog.EventsForClass("TTimer", false)
                    .Exists(delegate(EventInfo i)
                    { return i.Name == "OnTimer"; }) &&
                PropertyCatalog.EventsForClass("TBevel", false)
                    .Count == 0);
            Check("designer: event catalog grid signature",
                PropertyCatalog.EventsForClass("TStringGrid",
                        false)
                    .Exists(delegate(EventInfo i)
                    { return i.Name == "OnSelectCell" &&
                        i.Signature.Contains("CanSelect"); }));
            DesignerSession wire = DesignerSession.NewForm();
            DfmNode wireButton = wire.AddControl("TButton", 16, 16);
            wire.SelectNode(wireButton);
            Check("designer: set event handler serializes",
                wire.SetEventHandler("OnClick", "Button1Click") &&
                wire.Save().Contains("OnClick = Button1Click"));
            Check("designer: clear event handler removes",
                wire.SetEventHandler("OnClick", "") &&
                !wire.Save().Contains("OnClick"));
            Check("designer: invalid handler name rejected",
                !wire.SetEventHandler("OnClick", "1Bad Name") &&
                DesignerSession.IsIdentifier("Button1Click") &&
                !DesignerSession.IsIdentifier(""));
            wire.SetSelectedProperty("Visible", "False");
            wire.RemovePropertyForSelection("Visible");
            Check("designer: remove property for selection",
                wireButton.GetProperty("Visible") == null);

            // IDE core build command
            string cmd = BuildCommandBuilder.BuildCommand(
                "musedelphic", "C:\\proj\\App.dpr", "out");
            Check("ide: build command", cmd.Contains("App.dpr") && cmd.Contains("--emit-cs"));

            // Indy: TCP client (parenthesis-less ReadLn in an
            // expression must gain ()), timeouts, Connected.
            string indyClient = Transpile(
                "program T;\n" +
                "var Client: TIdTCPClient; s: string;\n" +
                "begin\n" +
                "  Client := TIdTCPClient.Create(nil);\n" +
                "  Client.Host := '127.0.0.1';\n" +
                "  Client.Port := 19777;\n" +
                "  Client.ConnectTimeout := 3000;\n" +
                "  Client.ReadTimeout := 3000;\n" +
                "  Client.Connect;\n" +
                "  if Client.Connected then\n" +
                "  begin\n" +
                "    Client.WriteLn('hello');\n" +
                "    s := Client.ReadLn;\n" +
                "  end;\n" +
                "  Client.Disconnect;\n" +
                "end.\n");
            Check("indy: tcp client create/host/port",
                indyClient.Contains("new TIdTCPClient()") &&
                indyClient.Contains("Client.Host = \"127.0.0.1\";") &&
                indyClient.Contains("Client.Port = 19777;"));
            Check("indy: tcp client timeouts/connected",
                indyClient.Contains("Client.ConnectTimeout = 3000;") &&
                indyClient.Contains("Client.ReadTimeout = 3000;") &&
                indyClient.Contains("Client.Connected"));
            Check("indy: tcp client connect/writeln/readln",
                indyClient.Contains("Client.Connect();") &&
                indyClient.Contains("Client.WriteLn(\"hello\");") &&
                indyClient.Contains("s = Client.ReadLn();") &&
                indyClient.Contains("Client.Disconnect();"));

            // Indy: TCP server with an OnExecute handler procedure.
            string indyServer = Transpile(
                "program T;\n" +
                "procedure ServerExecute(AContext: TIdContext);\n" +
                "var Line: string;\n" +
                "begin\n" +
                "  Line := AContext.Connection.ReadLn;\n" +
                "  AContext.Connection.WriteLn('echo: ' + Line);\n" +
                "end;\n" +
                "var Server: TIdTCPServer;\n" +
                "begin\n" +
                "  Server := TIdTCPServer.Create(nil);\n" +
                "  Server.DefaultPort := 19777;\n" +
                "  Server.OnExecute := ServerExecute;\n" +
                "  Server.Active := True;\n" +
                "  Server.Active := False;\n" +
                "end.\n");
            Check("indy: server handler connection readln",
                indyServer.Contains(
                    "Line = AContext.Connection.ReadLn();") &&
                indyServer.Contains(
                    "AContext.Connection.WriteLn((\"echo: \" + Line));"));
            Check("indy: server onexecute/active",
                indyServer.Contains("new TIdTCPServer()") &&
                indyServer.Contains("Server.DefaultPort = 19777;") &&
                indyServer.Contains(
                    "Server.OnExecute = ServerExecute;") &&
                indyServer.Contains("Server.Active = true;") &&
                indyServer.Contains("Server.Active = false;"));

            // Indy: HTTP Get/Post, Request headers, ResponseCode.
            string indyHttp = Transpile(
                "program T;\n" +
                "var Http: TIdHTTP; s: string;\n" +
                "begin\n" +
                "  Http := TIdHTTP.Create(nil);\n" +
                "  Http.Request.UserAgent := 'museDelphi';\n" +
                "  Http.Request.Referer := 'http://example.com/';\n" +
                "  s := Http.Get('http://example.com/');\n" +
                "  s := Http.Post('http://example.com/', 'a=1');\n" +
                "  WriteLn(IntToStr(Http.ResponseCode));\n" +
                "end.\n");
            Check("indy: http get/post",
                indyHttp.Contains(
                    "s = Http.Get(\"http://example.com/\");") &&
                indyHttp.Contains(
                    "s = Http.Post(\"http://example.com/\", \"a=1\");"));
            Check("indy: http request/responsecode",
                indyHttp.Contains(
                    "Http.Request.UserAgent = \"museDelphi\";") &&
                indyHttp.Contains("Http.ResponseCode"));

            // Indy: FTP connect/list/get/put/changedir.
            string indyFtp = Transpile(
                "program T;\n" +
                "var Ftp: TIdFTP; Files: TStringList;\n" +
                "begin\n" +
                "  Ftp := TIdFTP.Create(nil);\n" +
                "  Ftp.Host := 'ftp.example.com';\n" +
                "  Ftp.Username := 'user';\n" +
                "  Ftp.Password := 'pass';\n" +
                "  Ftp.Connect;\n" +
                "  Ftp.ChangeDir('/pub');\n" +
                "  Files := TStringList.Create;\n" +
                "  Ftp.List(Files);\n" +
                "  Ftp.Get('a.txt', 'a.txt');\n" +
                "  Ftp.Put('b.txt', 'b.txt');\n" +
                "  Ftp.Disconnect;\n" +
                "end.\n");
            Check("indy: ftp connect/list",
                indyFtp.Contains("new TIdFTP()") &&
                indyFtp.Contains("Ftp.Connect();") &&
                indyFtp.Contains("Ftp.List(Files);"));
            Check("indy: ftp get/put/changedir",
                indyFtp.Contains("Ftp.ChangeDir(\"/pub\");") &&
                indyFtp.Contains("Ftp.Get(\"a.txt\", \"a.txt\");") &&
                indyFtp.Contains("Ftp.Put(\"b.txt\", \"b.txt\");"));

            // Indy: SMTP + TIdMessage.
            string indySmtp = Transpile(
                "program T;\n" +
                "var Smtp: TIdSMTP; Msg: TIdMessage;\n" +
                "begin\n" +
                "  Msg := TIdMessage.Create(nil);\n" +
                "  Msg.From.Address := 'me@example.com';\n" +
                "  Msg.Recipients.EMailAddresses := 'you@example.com';\n" +
                "  Msg.Subject := 'hi';\n" +
                "  Msg.Body.Add('body');\n" +
                "  Smtp := TIdSMTP.Create(nil);\n" +
                "  Smtp.Host := 'mail.example.com';\n" +
                "  Smtp.Connect;\n" +
                "  Smtp.Send(Msg);\n" +
                "  Smtp.Disconnect;\n" +
                "end.\n");
            Check("indy: message from/recipients/subject/body",
                indySmtp.Contains("new TIdMessage()") &&
                indySmtp.Contains(
                    "Msg.From.Address = \"me@example.com\";") &&
                indySmtp.Contains("Msg.Recipients.EMailAddresses = " +
                    "\"you@example.com\";") &&
                indySmtp.Contains("Msg.Subject = \"hi\";") &&
                indySmtp.Contains("Msg.Body.Add(\"body\");"));
            Check("indy: smtp connect/send",
                indySmtp.Contains("new TIdSMTP()") &&
                indySmtp.Contains("Smtp.Connect();") &&
                indySmtp.Contains("Smtp.Send(Msg);"));

            // Indy: POP3 check/retrieve/delete.
            string indyPop3 = Transpile(
                "program T;\n" +
                "var Pop3: TIdPOP3; Msg: TIdMessage; n: Integer;\n" +
                "begin\n" +
                "  Pop3 := TIdPOP3.Create(nil);\n" +
                "  Pop3.Host := 'mail.example.com';\n" +
                "  Pop3.Username := 'user';\n" +
                "  Pop3.Password := 'pass';\n" +
                "  Pop3.Connect;\n" +
                "  n := Pop3.CheckMessages;\n" +
                "  Msg := TIdMessage.Create(nil);\n" +
                "  Pop3.Retrieve(1, Msg);\n" +
                "  Pop3.Delete(1);\n" +
                "  Pop3.Disconnect;\n" +
                "end.\n");
            Check("indy: pop3 checkmessages/retrieve/delete",
                indyPop3.Contains("new TIdPOP3()") &&
                indyPop3.Contains("n = Pop3.CheckMessages();") &&
                indyPop3.Contains("Pop3.Retrieve(1, Msg);") &&
                indyPop3.Contains("Pop3.Delete(1);"));

            // Indy: SSL IOHandler assignment.
            string indySsl = Transpile(
                "program T;\n" +
                "var Client: TIdTCPClient;\n" +
                "  Ssl: TIdSSLIOHandlerSocketOpenSSL;\n" +
                "begin\n" +
                "  Ssl := TIdSSLIOHandlerSocketOpenSSL.Create(nil);\n" +
                "  Ssl.UseTLS := True;\n" +
                "  Client := TIdTCPClient.Create(nil);\n" +
                "  Client.IOHandler := Ssl;\n" +
                "end.\n");
            Check("indy: ssl iohandler assign",
                indySsl.Contains(
                    "new TIdSSLIOHandlerSocketOpenSSL()") &&
                indySsl.Contains("Ssl.UseTLS = true;") &&
                indySsl.Contains("Client.IOHandler = Ssl;"));

            // Indy: with-statement member qualification.
            string indyWith = Transpile(
                "program T;\n" +
                "var Client: TIdTCPClient; Server: TIdTCPServer;\n" +
                "begin\n" +
                "  with Client do\n" +
                "  begin\n" +
                "    Host := '127.0.0.1';\n" +
                "    Port := 19777;\n" +
                "    Connect;\n" +
                "  end;\n" +
                "  with Server do\n" +
                "  begin\n" +
                "    DefaultPort := 19777;\n" +
                "    Active := True;\n" +
                "  end;\n" +
                "end.\n");
            Check("indy: with client members qualified",
                indyWith.Contains(".Host = \"127.0.0.1\";") &&
                indyWith.Contains(".Port = 19777;") &&
                indyWith.Contains(".Connect();"));
            Check("indy: with server members qualified",
                indyWith.Contains(".DefaultPort = 19777;") &&
                indyWith.Contains(".Active = true;"));

            // DB: TClientDataSet schema + append/post.
            string dbClient = Transpile(
                "program T;\n" +
                "var DS: TClientDataSet;\n" +
                "begin\n" +
                "  DS := TClientDataSet.Create(nil);\n" +
                "  DS.FieldDefs.Add('Name', ftString, 50);\n" +
                "  DS.FieldDefs.Add('Age', ftInteger);\n" +
                "  DS.CreateDataSet;\n" +
                "  DS.Append;\n" +
                "  DS.FieldByName('Name').AsString := 'raven';\n" +
                "  DS.FieldByName('Age').AsInteger := 30;\n" +
                "  DS.Post;\n" +
                "end.\n");
            Check("db: clientdataset create/fielddefs",
                dbClient.Contains("new TClientDataSet()") &&
                dbClient.Contains(
                    "DS.FieldDefs.Add(\"Name\", TFieldType.ftString, 50);") &&
                dbClient.Contains("DS.CreateDataSet();"));
            Check("db: append/fieldbyname/post",
                dbClient.Contains("DS.Append();") &&
                dbClient.Contains(
                    "DS.FieldByName(\"Name\").AsString = \"raven\";") &&
                dbClient.Contains(
                    "DS.FieldByName(\"Age\").AsInteger = 30;") &&
                dbClient.Contains("DS.Post();"));

            // DB: navigation, Eof loop, Locate, Edit/Delete.
            string dbNav = Transpile(
                "program T;\n" +
                "var DS: TClientDataSet; n: Integer;\n" +
                "begin\n" +
                "  DS.First;\n" +
                "  while not DS.Eof do\n" +
                "  begin\n" +
                "    n := DS.FieldByName('Age').AsInteger;\n" +
                "    DS.Next;\n" +
                "  end;\n" +
                "  if DS.Locate('Name', 'muse') then\n" +
                "  begin\n" +
                "    DS.Edit;\n" +
                "    DS.FieldByName('Age').AsInteger := 11;\n" +
                "    DS.Post;\n" +
                "  end;\n" +
                "  n := DS.RecordCount;\n" +
                "  DS.Delete;\n" +
                "end.\n");
            Check("db: first/eof/next navigation",
                dbNav.Contains("DS.First();") &&
                dbNav.Contains("while ((!DS.Eof))") &&
                dbNav.Contains("DS.Next();"));
            Check("db: locate/edit/post/delete",
                dbNav.Contains("DS.Locate(\"Name\", \"muse\")") &&
                dbNav.Contains("DS.Edit();") &&
                dbNav.Contains("DS.Delete();") &&
                dbNav.Contains("n = DS.RecordCount;"));

            // DB: filter, state enum, fields collection.
            string dbFilter = Transpile(
                "program T;\n" +
                "var DS: TClientDataSet; s: string;\n" +
                "begin\n" +
                "  DS.Filter := 'Age >= 20';\n" +
                "  DS.Filtered := True;\n" +
                "  if DS.State = dsBrowse then\n" +
                "    s := DS.Fields[0].AsString;\n" +
                "  DS.DisableControls;\n" +
                "  DS.EnableControls;\n" +
                "end.\n");
            Check("db: filter/filtered",
                dbFilter.Contains("DS.Filter = \"Age >= 20\";") &&
                dbFilter.Contains("DS.Filtered = true;"));
            Check("db: state enum and fields index",
                dbFilter.Contains(
                    "(DS.State == TDataSetState.dsBrowse)") &&
                dbFilter.Contains("s = DS.Fields[0].AsString;") &&
                dbFilter.Contains("DS.DisableControls();"));

            // DB: ADO connection/query/parameters.
            string dbAdo = Transpile(
                "program T;\n" +
                "var Conn: TADOConnection; Q: TADOQuery; n: Integer;\n" +
                "begin\n" +
                "  Conn := TADOConnection.Create(nil);\n" +
                "  Conn.ConnectionString := 'Provider=SQLOLEDB;Data Source=db';\n" +
                "  Conn.Connected := True;\n" +
                "  Q := TADOQuery.Create(nil);\n" +
                "  Q.Connection := Conn;\n" +
                "  Q.SQL.Add('SELECT * FROM Users WHERE Id = :Id');\n" +
                "  Q.Parameters.ParamByName('Id').Value := 3;\n" +
                "  Q.Open;\n" +
                "  n := Q.RecordCount;\n" +
                "  Q.Close;\n" +
                "end.\n");
            Check("db: ado connection string/connected",
                dbAdo.Contains("new TADOConnection()") &&
                dbAdo.Contains("Conn.ConnectionString = ") &&
                dbAdo.Contains("Conn.Connected = true;"));
            Check("db: ado query sql/param/open",
                dbAdo.Contains("Q.Connection = Conn;") &&
                dbAdo.Contains("Q.SQL.Add(") &&
                dbAdo.Contains(
                    "Q.Parameters.ParamByName(\"Id\").Value = 3;") &&
                dbAdo.Contains("Q.Open();"));

            // DB: ADO table, ExecSQL, data source.
            string dbTable = Transpile(
                "program T;\n" +
                "var Tbl: TADOTable; Src: TDataSource; n: Integer;\n" +
                "begin\n" +
                "  Tbl := TADOTable.Create(nil);\n" +
                "  Tbl.TableName := 'Users';\n" +
                "  Tbl.Active := True;\n" +
                "  Src := TDataSource.Create(nil);\n" +
                "  Src.DataSet := Tbl;\n" +
                "  n := Tbl.ExecSQL;\n" +
                "end.\n");
            Check("db: ado table active/tablename",
                dbTable.Contains("Tbl.TableName = \"Users\";") &&
                dbTable.Contains("Tbl.Active = true;"));
            Check("db: datasource dataset and execsql",
                dbTable.Contains("Src.DataSet = Tbl;") &&
                dbTable.Contains("n = Tbl.ExecSQL();"));

            // DB: with-statement member qualification.
            string dbWith = Transpile(
                "program T;\n" +
                "var DS: TClientDataSet;\n" +
                "begin\n" +
                "  with DS do\n" +
                "  begin\n" +
                "    Append;\n" +
                "    FieldByName('Name').AsString := 'x';\n" +
                "    Post;\n" +
                "    First;\n" +
                "  end;\n" +
                "end.\n");
            Check("db: with dataset members qualified",
                dbWith.Contains(".Append();") &&
                dbWith.Contains(".FieldByName(\"Name\").AsString") &&
                dbWith.Contains(".Post();") &&
                dbWith.Contains(".First();"));

            // DB: generated code references the Db library.
            Check("db: using MuseDelphi.Db",
                dbWith.Contains("using MuseDelphi.Db;"));

            // Language batch 3: sets.
            string setCode = Transpile(
                "program T;\n" +
                "type TDay = (dMon, dTue, dWed, dThu, dFri, dSat, dSun);\n" +
                "  TDays = set of TDay;\n" +
                "var days, weekend: TDays; ok: Boolean;\n" +
                "begin\n" +
                "  days := [dMon, dWed..dFri];\n" +
                "  ok := dWed in days;\n" +
                "  Include(days, dSat);\n" +
                "  Exclude(days, dMon);\n" +
                "  weekend := [dSat, dSun];\n" +
                "  ok := days * weekend = [dSat];\n" +
                "  days := days + weekend - [dSun];\n" +
                "  ok := days <> [];\n" +
                "end.\n");
            Check("set: type alias maps to TSet",
                setCode.Contains(
                    "public static MuseDelphi.Runtime.TSet days"));
            Check("set: literal with range",
                setCode.Contains("new MuseDelphi.Runtime.TSet(") &&
                setCode.Contains("MuseDelphi.Runtime.TSet.Range(") &&
                setCode.Contains("TDay.dWed"));
            Check("set: in operator",
                setCode.Contains("days.Contains("));
            Check("set: include/exclude value semantics",
                setCode.Contains("days = days.With(") &&
                setCode.Contains("days = days.Without("));
            Check("set: intersect and equality",
                setCode.Contains("(days * weekend) =="));
            Check("set: union difference empty",
                setCode.Contains("((days + weekend) - ") &&
                setCode.Contains("!= new MuseDelphi.Runtime.TSet()"));

            string charSet = Transpile(
                "program T;\n" +
                "var letters: set of Char; ok: Boolean;\n" +
                "begin\n" +
                "  letters := ['a'..'z'];\n" +
                "  ok := 'm' in letters;\n" +
                "end.\n");
            Check("set: char range literal and in",
                charSet.Contains("TSet.Range(((int)'a'), ((int)'z'))") &&
                charSet.Contains("letters.Contains(((int)'m'))"));

            // Language batch 3: arrays.
            string arrayCode = Transpile(
                "program T;\n" +
                "const Scores: array[1..3] of Integer = (10, 20, 30);\n" +
                "var nums: array[1..5] of Integer;\n" +
                "  grid: array[0..1, 1..2] of Integer;\n" +
                "  names: array of string;\n" +
                "  i, n: Integer;\n" +
                "begin\n" +
                "  nums[1] := 9;\n" +
                "  n := nums[i] + Scores[2];\n" +
                "  grid[0, 1] := 7;\n" +
                "  n := Low(nums) + High(nums);\n" +
                "  SetLength(names, 3);\n" +
                "  names[0] := 'a';\n" +
                "  n := Length(names);\n" +
                "end.\n");
            Check("array: static decl allocated",
                arrayCode.Contains("public static int[] nums = new int[5];"));
            Check("array: index offset subtracted",
                arrayCode.Contains("nums[(1 - (1))] = 9;") &&
                arrayCode.Contains("nums[(i - (1))]") &&
                arrayCode.Contains("Scores[(2 - (1))]"));
            Check("array: multi-dim decl and index",
                arrayCode.Contains("public static int[,] grid = new int[2, 2];") &&
                arrayCode.Contains("grid[0, (1 - (1))] = 7;"));
            Check("array: low high static bounds",
                arrayCode.Contains("n = (1 + 5);"));
            Check("array: dynamic setlength and length",
                arrayCode.Contains(
                    "public static string[] names = new string[0];") &&
                arrayCode.Contains("System.Array.Resize(ref names, 3);") &&
                arrayCode.Contains("n = SysUtils.Length(names);"));
            Check("array: typed const readonly",
                arrayCode.Contains(
                    "public static readonly int[] Scores = " +
                    "new int[] { 10, 20, 30 };"));

            // Language batch 3: interfaces.
            string ifaceCode = Transpile(
                "program T;\n" +
                "type IGreeter = interface\n" +
                "    ['{7C4E2A10-3B5D-4E8F-9A01-0123456789AB}']\n" +
                "    function Greet: string;\n" +
                "    procedure Bump;\n" +
                "    function GetCount: Integer;\n" +
                "    property Count: Integer read GetCount;\n" +
                "  end;\n" +
                "  TGreeter = class(TInterfacedObject, IGreeter)\n" +
                "  private FCount: Integer;\n" +
                "  public\n" +
                "    function Greet: string;\n" +
                "    procedure Bump;\n" +
                "    function GetCount: Integer;\n" +
                "    property Count: Integer read GetCount;\n" +
                "  end;\n" +
                "var g: IGreeter; ok: Boolean; s: string;\n" +
                "function TGreeter.Greet: string;\n" +
                "begin Result := 'hi'; end;\n" +
                "procedure TGreeter.Bump;\n" +
                "begin FCount := FCount + 1; end;\n" +
                "function TGreeter.GetCount: Integer;\n" +
                "begin Result := FCount; end;\n" +
                "begin\n" +
                "  g := TGreeter.Create;\n" +
                "  g.Bump;\n" +
                "  s := g.Greet;\n" +
                "  ok := g is IGreeter;\n" +
                "  g := g as IGreeter;\n" +
                "  ok := Supports(g, IGreeter);\n" +
                "end.\n");
            Check("interface: declaration with property",
                ifaceCode.Contains("public interface IGreeter") &&
                ifaceCode.Contains("string Greet();") &&
                ifaceCode.Contains("int Count { get; }"));
            Check("interface: class implements",
                ifaceCode.Contains(
                    "public class TGreeter : " +
                    "MuseDelphi.Runtime.TInterfacedObject, IGreeter"));
            Check("interface: var assign and call",
                ifaceCode.Contains("g = new TGreeter();") &&
                ifaceCode.Contains("g.Bump();") &&
                ifaceCode.Contains("s = g.Greet();"));
            Check("interface: is as supports",
                ifaceCode.Contains("ok = (g is IGreeter);") &&
                ifaceCode.Contains("g = ((IGreeter)(g));"));

            // Language batch 3: Variant.
            string variantCode = Transpile(
                "program T;\n" +
                "var v: Variant; n: Integer; s: string; ok: Boolean;\n" +
                "begin\n" +
                "  v := 40;\n" +
                "  v := v + 2;\n" +
                "  s := VarToStr(v);\n" +
                "  v := 'hello';\n" +
                "  s := 'variant ' + v;\n" +
                "  v := 7;\n" +
                "  n := v;\n" +
                "  v := Null;\n" +
                "  ok := VarIsNull(v);\n" +
                "  ok := VarIsEmpty(v);\n" +
                "end.\n");
            Check("variant: type mapping and literal assign",
                variantCode.Contains(
                    "public static MuseDelphi.Runtime.Variant v;") &&
                variantCode.Contains("v = 40;"));
            Check("variant: arithmetic and VarToStr",
                variantCode.Contains("v = (v + 2);") &&
                variantCode.Contains("s = SysUtils.VarToStr(v);"));
            Check("variant: string concat",
                variantCode.Contains("s = (\"variant \" + v);"));
            Check("variant: typed assign cast",
                variantCode.Contains("n = (int)(v);"));
            Check("variant: null and checks",
                variantCode.Contains(
                    "v = MuseDelphi.Runtime.Variant.Null;") &&
                variantCode.Contains("ok = SysUtils.VarIsNull(v);") &&
                variantCode.Contains("ok = SysUtils.VarIsEmpty(v);"));

            // Form inheritance / frames / data modules. The base
            // form, frame and derived form live in different units,
            // joined through a ProjectContext like Compiler does.
            string baseSource =
                "unit BaseUnit;\n" +
                "interface\n" +
                "uses Forms, StdCtrls;\n" +
                "type\n" +
                "  TBaseForm = class(TForm)\n" +
                "    Label1: TLabel;\n" +
                "    Button1: TButton;\n" +
                "    procedure Button1Click(Sender: TObject);\n" +
                "  end;\n" +
                "var BaseForm: TBaseForm;\n" +
                "implementation\n" +
                "procedure TBaseForm.Button1Click(Sender: TObject);\n" +
                "begin Label1.Caption := 'base'; end;\n" +
                "end.\n";
            DfmNode baseDfm = DfmModel.Parse(
                "object BaseForm: TBaseForm\n" +
                "  Caption = 'Base form'\n" +
                "  object Label1: TLabel\n" +
                "    Left = 16\n    Top = 16\n" +
                "    Caption = 'Base label'\n  end\n" +
                "  object Button1: TButton\n" +
                "    Left = 16\n    Top = 48\n" +
                "    Caption = 'Base button'\n" +
                "    OnClick = Button1Click\n  end\n" +
                "end\n");
            string frameSource =
                "unit FrameUnit;\n" +
                "interface\n" +
                "uses Forms, StdCtrls;\n" +
                "type\n" +
                "  TInfoFrame = class(TFrame)\n" +
                "    FrameLabel: TLabel;\n" +
                "    FrameButton: TButton;\n" +
                "    procedure FrameButtonClick(Sender: TObject);\n" +
                "  end;\n" +
                "implementation\n" +
                "procedure TInfoFrame.FrameButtonClick(Sender: TObject);\n" +
                "begin FrameLabel.Caption := 'clicked'; end;\n" +
                "end.\n";
            DfmNode frameDfm = DfmModel.Parse(
                "object InfoFrame: TInfoFrame\n" +
                "  Left = 0\n  Top = 0\n  Width = 400\n  Height = 72\n" +
                "  object FrameLabel: TLabel\n" +
                "    Left = 8\n    Top = 8\n" +
                "    Caption = 'Frame label'\n  end\n" +
                "  object FrameButton: TButton\n" +
                "    Left = 8\n    Top = 32\n" +
                "    Caption = 'Frame button'\n" +
                "    OnClick = FrameButtonClick\n  end\n" +
                "end\n");
            string derivedSource =
                "unit MainUnit;\n" +
                "interface\n" +
                "uses Forms, StdCtrls, BaseUnit, FrameUnit;\n" +
                "type\n" +
                "  TMainForm = class(TBaseForm)\n" +
                "    Label1: TLabel;\n" +
                "    Button2: TButton;\n" +
                "    InfoFrame1: TInfoFrame;\n" +
                "    procedure FormCreate(Sender: TObject);\n" +
                "    procedure Button1Click(Sender: TObject);\n" +
                "    procedure NewClick(Sender: TObject);\n" +
                "  end;\n" +
                "var MainForm: TMainForm;\n" +
                "implementation\n" +
                "procedure TMainForm.FormCreate(Sender: TObject);\n" +
                "begin end;\n" +
                "procedure TMainForm.Button1Click(Sender: TObject);\n" +
                "begin Label1.Caption := 'derived'; end;\n" +
                "procedure TMainForm.NewClick(Sender: TObject);\n" +
                "begin end;\n" +
                "end.\n";
            DfmNode derivedDfm = DfmModel.Parse(
                "inherited MainForm: TMainForm\n" +
                "  Caption = 'Derived form'\n" +
                "  OnCreate = FormCreate\n" +
                "  inherited Label1: TLabel\n" +
                "    Caption = 'Derived label'\n  end\n" +
                "  inherited Button1: TButton\n" +
                "    OnClick = NewClick\n  end\n" +
                "  object Button2: TButton\n" +
                "    Left = 196\n    Top = 48\n" +
                "    Caption = 'New button'\n  end\n" +
                "  inline InfoFrame1: TInfoFrame\n" +
                "    Left = 16\n    Top = 128\n" +
                "    Width = 400\n    Height = 72\n" +
                "    inherited FrameLabel: TLabel\n" +
                "      Caption = 'Host frame label'\n    end\n" +
                "  end\n" +
                "end\n");
            var inheritContext = new ProjectContext();
            UnitNode baseUnit = new Parser(baseSource).ParseUnit();
            UnitNode frameUnit = new Parser(frameSource).ParseUnit();
            UnitNode derivedUnit = new Parser(derivedSource).ParseUnit();
            inheritContext.AddUnit(baseUnit, baseDfm);
            inheritContext.AddUnit(frameUnit, frameDfm);
            inheritContext.AddUnit(derivedUnit, derivedDfm);
            string baseCode = CodeGen.Generate(
                baseUnit, baseDfm, inheritContext);
            string frameCode = CodeGen.Generate(
                frameUnit, frameDfm, inheritContext);
            string derivedCode = CodeGen.Generate(
                derivedUnit, derivedDfm, inheritContext);
            Check("inherit: class keeps Delphi base",
                derivedCode.Contains(
                    "public class TMainForm : TBaseForm") &&
                derivedCode.Contains(
                    "this.Caption = \"Derived form\";"));
            Check("inherit: override without recreating",
                derivedCode.Contains(
                    "this.Label1.Caption = \"Derived label\";") &&
                !derivedCode.Contains("this.Label1 = new TLabel();") &&
                !derivedCode.Contains("this.Button1 = new TButton();"));
            Check("inherit: new control created and parented",
                derivedCode.Contains(
                    "this.Button2 = new TButton();") &&
                derivedCode.Contains(
                    "this.Controls.Add(this.Button2);"));
            Check("inherit: virtual base, override derived handler",
                baseCode.Contains(
                    "public virtual void Button1Click(object Sender)") &&
                derivedCode.Contains(
                    "public override void Button1Click(object Sender)"));
            Check("inherit: event rewired in derived DFM",
                derivedCode.Contains(
                    "this.Button1.OnClick = NewClick;"));
            Check("inherit: redeclared inherited field skipped",
                !derivedCode.Contains("public TLabel Label1;") &&
                derivedCode.Contains(
                    "// Label1: inherited field"));
            Check("inherit: OnCreate most-derived guard",
                derivedCode.Contains(
                    "if (GetType() == typeof(TMainForm) && " +
                    "OnCreate != null)"));
            Check("frame: class and own controls generated",
                frameCode.Contains(
                    "public class TInfoFrame : TFrame") &&
                frameCode.Contains(
                    "this.FrameLabel = new TLabel();") &&
                frameCode.Contains(
                    "this.Controls.Add(this.FrameButton);"));
            Check("frame: inline embed created and positioned",
                derivedCode.Contains(
                    "this.InfoFrame1 = new TInfoFrame();") &&
                derivedCode.Contains(
                    "this.Controls.Add(this.InfoFrame1);") &&
                derivedCode.Contains("this.InfoFrame1.Left = 16;"));
            Check("frame: inline child override through frame field",
                derivedCode.Contains(
                    "this.InfoFrame1.FrameLabel.Caption = " +
                    "\"Host frame label\";") &&
                !derivedCode.Contains(
                    "this.FrameLabel = new TLabel();"));

            // Data module: DB components in the DFM, DataSet
            // reference deferred until both components exist
            // (DataSource is declared before the dataset here).
            string dataModCode = Transpile(
                "unit DataModUnit;\n" +
                "interface\n" +
                "uses SysUtils, Classes, DB, DBClient;\n" +
                "type\n" +
                "  TDataModule1 = class(TDataModule)\n" +
                "    DataSource1: TDataSource;\n" +
                "    ClientDataSet1: TClientDataSet;\n" +
                "    procedure DataModuleCreate(Sender: TObject);\n" +
                "  end;\n" +
                "var DataModule1: TDataModule1;\n" +
                "implementation\n" +
                "procedure TDataModule1.DataModuleCreate(Sender: TObject);\n" +
                "begin end;\n" +
                "end.\n",
                DfmModel.Parse(
                    "object DataModule1: TDataModule1\n" +
                    "  Left = 200\n  Top = 120\n" +
                    "  OnCreate = DataModuleCreate\n" +
                    "  object DataSource1: TDataSource\n" +
                    "    DataSet = ClientDataSet1\n" +
                    "    Left = 24\n    Top = 64\n  end\n" +
                    "  object ClientDataSet1: TClientDataSet\n" +
                    "    Left = 24\n    Top = 16\n  end\n" +
                    "end\n"));
            Check("datamodule: components created, reference deferred",
                dataModCode.Contains(
                    "public class TDataModule1 : TDataModule") &&
                dataModCode.Contains(
                    "this.ClientDataSet1 = new TClientDataSet();") &&
                dataModCode.Contains(
                    "this.DataSource1.DataSet = " +
                    "this.ClientDataSet1;") &&
                dataModCode.IndexOf(
                    "this.DataSource1.DataSet =") >
                    dataModCode.IndexOf(
                        "this.ClientDataSet1 = new") &&
                !dataModCode.Contains("this.Left = 200;") &&
                !dataModCode.Contains("SuspendLayout"));

            // DB components on a form: SQL.Strings, Connection
            // reference, Active deferred after the connection.
            string dbFormCode = Transpile(
                "unit Unit1;\n" +
                "interface\n" +
                "uses Forms, DB, ADODB;\n" +
                "type\n" +
                "  TForm1 = class(TForm)\n" +
                "    ADOQuery1: TADOQuery;\n" +
                "    ADOConnection1: TADOConnection;\n" +
                "  end;\n" +
                "var Form1: TForm1;\n" +
                "implementation\n" +
                "end.\n",
                DfmModel.Parse(
                    "object Form1: TForm1\n" +
                    "  Caption = 'DB form'\n" +
                    "  object ADOQuery1: TADOQuery\n" +
                    "    Connection = ADOConnection1\n" +
                    "    SQL.Strings = (\n" +
                    "      'SELECT * FROM Users')\n" +
                    "    Active = True\n" +
                    "    Left = 24\n    Top = 16\n  end\n" +
                    "  object ADOConnection1: TADOConnection\n" +
                    "    ConnectionString = " +
                    "'Provider=SQLOLEDB;Data Source=db'\n" +
                    "    Connected = False\n" +
                    "    Left = 24\n    Top = 64\n  end\n" +
                    "end\n"));
            Check("db dfm: sql strings, connection before active",
                dbFormCode.Contains(
                    "this.ADOQuery1.SQL.Add(\"SELECT * FROM Users\");") &&
                dbFormCode.Contains(
                    "this.ADOQuery1.Connection = " +
                    "this.ADOConnection1;") &&
                dbFormCode.IndexOf("this.ADOQuery1.Active = true;") >
                    dbFormCode.IndexOf(
                        "this.ADOQuery1.Connection =") &&
                dbFormCode.IndexOf("this.ADOQuery1.Active = true;") >
                    dbFormCode.IndexOf(
                        "this.ADOConnection1.Connected = false;"));

            // Derived form with an inherited main menu: only the
            // newly added control shifts below the menu, inherited
            // controls were already shifted by the base form.
            var menuContext = new ProjectContext();
            UnitNode menuBaseUnit = new Parser(
                "unit BaseUnit;\n" +
                "interface\n" +
                "uses Forms, Menus, StdCtrls;\n" +
                "type\n" +
                "  TBaseForm = class(TForm)\n" +
                "    MainMenu1: TMainMenu;\n" +
                "    Button1: TButton;\n" +
                "  end;\n" +
                "var BaseForm: TBaseForm;\n" +
                "implementation\n" +
                "end.\n").ParseUnit();
            DfmNode menuBaseDfm = DfmModel.Parse(
                "object BaseForm: TBaseForm\n" +
                "  Caption = 'Base'\n" +
                "  object MainMenu1: TMainMenu\n" +
                "    object File1: TMenuItem\n" +
                "      Caption = 'File'\n    end\n  end\n" +
                "  object Button1: TButton\n" +
                "    Left = 16\n    Top = 16\n" +
                "    Caption = 'Base'\n  end\n" +
                "end\n");
            UnitNode menuDerivedUnit = new Parser(
                "unit MainUnit;\n" +
                "interface\n" +
                "uses Forms, StdCtrls, BaseUnit;\n" +
                "type\n" +
                "  TMainForm = class(TBaseForm)\n" +
                "    Button2: TButton;\n" +
                "  end;\n" +
                "var MainForm: TMainForm;\n" +
                "implementation\n" +
                "end.\n").ParseUnit();
            DfmNode menuDerivedDfm = DfmModel.Parse(
                "inherited MainForm: TMainForm\n" +
                "  Height = 300\n" +
                "  inherited MainMenu1: TMainMenu\n  end\n" +
                "  object Button2: TButton\n" +
                "    Left = 16\n    Top = 48\n" +
                "    Caption = 'New'\n  end\n" +
                "end\n");
            menuContext.AddUnit(menuBaseUnit, menuBaseDfm);
            menuContext.AddUnit(menuDerivedUnit, menuDerivedDfm);
            string menuDerivedCode = CodeGen.Generate(
                menuDerivedUnit, menuDerivedDfm, menuContext);
            Check("inherit: menu offset only for new controls",
                menuDerivedCode.Contains(
                    "this.Button2.Top += menuHeight;") &&
                menuDerivedCode.Contains(
                    "this.Height += menuHeight;") &&
                !menuDerivedCode.Contains(
                    "foreach (System.Windows.Forms.Control c"));

            // Grid/tree/list/DB controls: DFM creation, deferred
            // DataSource reference (dotted, through a data module
            // global), Options/ViewStyle mapping, code usage.
            string gridCode = Transpile(
                "unit Unit1;\n" +
                "interface\n" +
                "uses SysUtils, Forms, StdCtrls, Grids, DBGrids, " +
                "ComCtrls, DBCtrls;\n" +
                "type\n" +
                "  TForm1 = class(TForm)\n" +
                "    StringGrid1: TStringGrid;\n" +
                "    DrawGrid1: TDrawGrid;\n" +
                "    DBGrid1: TDBGrid;\n" +
                "    DBNavigator1: TDBNavigator;\n" +
                "    DBEdit1: TDBEdit;\n" +
                "    DBText1: TDBText;\n" +
                "    TreeView1: TTreeView;\n" +
                "    ListView1: TListView;\n" +
                "    Label1: TLabel;\n" +
                "    procedure FormCreate(Sender: TObject);\n" +
                "    procedure StringGrid1SelectCell(Sender: TObject; " +
                "ACol, ARow: Integer; var CanSelect: Boolean);\n" +
                "    procedure TreeView1Change(Sender: TObject; " +
                "Node: TTreeNode);\n" +
                "  end;\n" +
                "var Form1: TForm1;\n" +
                "implementation\n" +
                "{$R *.dfm}\n" +
                "procedure TForm1.FormCreate(Sender: TObject);\n" +
                "var root: TTreeNode; item: TListItem;\n" +
                "begin\n" +
                "  StringGrid1.Cells[1, 1] := 'raven';\n" +
                "  Label1.Caption := StringGrid1.Cells[1, 1];\n" +
                "  with StringGrid1 do\n" +
                "  begin\n" +
                "    ColCount := 3;\n" +
                "    Cells[0, 0] := 'x';\n" +
                "  end;\n" +
                "  root := TreeView1.Items.Add(nil, 'Fruit');\n" +
                "  TreeView1.Items.AddChild(root, 'Apple');\n" +
                "  Label1.Caption := TreeView1.Selected.Text;\n" +
                "  ListView1.Columns.Add;\n" +
                "  item := ListView1.Items.Add;\n" +
                "  item.Caption := 'raven';\n" +
                "  item.SubItems.Add('30');\n" +
                "  Label1.Caption := ListView1.Selected.Caption;\n" +
                "end;\n" +
                "procedure TForm1.StringGrid1SelectCell(Sender: TObject; " +
                "ACol, ARow: Integer; var CanSelect: Boolean);\n" +
                "begin\n" +
                "  Label1.Caption := IntToStr(ACol);\n" +
                "end;\n" +
                "procedure TForm1.TreeView1Change(Sender: TObject; " +
                "Node: TTreeNode);\n" +
                "begin\n" +
                "  Label1.Caption := Node.Text;\n" +
                "end;\n" +
                "end.\n",
                DfmModel.Parse(
                    "object Form1: TForm1\n" +
                    "  Caption = 'Grids'\n" +
                    "  OnCreate = FormCreate\n" +
                    "  object StringGrid1: TStringGrid\n" +
                    "    Left = 16\n    Top = 16\n" +
                    "    Width = 320\n    Height = 160\n" +
                    "    ColCount = 4\n    RowCount = 5\n" +
                    "    FixedCols = 1\n    FixedRows = 1\n" +
                    "    Options = [goFixedVertLine, goEditing]\n" +
                    "    OnSelectCell = StringGrid1SelectCell\n" +
                    "  end\n" +
                    "  object DrawGrid1: TDrawGrid\n" +
                    "    Left = 16\n    Top = 192\n" +
                    "    ColCount = 3\n    RowCount = 3\n" +
                    "  end\n" +
                    "  object DBGrid1: TDBGrid\n" +
                    "    Left = 16\n    Top = 216\n" +
                    "    Width = 480\n    Height = 160\n" +
                    "    DataSource = DataModule1.DataSource1\n" +
                    "  end\n" +
                    "  object DBNavigator1: TDBNavigator\n" +
                    "    Left = 16\n    Top = 384\n" +
                    "    DataSource = DataModule1.DataSource1\n" +
                    "    VisibleButtons = [nbFirst, nbPrior, nbNext, " +
                    "nbLast]\n" +
                    "  end\n" +
                    "  object DBEdit1: TDBEdit\n" +
                    "    Left = 512\n    Top = 216\n" +
                    "    DataField = 'Name'\n" +
                    "    DataSource = DataModule1.DataSource1\n" +
                    "  end\n" +
                    "  object DBText1: TDBText\n" +
                    "    Left = 512\n    Top = 248\n" +
                    "    DataField = 'Age'\n" +
                    "    DataSource = DataModule1.DataSource1\n" +
                    "  end\n" +
                    "  object TreeView1: TTreeView\n" +
                    "    Left = 400\n    Top = 16\n" +
                    "    OnChange = TreeView1Change\n" +
                    "  end\n" +
                    "  object ListView1: TListView\n" +
                    "    Left = 592\n    Top = 16\n" +
                    "    ViewStyle = vsReport\n" +
                    "  end\n" +
                    "  object Label1: TLabel\n" +
                    "    Left = 16\n    Top = 184\n" +
                    "    Caption = 'x'\n" +
                    "  end\n" +
                    "end\n"));
            Check("grid: stringgrid created with counts and fixed",
                gridCode.Contains(
                    "this.StringGrid1 = new TStringGrid();") &&
                gridCode.Contains("this.StringGrid1.ColCount = 4;") &&
                gridCode.Contains("this.StringGrid1.RowCount = 5;") &&
                gridCode.Contains("this.StringGrid1.FixedCols = 1;") &&
                gridCode.Contains("this.StringGrid1.FixedRows = 1;") &&
                gridCode.Contains(
                    "this.Controls.Add(this.StringGrid1);"));
            Check("grid: options goEditing maps to ReadOnly false",
                gridCode.Contains("this.StringGrid1.ReadOnly = false;"));
            Check("grid: drawgrid created",
                gridCode.Contains("this.DrawGrid1 = new TDrawGrid();") &&
                gridCode.Contains("this.DrawGrid1.ColCount = 3;"));
            Check("grid: cells assign and read",
                gridCode.Contains(
                    "StringGrid1.Cells[1, 1] = \"raven\";") &&
                gridCode.Contains("StringGrid1.Cells[1, 1]"));
            Check("grid: with members qualified",
                gridCode.Contains(".ColCount = 3;") &&
                gridCode.Contains(".Cells[0, 0] = \"x\";"));
            Check("grid: OnSelectCell wiring and ref handler",
                gridCode.Contains(
                    "this.StringGrid1.OnSelectCell = " +
                    "StringGrid1SelectCell;") &&
                gridCode.Contains("ref bool CanSelect"));
            Check("dbgrid: created, dotted DataSource deferred",
                gridCode.Contains("this.DBGrid1 = new TDBGrid();") &&
                gridCode.Contains(
                    "this.DBGrid1.DataSource = " +
                    "DataModule1.DataSource1;") &&
                gridCode.IndexOf("this.DBGrid1.DataSource =") >
                    gridCode.IndexOf("this.DBGrid1 = new TDBGrid();"));
            Check("dbctl: dbedit/dbtext datafield and datasource",
                gridCode.Contains(
                    "this.DBEdit1.DataField = \"Name\";") &&
                gridCode.Contains(
                    "this.DBText1.DataField = \"Age\";") &&
                gridCode.Contains(
                    "this.DBEdit1.DataSource = " +
                    "DataModule1.DataSource1;"));
            Check("dbctl: dbnavigator visiblebuttons kept",
                gridCode.Contains(
                    "this.DBNavigator1 = new TDBNavigator();") &&
                gridCode.Contains("this.DBNavigator1.VisibleButtons ="));
            Check("tree: add/addchild and selected text",
                gridCode.Contains(
                    "TreeView1.Items.Add(null, \"Fruit\")") &&
                gridCode.Contains(
                    "TreeView1.Items.AddChild(root, \"Apple\")") &&
                gridCode.Contains("TreeView1.Selected.Text"));
            Check("tree: OnChange wiring with node handler",
                gridCode.Contains(
                    "this.TreeView1.OnChange = TreeView1Change;") &&
                gridCode.Contains("TTreeNode Node"));
            Check("list: columns/items add, subitems, selected",
                gridCode.Contains("ListView1.Columns.Add();") &&
                gridCode.Contains("item = ListView1.Items.Add();") &&
                gridCode.Contains("item.SubItems.Add(\"30\")") &&
                gridCode.Contains("ListView1.Selected.Caption"));
            Check("list: ViewStyle ident kept as string",
                gridCode.Contains(
                    "this.ListView1.ViewStyle = \"vsReport\";"));
            Check("grid: designer catalog has grid controls",
                ControlCatalog.Find("TStringGrid") != null &&
                ControlCatalog.Find("TDBGrid") != null &&
                ControlCatalog.Find("TTreeView") != null &&
                ControlCatalog.Find("TListView") != null);

            // Whole project: the .dpr lists only the data module
            // and main unit; BaseUnit/FrameUnit are found next to
            // MainUnit through its uses clause. The main form
            // reaches the dataset through the data module global.
            string inheritDir = Path.Combine(Path.GetTempPath(),
                "musedelphi-inherit-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(inheritDir);
            try
            {
                File.WriteAllText(Path.Combine(inheritDir, "BaseUnit.pas"),
                    baseSource);
                File.WriteAllText(Path.Combine(inheritDir, "BaseUnit.dfm"),
                    "object BaseForm: TBaseForm\n" +
                    "  Caption = 'Base form'\n" +
                    "  object Label1: TLabel\n" +
                    "    Left = 16\n    Top = 16\n" +
                    "    Caption = 'Base label'\n  end\n" +
                    "  object Button1: TButton\n" +
                    "    Left = 16\n    Top = 48\n" +
                    "    Caption = 'Base button'\n" +
                    "    OnClick = Button1Click\n  end\nend\n");
                File.WriteAllText(Path.Combine(inheritDir, "FrameUnit.pas"),
                    frameSource);
                File.WriteAllText(Path.Combine(inheritDir, "FrameUnit.dfm"),
                    "object InfoFrame: TInfoFrame\n" +
                    "  Width = 400\n  Height = 72\n" +
                    "  object FrameLabel: TLabel\n" +
                    "    Left = 8\n    Top = 8\n" +
                    "    Caption = 'Frame label'\n  end\nend\n");
                File.WriteAllText(
                    Path.Combine(inheritDir, "DataModUnit.pas"),
                    "unit DataModUnit;\n" +
                    "interface\n" +
                    "uses SysUtils, Classes, DB, DBClient;\n" +
                    "type\n" +
                    "  TDataModule1 = class(TDataModule)\n" +
                    "    ClientDataSet1: TClientDataSet;\n" +
                    "  end;\n" +
                    "var DataModule1: TDataModule1;\n" +
                    "implementation\n" +
                    "end.\n");
                File.WriteAllText(
                    Path.Combine(inheritDir, "DataModUnit.dfm"),
                    "object DataModule1: TDataModule1\n" +
                    "  object ClientDataSet1: TClientDataSet\n" +
                    "    Left = 24\n    Top = 16\n  end\nend\n");
                File.WriteAllText(Path.Combine(inheritDir, "MainUnit.pas"),
                    "unit MainUnit;\n" +
                    "interface\n" +
                    "uses Forms, StdCtrls, BaseUnit, FrameUnit, " +
                    "DataModUnit;\n" +
                    "type\n" +
                    "  TMainForm = class(TBaseForm)\n" +
                    "    DataLabel: TLabel;\n" +
                    "    InfoFrame1: TInfoFrame;\n" +
                    "    procedure FormCreate(Sender: TObject);\n" +
                    "  end;\n" +
                    "var MainForm: TMainForm;\n" +
                    "implementation\n" +
                    "procedure TMainForm.FormCreate(Sender: TObject);\n" +
                    "begin\n" +
                    "  DataLabel.Caption := " +
                    "DataModule1.ClientDataSet1." +
                    "FieldByName('Name').AsString;\n" +
                    "end;\n" +
                    "end.\n");
                File.WriteAllText(Path.Combine(inheritDir, "MainUnit.dfm"),
                    "inherited MainForm: TMainForm\n" +
                    "  Caption = 'Derived form'\n" +
                    "  OnCreate = FormCreate\n" +
                    "  object DataLabel: TLabel\n" +
                    "    Left = 16\n    Top = 92\n" +
                    "    Caption = 'Data'\n  end\n" +
                    "  inline InfoFrame1: TInfoFrame\n" +
                    "    Left = 16\n    Top = 128\n  end\nend\n");
                string inheritDpr = Path.Combine(inheritDir, "Inherit.dpr");
                File.WriteAllText(inheritDpr,
                    "program Inherit;\n" +
                    "uses\n" +
                    "  Forms,\n" +
                    "  DataModUnit in 'DataModUnit.pas' " +
                    "{DataModule1: TDataModule},\n" +
                    "  MainUnit in 'MainUnit.pas' {MainForm};\n" +
                    "begin\n" +
                    "  Application.Initialize;\n" +
                    "  Application.CreateForm(TDataModule1, " +
                    "DataModule1);\n" +
                    "  Application.CreateForm(TMainForm, MainForm);\n" +
                    "  Application.Run;\n" +
                    "end.\n");
                CompileResult inheritResult =
                    MuseDelphi.Compiler.Core.Compiler.CompileProject(
                        inheritDpr, Path.Combine(inheritDir, "out"),
                        new CompilerOptions { EmitCs = true });
                string inheritMain = File.ReadAllText(Path.Combine(
                    inheritDir, "out", "obj", "MainUnit.cs"));
                string inheritProgram = File.ReadAllText(Path.Combine(
                    inheritDir, "out", "obj", "Inherit.cs"));
                Check("compiler: sibling ancestor/frame units discovered",
                    File.Exists(Path.Combine(
                        inheritDir, "out", "obj", "BaseUnit.cs")) &&
                    File.Exists(Path.Combine(
                        inheritDir, "out", "obj", "FrameUnit.cs")) &&
                    inheritResult.Messages.Count == 1);
                Check("datamodule: CreateForm and cross-unit reference",
                    inheritProgram.Contains(
                        "Application.CreateForm<TDataModule1>" +
                        "(out DataModule1);") &&
                    inheritMain.Contains("using static DataModUnit;") &&
                    inheritMain.Contains(
                        "DataModule1.ClientDataSet1.FieldByName"));
            }
            finally
            {
                try { Directory.Delete(inheritDir, true); } catch { }
            }

            // Third-party shims (musedelphic.shims.json): a mapped
            // Delphi class generates its C# shim type in the DFM
            // code and in field types; unmapped classes keep the
            // TODO comment; a malformed declaration warns and is
            // ignored.
            {
                var shimMessages = new List<string>();
                ShimSet shimSet = ShimSet.Parse(
                    "{\"shims\": [" +
                    "{\"delphiClass\": \"TSpinEdit\", " +
                    "\"csharpType\": \"MuseDelphi.Shims.Samples.TSpinEdit\", " +
                    "\"unit\": \"Spin\"}, " +
                    "{\"delphiClass\": \"TCalendar\", " +
                    "\"csharpType\": \"MuseDelphi.Shims.Samples.TCalendar\", " +
                    "\"unit\": \"Calendar\"}, " +
                    "{\"delphiClass\": \"TSerialPort\", " +
                    "\"csharpType\": \"Acme.Shims.TSerialPort\", " +
                    "\"visual\": false}]}",
                    Path.GetTempPath(), shimMessages);
                Check("shim: json mappings parsed",
                    shimSet.Mappings.Count == 3 &&
                    shimSet.Find("tspinedit").CSharpType ==
                        "MuseDelphi.Shims.Samples.TSpinEdit" &&
                    shimSet.Find("TSerialPort").Visual == false &&
                    shimMessages.Count == 0);

                var badMessages = new List<string>();
                ShimSet badSet = ShimSet.Parse(
                    "{\"nope\": []}", Path.GetTempPath(), badMessages);
                Check("shim: malformed declaration warns and is ignored",
                    badSet.IsEmpty && badMessages.Count == 1 &&
                    badMessages[0].Contains("warning"));

                var shimContext = new ProjectContext();
                shimContext.Shims = shimSet;
                string shimUnit =
                    "unit MainUnit;\n" +
                    "interface\n" +
                    "uses SysUtils, Classes, Controls, Forms, Spin, Calendar;\n" +
                    "type\n" +
                    "  TMainForm = class(TForm)\n" +
                    "    SpinEdit1: TSpinEdit;\n" +
                    "    Calendar1: TCalendar;\n" +
                    "    SerialPort1: TSerialPort;\n" +
                    "    procedure SpinEdit1Change(Sender: TObject);\n" +
                    "    procedure FormCreate(Sender: TObject);\n" +
                    "  end;\n" +
                    "var MainForm: TMainForm;\n" +
                    "implementation\n" +
                    "{$R *.dfm}\n" +
                    "procedure TMainForm.SpinEdit1Change(Sender: TObject);\n" +
                    "begin\n" +
                    "end;\n" +
                    "procedure TMainForm.FormCreate(Sender: TObject);\n" +
                    "begin\n" +
                    "  with SpinEdit1 do Value := 3;\n" +
                    "end;\n" +
                    "end.\n";
                string shimDfmText =
                    "object MainForm: TMainForm\n" +
                    "  Left = 200\n" +
                    "  Top = 120\n" +
                    "  Width = 420\n" +
                    "  Height = 320\n" +
                    "  Caption = 'Shims'\n" +
                    "  OnCreate = FormCreate\n" +
                    "  object SpinEdit1: TSpinEdit\n" +
                    "    Left = 16\n" +
                    "    Top = 16\n" +
                    "    Width = 121\n" +
                    "    Height = 22\n" +
                    "    MaxValue = 10\n" +
                    "    MinValue = 0\n" +
                    "    Value = 5\n" +
                    "    OnChange = SpinEdit1Change\n" +
                    "  end\n" +
                    "  object Calendar1: TCalendar\n" +
                    "    Left = 16\n" +
                    "    Top = 56\n" +
                    "    Width = 227\n" +
                    "    Height = 160\n" +
                    "    Day = 17\n" +
                    "    Month = 12\n" +
                    "    Year = 2026\n" +
                    "    StartOfWeek = dowMonday\n" +
                    "  end\n" +
                    "  object SerialPort1: TSerialPort\n" +
                    "    Left = 300\n" +
                    "    Top = 16\n" +
                    "  end\n" +
                    "  object Widget1: TUnknownWidget\n" +
                    "    Left = 16\n" +
                    "    Top = 240\n" +
                    "  end\n" +
                    "end\n";
                UnitNode shimParsed = new Parser(shimUnit).ParseUnit();
                shimContext.AddUnit(shimParsed,
                    DfmModel.Parse(shimDfmText));
                string shimCode = CodeGen.Generate(shimParsed,
                    DfmModel.Parse(shimDfmText), shimContext);
                Check("shim: dfm component created as shim type",
                    shimCode.Contains("this.SpinEdit1 = new " +
                        "MuseDelphi.Shims.Samples.TSpinEdit();") &&
                    shimCode.Contains(
                        "this.Controls.Add(this.SpinEdit1);") &&
                    shimCode.Contains("this.Calendar1 = new " +
                        "MuseDelphi.Shims.Samples.TCalendar();"));
                Check("shim: dfm properties and event mapped",
                    shimCode.Contains("this.SpinEdit1.MaxValue = 10;") &&
                    shimCode.Contains("this.SpinEdit1.Value = 5;") &&
                    shimCode.Contains("this.SpinEdit1.OnChange = " +
                        "SpinEdit1Change;") &&
                    shimCode.Contains("this.Calendar1.Day = 17;") &&
                    shimCode.Contains("this.Calendar1.StartOfWeek = " +
                        "\"dowMonday\";"));
                Check("shim: field type mapped",
                    shimCode.Contains("public " +
                        "MuseDelphi.Shims.Samples.TSpinEdit SpinEdit1;") &&
                    shimCode.Contains("public " +
                        "MuseDelphi.Shims.Samples.TCalendar Calendar1;"));
                Check("shim: non-visual created but not parented",
                    shimCode.Contains("this.SerialPort1 = new " +
                        "Acme.Shims.TSerialPort();") &&
                    !shimCode.Contains(
                        "Controls.Add(this.SerialPort1)") &&
                    !shimCode.Contains("this.SerialPort1.Left"));
                Check("shim: unmapped component stays TODO",
                    shimCode.Contains("// TODO museDelphi: " +
                        "unsupported component Widget1: " +
                        "TUnknownWidget"));
                Check("shim: with member qualified",
                    shimCode.Contains("_with0.Value = 3;"));

                // A class declared in the project wins over a shim
                // mapping of the same name.
                string ownUnit =
                    "unit OwnUnit;\n" +
                    "interface\n" +
                    "type\n" +
                    "  TSpinEdit = class(TObject)\n" +
                    "  end;\n" +
                    "  THolder = class(TObject)\n" +
                    "    Spin: TSpinEdit;\n" +
                    "  end;\n" +
                    "implementation\n" +
                    "end.\n";
                UnitNode ownParsed = new Parser(ownUnit).ParseUnit();
                var ownContext = new ProjectContext();
                ownContext.Shims = shimSet;
                ownContext.AddUnit(ownParsed, null);
                string ownCode = CodeGen.Generate(
                    ownParsed, null, ownContext);
                Check("shim: project class wins over mapping",
                    ownCode.Contains("public TSpinEdit Spin;") &&
                    !ownCode.Contains(
                        "MuseDelphi.Shims.Samples.TSpinEdit Spin"));
            }

            // Shim reference lands in the generated .csproj.
            string shimDir = Path.Combine(Path.GetTempPath(),
                "musedelphi-conformance-shims-" +
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(shimDir);
            try
            {
                File.WriteAllText(Path.Combine(shimDir, "MainUnit.pas"),
                    "unit MainUnit;\n" +
                    "interface\n" +
                    "uses Classes, Controls, Forms, Spin;\n" +
                    "type\n" +
                    "  TMainForm = class(TForm)\n" +
                    "    SpinEdit1: TSpinEdit;\n" +
                    "  end;\n" +
                    "var MainForm: TMainForm;\n" +
                    "implementation\n" +
                    "{$R *.dfm}\n" +
                    "end.\n");
                File.WriteAllText(Path.Combine(shimDir, "MainUnit.dfm"),
                    "object MainForm: TMainForm\n" +
                    "  Caption = 'Shims'\n" +
                    "  object SpinEdit1: TSpinEdit\n" +
                    "    Left = 16\n" +
                    "    Top = 16\n" +
                    "    Value = 5\n" +
                    "  end\n" +
                    "end\n");
                File.WriteAllText(Path.Combine(shimDir, "Shims.dpr"),
                    "program Shims;\n" +
                    "uses Forms, MainUnit in 'MainUnit.pas' {MainForm};\n" +
                    "begin\n" +
                    "  Application.Initialize;\n" +
                    "  Application.CreateForm(TMainForm, MainForm);\n" +
                    "  Application.Run;\n" +
                    "end.\n");
                File.WriteAllText(
                    Path.Combine(shimDir, "Acme.Shims.csproj"),
                    "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>\n");
                File.WriteAllText(
                    Path.Combine(shimDir, "musedelphic.shims.json"),
                    "{\"shims\": [{\"delphiClass\": \"TSpinEdit\", " +
                    "\"csharpType\": \"Acme.Shims.TSpinEdit\", " +
                    "\"reference\": \"Acme.Shims.csproj\", " +
                    "\"unit\": \"Spin\"}]}\n");
                CompileResult shimResult =
                    MuseDelphi.Compiler.Core.Compiler.CompileProject(
                        Path.Combine(shimDir, "Shims.dpr"),
                        Path.Combine(shimDir, "out"),
                        new CompilerOptions { EmitCs = true });
                string shimCsproj = File.ReadAllText(
                    shimResult.ProjectFile);
                string shimMain = File.ReadAllText(Path.Combine(
                    shimDir, "out", "obj", "MainUnit.cs"));
                Check("shim: csproj reference and loaded message",
                    shimCsproj.Contains("<ProjectReference Include=\"" +
                        Path.Combine(shimDir, "Acme.Shims.csproj") +
                        "\" />") &&
                    shimMain.Contains(
                        "new Acme.Shims.TSpinEdit()") &&
                    shimResult.Messages.Exists(
                        m => m.Contains("shims: loaded 1")));
            }
            finally
            {
                try { Directory.Delete(shimDir, true); } catch { }
            }

            // Hybrid .NET syntax: uses System.*, generics,
            // static .NET calls, DotNet.Call escape hatch.
            {
                string hybrid = Transpile(
                    "program Hybrid;\n" +
                    "{$APPTYPE CONSOLE}\n" +
                    "uses SysUtils, System.Text, System.IO, " +
                    "Generics.Collections;\n" +
                    "type TNames = TList<string>;\n" +
                    "var names: TList<string>; ages: Dictionary<string, Integer>;\n" +
                    "    grid: TList<TList<Integer>>; aliasNames: TNames;\n" +
                    "    m: Integer; sb: System.Text.StringBuilder;\n" +
                    "begin\n" +
                    "  names := TList<string>.Create;\n" +
                    "  names.Add('raven');\n" +
                    "  ages := Dictionary<string, Integer>.Create;\n" +
                    "  ages.Add('raven', 30);\n" +
                    "  m := System.Math.Max(3, 7);\n" +
                    "  m := DotNet.Call('System.Math.Min', 3, 7);\n" +
                    "  DotNet.Call('System.Console.WriteLine', 'hi');\n" +
                    "  WriteLn(names[0] + IntToStr(names.Count) + " +
                    "IntToStr(ages['raven']));\n" +
                    "  WriteLn(IntToStr(System.DateTime.Now.Year));\n" +
                    "  sb := System.Text.StringBuilder.Create;\n" +
                    "  with names do Add('muse');\n" +
                    "end.\n");
                Check("hybrid: uses System.* becomes using",
                    hybrid.Contains("using System.Text;") &&
                    hybrid.Contains("using System.IO;"));
                Check("hybrid: generic list declaration",
                    hybrid.Contains(
                        "System.Collections.Generic.List<string> names"));
                Check("hybrid: generic dictionary declaration",
                    hybrid.Contains(
                        "System.Collections.Generic.Dictionary<string, int> ages"));
                Check("hybrid: nested generic declaration",
                    hybrid.Contains(
                        "System.Collections.Generic.List<" +
                        "System.Collections.Generic.List<int>> grid"));
                Check("hybrid: generic alias resolves",
                    hybrid.Contains(
                        "System.Collections.Generic.List<string> aliasNames"));
                Check("hybrid: generic Create and Add args",
                    hybrid.Contains(
                        "names = new System.Collections.Generic.List<string>();") &&
                    hybrid.Contains("names.Add(\"raven\");") &&
                    !hybrid.Contains("Add()("));
                Check("hybrid: indexer and Count",
                    hybrid.Contains("names[0]") &&
                    hybrid.Contains("names.Count") &&
                    hybrid.Contains("ages[\"raven\"]"));
                Check("hybrid: static .NET call and member",
                    hybrid.Contains("m = System.Math.Max(3, 7);") &&
                    hybrid.Contains("System.DateTime.Now.Year") &&
                    !hybrid.Contains("Now()"));
                Check("hybrid: DotNet.Call becomes direct call",
                    hybrid.Contains("m = System.Math.Min(3, 7);") &&
                    hybrid.Contains(
                        "System.Console.WriteLine(\"hi\");") &&
                    !hybrid.Contains("DotNet.Call"));
                Check("hybrid: dotted .NET Create",
                    hybrid.Contains(
                        "sb = new System.Text.StringBuilder();"));
                Check("hybrid: with generic collection member",
                    hybrid.Contains(".Add(\"muse\");"));

                string hybridBad = Transpile(
                    "program T;\n" +
                    "uses SysUtils, Foo.Bar, System.SysUtils;\n" +
                    "var x, a, b, c: Integer; target: string;\n" +
                    "begin\n" +
                    "  x := DotNet.Call(target, 1);\n" +
                    "  DotNet.Call(target);\n" +
                    "  if a < b then x := 1;\n" +
                    "  if (a < b) and (c > a) then x := 2;\n" +
                    "end.\n");
                Check("hybrid: dotted non-System uses ignored",
                    hybridBad.Contains(
                        "// museDelphi: dotted uses 'Foo.Bar' ignored") &&
                    !hybridBad.Contains("using Foo.Bar;") &&
                    !hybridBad.Contains("using System.SysUtils;"));
                Check("hybrid: DotNet.Call non-literal TODO",
                    hybridBad.Contains(
                        "TODO museDelphi: DotNet.Call needs a " +
                        "string literal target") &&
                    !hybridBad.Contains("DotNet.Call("));
                Check("hybrid: comparisons not generic types",
                    hybridBad.Contains("if ((a < b))") &&
                    hybridBad.Contains("(c > a)"));
            }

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
