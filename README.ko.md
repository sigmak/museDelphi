# museDelphi

Delphi 7 이하 + 그 시절 3rd party 컴포넌트 + Indy로 작성된 소스코드를
불러들여 호환되면서, .NET 10 기반으로 Windows 10/11에서 컴파일되고
.NET 기능도 사용할 수 있게 하는 개발 도구.
[museVB](https://github.com/sigmak/museVB)의 구조를 그대로 대응시켰다.

현재 버전: **v0.1.0 (뼈대)**. 트랜스파일러는 Object Pascal의 작은
부분집합만 지원한다. 정확한 범위와 미구현 목록은 `compiler/README.md`
참조. 아직 빌드 검증이 되지 않았다(작성 환경에 .NET SDK가 없었음).
`compiler/WINDOWS-CHECKLIST.md` 참조.

## 구조

```
compiler/                 MuseDelphi 컴파일러 + 디자이너 + IDE (본체)
  MuseDelphi.slnx           솔루션 (Visual Studio 2026)
  src/MuseDelphi.Runtime/    RTL 호환 (SysUtils 함수, TStringList)
  src/MuseDelphi.Vcl/        WinForms 위 VCL 래퍼 (TForm, TButton 등)
  src/MuseDelphi.Indy/       Indy 호환 (TIdTCPClient, TIdHTTP)
  src/MuseDelphi.Compiler.Core/  렉서/파서/AST -> C# 코드 생성
  src/musedelphic/           커맨드 라인 컴파일러 (.dpr/.pas)
  src/MuseDelphi.Designer.Core/  DFM 모델 위 헤드리스 디자이너 세션
  src/MuseDelphi.Designer.UI/    컴포넌트 팔레트, Object Inspector
  src/MuseDelphi.Designer/       디자이너 셸 (Windows)
  src/MuseDelphi.IDE.Core/       헤드리스 IDE 코어 (.dpr 프로젝트 모델)
  src/MuseDelphi.IDE/            IDE 셸 (Windows)
  tests/MuseDelphi.Conformance/  적합성 하네스
  samples/Hello/             콘솔 샘플
examples/01-Calculator/   Delphi 폼 샘플
```

## 빌드 (Windows, 예정)

.NET 10 SDK 필요. Visual Studio 2026에서 `compiler/MuseDelphi.slnx`를
열거나:

```
cd compiler
dotnet build MuseDelphi.slnx -c Release
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr out --emit-cs
```

아직 실행해 본 적 없는 명령이다. 첫 검증 항목으로 볼 것.
