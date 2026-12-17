program Hybrid;

{$APPTYPE CONSOLE}

uses
  SysUtils, System.Collections.Generic, System.IO;

var
  names: TList<string>;
  ages: Dictionary<string, Integer>;
  i, m: Integer;

begin
  // Generic list (Delphi Generics.Collections spelling).
  names := TList<string>.Create;
  names.Add('raven');
  names.Add('sigmak');
  names.Add('muse');
  WriteLn('count=' + IntToStr(names.Count));
  for i := 0 to names.Count - 1 do
    WriteLn(names[i]);

  // Generic dictionary (.NET spelling, Delphi type arguments).
  ages := Dictionary<string, Integer>.Create;
  ages.Add('raven', 30);
  ages['sigmak'] := 25;
  WriteLn('raven age=' + IntToStr(ages['raven']));

  // Static .NET call written as a dotted path.
  m := System.Math.Max(3, 7);
  WriteLn('max=' + IntToStr(m));

  // Escape hatch: DotNet.Call becomes the direct C# call.
  m := DotNet.Call('System.Math.Min', 3, 7);
  WriteLn('min=' + IntToStr(m));

  WriteLn('path=' + System.IO.Path.Combine('a', 'b.txt'));
  DotNet.Call('System.Console.WriteLine', 'via DotNet.Call');
end.
