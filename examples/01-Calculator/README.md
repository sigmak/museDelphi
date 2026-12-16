# 01-Calculator

Delphi form sample: two edits, an Add button, and a result label.
Shows the skeleton path end to end: .dpr + .pas + text .dfm ->
generated C# WinForms project.

```bash
cd compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll ../examples/01-Calculator/Calculator.dpr /tmp/calc-out --emit-cs
dotnet build /tmp/calc-out/Calculator.csproj
```

Not yet verified on Windows; see compiler/WINDOWS-CHECKLIST.md.
