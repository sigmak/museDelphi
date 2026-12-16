# Samples

- `Hello/Hello.dpr` — console sample (WriteLn, variables, for loop,
  function with Result). Verified on Windows 2026-12-16.
- `Language/Language.dpr` — console sample for the stage-2 language
  batch: enumeration with `Ord`, `case` with comma/range/else labels
  (integer and enumeration selectors), `try/except` with an
  `on E: EConvertError` handler, nested `try/finally` inside
  `try/except`, a user-defined exception subclass
  (`EMyError = class(Exception)`), and `raise Exception.Create`
  without a message. Expected output:

  ```
  weekday Ord=2
  mid
  caught: 'abc' is not a valid integer value
  finally
  outer: boom
  empty raise caught
  ```

Convert with musedelphic, then build the generated project:

```bash
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr /tmp/hello-out --emit-cs
dotnet build /tmp/hello-out/Hello.csproj
```

See ../WINDOWS-CHECKLIST.md for verification status.
