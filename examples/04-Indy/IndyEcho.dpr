program IndyEcho;

{$APPTYPE CONSOLE}

uses
  SysUtils, Classes, IdTCPServer, IdTCPClient, IdContext;

procedure ServerExecute(AContext: TIdContext);
var
  Line: string;
begin
  Line := AContext.Connection.ReadLn;
  AContext.Connection.WriteLn('echo: ' + Line);
end;

var
  Server: TIdTCPServer;
  Client: TIdTCPClient;
  Reply: string;

begin
  Server := TIdTCPServer.Create(nil);
  Server.DefaultPort := 19777;
  Server.OnExecute := ServerExecute;
  Server.Active := True;
  try
    Client := TIdTCPClient.Create(nil);
    Client.Host := '127.0.0.1';
    Client.Port := 19777;
    Client.ConnectTimeout := 3000;
    Client.ReadTimeout := 3000;
    Client.Connect;
    Client.WriteLn('hello');
    Reply := Client.ReadLn;
    WriteLn('server replied: ' + Reply);
    Client.Disconnect;
  finally
    Server.Active := False;
  end;
  WriteLn('done');
end.
