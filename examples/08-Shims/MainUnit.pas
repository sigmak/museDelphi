unit MainUnit;

interface

uses
  Windows, Messages, SysUtils, Classes, Graphics, Controls, Forms,
  Dialogs, StdCtrls, Spin, Calendar;

type
  TMainForm = class(TForm)
    SpinEdit1: TSpinEdit;
    Calendar1: TCalendar;
    Label1: TLabel;
    procedure FormCreate(Sender: TObject);
    procedure SpinEdit1Change(Sender: TObject);
    procedure Calendar1Change(Sender: TObject);
  private
    procedure UpdateLabel;
  public
    { Public declarations }
  end;

var
  MainForm: TMainForm;

implementation

{$R *.dfm}

procedure TMainForm.UpdateLabel;
begin
  Label1.Caption := 'Value: ' + IntToStr(SpinEdit1.Value) +
    ' / Date: ' + IntToStr(Calendar1.Year) + '-' +
    IntToStr(Calendar1.Month) + '-' + IntToStr(Calendar1.Day);
end;

procedure TMainForm.FormCreate(Sender: TObject);
begin
  UpdateLabel;
end;

procedure TMainForm.SpinEdit1Change(Sender: TObject);
begin
  UpdateLabel;
end;

procedure TMainForm.Calendar1Change(Sender: TObject);
begin
  UpdateLabel;
end;

end.
