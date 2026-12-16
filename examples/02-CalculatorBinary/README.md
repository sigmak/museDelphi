# 02-CalculatorBinary

Same Calculator form as 01-Calculator, but with a binary (TPF0) .dfm
instead of a text .dfm — the form real Delphi 7 and earlier projects
ship. The binary Unit1.dfm is generated, not committed:

```bash
python3 examples/02-CalculatorBinary/make_unit1_dfm.py
cd compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll ../examples/02-CalculatorBinary/Calculator.dpr /tmp/calc-bin-out --emit-cs
dotnet build /tmp/calc-bin-out/Calculator.csproj
```

Expected: conversion succeeds with no DFM warning, the generated
Unit1.cs contains the same InitializeComponent as 01-Calculator
(Caption "Calculator", edits, Add button with OnClick wiring, label),
plus TODO comments for the unsupported Color ident and Font.Style set.
Running it shows the Calculator window and addition works.

Not yet verified on Windows; see compiler/WINDOWS-CHECKLIST.md.
