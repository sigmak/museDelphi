unit Unit1;

interface

uses
  Windows, Messages, SysUtils, Classes, Graphics, Controls, Forms,
  Dialogs, StdCtrls, ExtCtrls, ComCtrls, Menus;

type
  TForm1 = class(TForm)
    MainMenu1: TMainMenu;
    File1: TMenuItem;
    Exit1: TMenuItem;
    Help1: TMenuItem;
    About1: TMenuItem;
    GroupBox1: TGroupBox;
    RadioButton1: TRadioButton;
    RadioButton2: TRadioButton;
    ComboBox1: TComboBox;
    ListBox1: TListBox;
    ProgressBar1: TProgressBar;
    Button1: TButton;
    Label1: TLabel;
    Timer1: TTimer;
    procedure Button1Click(Sender: TObject);
    procedure Exit1Click(Sender: TObject);
    procedure About1Click(Sender: TObject);
    procedure Timer1Timer(Sender: TObject);
  private
    { Private declarations }
  public
    { Public declarations }
  end;

var
  Form1: TForm1;

implementation

{$R *.dfm}

procedure TForm1.Button1Click(Sender: TObject);
var
  s: string;
begin
  if RadioButton1.Checked then
    s := 'Fast'
  else
    s := 'Slow';
  Label1.Caption := s + ' / ' + ComboBox1.Text;
  if ListBox1.ItemIndex >= 0 then
    Label1.Caption := Label1.Caption + ' / ' +
      ListBox1.Items[ListBox1.ItemIndex];
  ProgressBar1.Position := ProgressBar1.Position + 10;
  if ProgressBar1.Position >= 100 then
    ProgressBar1.Position := 0;
end;

procedure TForm1.Exit1Click(Sender: TObject);
begin
  Close;
end;

procedure TForm1.About1Click(Sender: TObject);
begin
  ShowMessage('museDelphi controls sample');
end;

procedure TForm1.Timer1Timer(Sender: TObject);
begin
  ProgressBar1.Position := ProgressBar1.Position + 1;
  if ProgressBar1.Position >= 100 then
    ProgressBar1.Position := 0;
end;

end.
