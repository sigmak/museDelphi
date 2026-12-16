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

var
  day: TDay;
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
end.
