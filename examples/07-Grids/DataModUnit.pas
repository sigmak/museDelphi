unit DataModUnit;

interface

uses
  SysUtils, Classes, DB, DBClient;

type
  TDataModule1 = class(TDataModule)
    DataSource1: TDataSource;
    ClientDataSet1: TClientDataSet;
    procedure DataModuleCreate(Sender: TObject);
  private
    { Private declarations }
  public
    { Public declarations }
  end;

var
  DataModule1: TDataModule1;

implementation

{$R *.dfm}

procedure TDataModule1.DataModuleCreate(Sender: TObject);
begin
  ClientDataSet1.FieldDefs.Add('Name', ftString, 50);
  ClientDataSet1.FieldDefs.Add('Age', ftInteger);
  ClientDataSet1.CreateDataSet;

  ClientDataSet1.Append;
  ClientDataSet1.FieldByName('Name').AsString := 'raven';
  ClientDataSet1.FieldByName('Age').AsInteger := 30;
  ClientDataSet1.Post;

  ClientDataSet1.Append;
  ClientDataSet1.FieldByName('Name').AsString := 'muse';
  ClientDataSet1.FieldByName('Age').AsInteger := 10;
  ClientDataSet1.Post;

  ClientDataSet1.Append;
  ClientDataSet1.FieldByName('Name').AsString := 'sigmak';
  ClientDataSet1.FieldByName('Age').AsInteger := 25;
  ClientDataSet1.Post;

  ClientDataSet1.First;
end;

end.
