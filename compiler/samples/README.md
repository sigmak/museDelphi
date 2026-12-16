# Samples

- `Hello/Hello.dpr` — console sample (WriteLn, variables, for loop,
  function with Result). Verified on Windows 2026-12-16.
- `Language/Language.dpr` — console sample for the stage-2 language
  batch: enumeration with `Ord`, `case` with comma/range/else labels
  (integer and enumeration selectors), `try/except` with an
  `on E: EConvertError` handler, nested `try/finally` inside
  `try/except`, a user-defined exception subclass
  (`EMyError = class(Exception)`), and `raise Exception.Create`
  without a message. Also covers a record type with `with` on the
  record (member writes must reach the original variable), a class
  with field/method/read-only properties used through `with`, and a
  multi-target `with point, person do`. Expected output:

  ```
  weekday Ord=2
  mid
  caught: 'abc' is not a valid integer value
  finally
  outer: boom
  empty raise caught
  point 3,4
  raven (30)
  5 31
  ```

Convert with musedelphic, then build the generated project:

```bash
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr /tmp/hello-out --emit-cs
dotnet build /tmp/hello-out/Hello.csproj
```

See ../WINDOWS-CHECKLIST.md for verification status.
