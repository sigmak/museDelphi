program Inherit;

uses
  Forms,
  BaseUnit in 'BaseUnit.pas' {BaseForm},
  FrameUnit in 'FrameUnit.pas' {InfoFrame: TFrame},
  DataModUnit in 'DataModUnit.pas' {DataModule1: TDataModule},
  MainUnit in 'MainUnit.pas' {MainForm};

{$R *.res}

begin
  Application.Initialize;
  Application.CreateForm(TDataModule1, DataModule1);
  Application.CreateForm(TMainForm, MainForm);
  Application.Run;
end.
