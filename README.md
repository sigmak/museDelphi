[English](README.md) | [한국어](README.ko.md)

# museDelphi

An easy, lightweight, and fast development tool that brings .NET support
to Object Pascal. It is not Delphi.NET; the goal is to let Delphi 7 and
earlier code use .NET.

Current version: **v0.1.0 (skeleton)**. The compiler, designer, and IDE
structure is in place following [museVB](https://github.com/sigmak/museVB),
but the transpiler still covers only a small subset of Object Pascal.
The solution builds cleanly on Windows (2026-12-16) and the conformance
harness passes 41/41; sample conversion and execution are next. See
`compiler/README.md` for the exact scope and
`compiler/WINDOWS-CHECKLIST.md` for verification status.

## Project

The product is **`compiler/`** alone. In Visual Studio 2026, open
**`compiler/MuseDelphi.slnx`** and run `MuseDelphi.IDE` as the startup
project.

```
compiler/                 MuseDelphi compiler + designer + integrated IDE (the product)
  MuseDelphi.slnx           Solution (Visual Studio 2026)
  src/MuseDelphi.Runtime/    Runtime library (RTL compatibility: SysUtils, TStringList)
  src/MuseDelphi.Vcl/        WinForms wrappers (VCL control names/properties)
  src/MuseDelphi.Indy/       Indy compatibility (TIdTCPClient, TIdHTTP)
  src/MuseDelphi.Compiler.Core/  Lexer/parser/AST -> C# code generation
  src/musedelphic/           Command-line compiler (.dpr/.pas)
  src/MuseDelphi.Designer/       Form designer
  src/MuseDelphi.IDE/            Integrated IDE
  MuseDelphi-ROADMAP.md     Roadmap (1 compiler -> 2 completion -> 3 designer -> 4 IDE -> 5 deployment)
  MuseDelphi-COMPILER-DESIGN.md  Compiler design document
  WINDOWS-CHECKLIST.md       Windows verification checklist
examples/                 Sample projects
```

For detailed usage and current status, see `compiler/README.md`.

## What museDelphi is

- Delphi compatibility (goal): load Delphi 7 and earlier projects
  (`.dpr` / `.pas` / `.dfm`) written with VCL, third-party components,
  and Indy, keep them compatible, and compile them on .NET 10 for
  Windows 10/11. The skeleton currently handles a small Object Pascal
  subset, text DFM, and a handful of VCL controls.
- .NET support (goal): use .NET features from the same Object Pascal
  code, the way museVB lets VB6 code use .NET. The hybrid syntax is
  not implemented yet.
- Lightweight: Object Pascal -> C# code generation -> .NET compilation,
  with no NuGet dependencies in the skeleton.
- Modern tooling: the form designer and IDE follow the museVB layout —
  headless cores that can be tested anywhere, WinForms shells on
  Windows, a component palette, and an Object Inspector.
- External components: third-party components with source go through
  the same transpiler; binary-only components (`.dcu` / `.bpl`) cannot
  be hosted and need .NET shim reimplementations with the same API
  surface.

## Getting started (Windows)

You need the .NET 10 SDK and Visual Studio 2026 Community.

```
git clone https://github.com/sigmak/museDelphi.git
cd museDelphi\compiler
dotnet build MuseDelphi.slnx -c Release
```

Verified on Windows on 2026-12-16: clean build, conformance 41/41.
Running a built program requires the
.NET 10 Desktop Runtime.

## Background

museDelphi follows the structure of
[museVB](https://github.com/sigmak/museVB), which does the same for VB6:
load legacy source with its era's third-party controls, keep it
compatible, compile it on .NET 10 for Windows 10/11, and let the same
code use .NET features. The form designer and Object Inspector concepts
were also informed by Handel, a freeware Delphi-made Delphi-like IDE
from the Delphi 4 era (no Handel code is included).
Rights to the Delphi name and related trademarks belong to Embarcadero.
