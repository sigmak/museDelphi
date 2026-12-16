# Samples

- `Hello/Hello.dpr` — console sample (WriteLn, variables, for loop,
  function with Result).

Convert with musedelphic, then build the generated project:

```bash
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr /tmp/hello-out --emit-cs
dotnet build /tmp/hello-out/Hello.csproj
```

Not yet verified on Windows; see ../WINDOWS-CHECKLIST.md.
