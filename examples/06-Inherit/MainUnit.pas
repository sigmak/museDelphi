unit MainUnit;

interface

uses
  Windows, Messages, SysUtils, Classes, Graphics, Controls, Forms,
  Dialogs, StdCtrls, BaseUnit, FrameUnit, DataModUnit;

type
  TMainForm = class(TBaseForm)
    DataLabel: TLabel;
    NextButton: TButton;
    InfoFrame1: TInfoFrame;
    procedure FormCreate(Sender: TObject);
    procedure Button1Click(Sender: TObject);
    procedure NextButtonClick(Sender: TObject);
  private
    procedure ShowCurrent;
  public
    { Public declarations }
  end;

var
  MainForm: TMainForm;

implementation

{$R *.dfm}

procedure TMainForm.ShowCurrent;
begin
  DataLabel.Caption := 'Data: ' +
    DataModule1.ClientDataSet1.FieldByName('Name').AsString + ' ' +
    DataModule1.ClientDataSet1.FieldByName('Age').AsString;
end;

procedure TMainForm.FormCreate(Sender: TObject);
begin
  ShowCurrent;
end;

procedure TMainForm.Button1Click(Sender: TObject);
begin
  Label1.Caption := 'Derived handler clicked';
end;

procedure TMainForm.NextButtonClick(Sender: TObject);
begin
  DataModule1.ClientDataSet1.Next;
  if DataModule1.ClientDataSet1.Eof then
    DataModule1.ClientDataSet1.First;
  ShowCurrent;
end;

end.
