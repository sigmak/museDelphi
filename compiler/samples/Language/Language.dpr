program Language;

{$APPTYPE CONSOLE}

uses
  SysUtils;

type
  TDay = (dMon, dTue, dWed, dThu, dFri, dSat, dSun);
  EMyError = class(Exception);

var
  day: TDay;
  x: Integer;
  s: string;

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
end.
