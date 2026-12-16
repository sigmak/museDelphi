# 03-Controls

Delphi form sample for the expanded VCL control set: main menu
(File > Exit, Help > About), group box with radio buttons, combo box
and list box with `Items.Strings`, progress bar, and a timer.

Expected behavior: the window shows a menu bar; the progress bar
advances by 1 every 500 ms (timer) and wraps at 100; clicking
**Apply** sets the label to `<Fast|Slow> / <combo text>` plus
` / <selected list item>` when a list item is selected, and jumps
the progress bar by 10. File > Exit closes, Help > About shows a
message box.

```powershell
cd D:\museDelphi\compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src\musedelphic\bin\Release\net10.0\musedelphic.dll ..\examples\03-Controls\Controls.dpr out-controls --emit-cs
dotnet build out-controls\Controls.csproj
out-controls\bin\Debug\net10.0-windows\Controls.exe
```

Not yet verified on Windows; see compiler/WINDOWS-CHECKLIST.md.
