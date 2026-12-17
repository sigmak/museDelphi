program Language;

{$APPTYPE CONSOLE}

uses
  SysUtils;

type
  TDay = (dMon, dTue, dWed, dThu, dFri, dSat, dSun);
  EMyError = class(Exception);
  TPoint = record
    X, Y: Integer;
  end;
  TDays = set of TDay;
  IGreeter = interface
    ['{7C4E2A10-3B5D-4E8F-9A01-0123456789AB}']
    function Greet: string;
    procedure Bump;
    function GetCount: Integer;
    property Count: Integer read GetCount;
  end;
  TGreeter = class(TInterfacedObject, IGreeter)
  private
    FCount: Integer;
  public
    function Greet: string;
    procedure Bump;
    function GetCount: Integer;
    property Count: Integer read GetCount;
  end;
  TPerson = class
  private
    FName: string;
    FAge: Integer;
  public
    function GetLabel: string;
    procedure SetAge(Value: Integer);
    property Name: string read FName write FName;
    property Age: Integer read FAge write SetAge;
    property LabelText: string read GetLabel;
  end;

const
  Scores: array[1..3] of Integer = (10, 20, 30);

var
  day: TDay;
  days, weekend: TDays;
  nums: array[1..5] of Integer;
  grid: array[0..1, 1..2] of Integer;
  names: array of string;
  i, total: Integer;
  greeter: IGreeter;
  v: Variant;
  x: Integer;
  s: string;
  point: TPoint;
  person: TPerson;

function TPerson.GetLabel: string;
begin
  Result := FName + ' (' + IntToStr(FAge) + ')';
end;

procedure TPerson.SetAge(Value: Integer);
begin
  FAge := Value;
end;

function TGreeter.Greet: string;
begin
  Result := 'hello greeter';
end;

procedure TGreeter.Bump;
begin
  FCount := FCount + 1;
end;

function TGreeter.GetCount: Integer;
begin
  Result := FCount;
end;

begin
  day := dWed;
  case day of
    dMon..dFri: s := 'weekday';
  else
    s := 'weekend';
  end;
  WriteLn(s + ' Ord=' + IntToStr(Ord(day)));

  x := 4;
  case x of
    0: s := 'zero';
    1, 2: s := 'small';
    3..5: s := 'mid';
  else
    s := 'big';
  end;
  WriteLn(s);

  try
    x := StrToInt('abc');
  except
    on E: EConvertError do WriteLn('caught: ' + E.Message);
  end;

  try
    try
      raise EMyError.Create('boom');
    finally
      WriteLn('finally');
    end;
  except
    on E: EMyError do WriteLn('outer: ' + E.Message);
  end;

  try
    raise Exception.Create;
  except
    WriteLn('empty raise caught');
  end;

  point.X := 1;
  point.Y := 2;
  with point do
  begin
    X := 3;
    Y := 4;
  end;
  WriteLn('point ' + IntToStr(point.X) + ',' + IntToStr(point.Y));

  person := TPerson.Create;
  with person do
  begin
    Name := 'raven';
    Age := 30;
  end;
  WriteLn(person.LabelText);

  with point, person do
  begin
    X := 5;
    Age := 31;
  end;
  WriteLn(IntToStr(point.X) + ' ' + IntToStr(person.Age));
  person.Free;

  days := [dMon, dWed..dFri];
  if dWed in days then
    WriteLn('wed in days');
  Include(days, dSat);
  Exclude(days, dMon);
  weekend := [dSat, dSun];
  if days * weekend = [dSat] then
    WriteLn('overlap sat');
  if not (dMon in days) then
    WriteLn('mon excluded');

  total := 0;
  for i := Low(nums) to High(nums) do
  begin
    nums[i] := i * i;
    total := total + nums[i];
  end;
  WriteLn('squares ' + IntToStr(total) +
    ' score ' + IntToStr(Scores[2]));

  grid[0, 1] := 7;
  grid[1, 2] := 8;
  WriteLn('grid ' + IntToStr(grid[0, 1] + grid[1, 2]));

  SetLength(names, 3);
  names[0] := 'a';
  names[1] := 'b';
  names[2] := 'c';
  WriteLn('names ' + IntToStr(Length(names)) + ' ' + names[1]);

  greeter := TGreeter.Create;
  greeter.Bump;
  greeter.Bump;
  WriteLn(greeter.Greet + ' ' + IntToStr(greeter.Count));
  if Supports(greeter, IGreeter) then
    WriteLn('supports greeter');

  v := 40;
  v := v + 2;
  WriteLn('variant ' + VarToStr(v));
  v := 'hello';
  WriteLn('variant ' + v);
  v := 7;
  total := v;
  WriteLn('variant total ' + IntToStr(total));
  v := Null;
  if VarIsNull(v) then
    WriteLn('variant null');
end.
