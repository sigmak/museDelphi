program Hello;

{$APPTYPE CONSOLE}

uses
  SysUtils;

var
  i: Integer;

function Square(x: Integer): Integer;
begin
  Result := x * x;
end;

begin
  WriteLn('Hello from museDelphi');
  for i := 1 to 5 do
    WriteLn(IntToStr(i) + ' squared = ' + IntToStr(Square(i)));
  WriteLn('Press Enter');
  ReadLn;
end.
