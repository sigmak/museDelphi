# 04-Indy

Self-contained Indy console sample: a `TIdTCPServer` echo server on
loopback port 19777 and a `TIdTCPClient` that connects, sends one
line, and prints the reply. No external network is needed.

Expected output:

```
server replied: echo: hello
done
```

```powershell
cd D:\museDelphi\compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src\musedelphic\bin\Release\net10.0\musedelphic.dll ..\examples\04-Indy\IndyEcho.dpr out-indy --emit-cs
dotnet build out-indy\IndyEcho.csproj
out-indy\bin\Debug\net10.0-windows\IndyEcho.exe
```

Not yet verified on Windows; see compiler/WINDOWS-CHECKLIST.md.
