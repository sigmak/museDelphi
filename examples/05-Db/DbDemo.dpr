program DbDemo;

{$APPTYPE CONSOLE}

uses
  SysUtils, Classes, DB, DBClient;

var
  DS: TClientDataSet;

begin
  DS := TClientDataSet.Create(nil);
  DS.FieldDefs.Add('Name', ftString, 50);
  DS.FieldDefs.Add('Age', ftInteger);
  DS.CreateDataSet;

  DS.Append;
  DS.FieldByName('Name').AsString := 'raven';
  DS.FieldByName('Age').AsInteger := 30;
  DS.Post;

  DS.Append;
  DS.FieldByName('Name').AsString := 'sigmak';
  DS.FieldByName('Age').AsInteger := 25;
  DS.Post;

  DS.Append;
  DS.FieldByName('Name').AsString := 'muse';
  DS.FieldByName('Age').AsInteger := 10;
  DS.Post;

  WriteLn('count=' + IntToStr(DS.RecordCount));

  DS.First;
  while not DS.Eof do
  begin
    WriteLn(DS.FieldByName('Name').AsString + ' ' +
      DS.FieldByName('Age').AsString);
    DS.Next;
  end;

  if DS.Locate('Name', 'muse') then
    WriteLn('locate muse: ' + DS.FieldByName('Age').AsString);

  DS.Edit;
  DS.FieldByName('Age').AsInteger := 11;
  DS.Post;
  WriteLn('after edit muse: ' + DS.FieldByName('Age').AsString);

  DS.Close;
  WriteLn('done');
end.
