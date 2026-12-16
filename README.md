# museDelphi

A development tool that loads Delphi 7 and earlier source code (with
third-party components and Indy), keeps it compatible, compiles it on
.NET 10 for Windows 10/11, and lets the same code use .NET features.
It follows the structure of [museVB](https://github.com/sigmak/museVB).

Current version: **v0.1.0 (skeleton)**. The transpiler covers a small
subset of Object Pascal; see `compiler/README.md` for the exact scope
and the list of unimplemented features. Nothing here has been build-
verified yet (the authoring environment had no .NET SDK); see
`compiler/WINDOWS-CHECKLIST.md`.

## Layout

```
compiler/                 MuseDelphi compiler + designer + IDE (main body)
  MuseDelphi.slnx           solution (Visual Studio 2026)
  src/MuseDelphi.Runtime/    RTL compatibility (SysUtils functions, TStringList)
  src/MuseDelphi.Vcl/        VCL wrappers on WinForms (TForm, TButton, ...)
  src/MuseDelphi.Indy/       Indy compatibility (TIdTCPClient, TIdHTTP)
  src/MuseDelphi.Compiler.Core/  lexer/parser/AST -> C# code generation
  src/musedelphic/           command line compiler (.dpr/.pas)
  src/MuseDelphi.Designer.Core/  headless designer session over DFM model
  src/MuseDelphi.Designer.UI/    component palette, Object Inspector
  src/MuseDelphi.Designer/       designer shell (Windows)
  src/MuseDelphi.IDE.Core/       headless IDE core (.dpr project model)
  src/MuseDelphi.IDE/            IDE shell (Windows)
  tests/MuseDelphi.Conformance/  conformance harness
  samples/Hello/             console sample
examples/01-Calculator/   Delphi form sample
```

## Build (Windows, planned)

Requires the .NET 10 SDK. Open `compiler/MuseDelphi.slnx` in
Visual Studio 2026, or:

```
cd compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr out --emit-cs
```

This has not been run yet; treat it as the first checklist item.
