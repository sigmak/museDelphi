[English](README.md) | [한국어](README.ko.md)

# museDelphi

Object Pascal 문법에 .NET을 지원하는 쉽고 가볍고 빠른 개발 도구.
Delphi.NET이 아니라, Delphi 7 이하 코드가 .NET을 쓸 수 있게 하는 것이 목표다.

현재 버전: **v0.1.0 (뼈대)**. [museVB](https://github.com/sigmak/museVB)를
따라 컴파일러·디자이너·IDE 구조는 갖췄지만, 트랜스파일러는 아직
Object Pascal의 작은 부분집합만 지원한다. Windows에서 경고 없이
빌드되고(2026-12-16) 적합성 하네스 41/41 통과. 다음은 샘플 변환/실행이다.
정확한 범위는 `compiler/README.md`, 검증 상태는
`compiler/WINDOWS-CHECKLIST.md` 참조.

## 프로젝트

본체는 **`compiler/`** 하나다. Visual Studio 2026에서
**`compiler/MuseDelphi.slnx`**를 열고 `MuseDelphi.IDE`를 시작 프로젝트로 실행한다.

```
compiler/                 MuseDelphi 컴파일러 + 디자이너 + 통합 IDE (본체)
  MuseDelphi.slnx           솔루션 (Visual Studio 2026)
  src/MuseDelphi.Runtime/    런타임 라이브러리 (RTL 호환: SysUtils, TStringList)
  src/MuseDelphi.Vcl/        WinForms 래퍼 (VCL 컨트롤 이름/속성)
  src/MuseDelphi.Indy/       Indy 호환 (TIdTCPClient, TIdHTTP)
  src/MuseDelphi.Compiler.Core/  렉서/파서/AST -> C# 코드 생성
  src/musedelphic/           커맨드 라인 컴파일러 (.dpr/.pas)
  src/MuseDelphi.Designer/       폼 디자이너
  src/MuseDelphi.IDE/            통합 IDE
  MuseDelphi-ROADMAP.md     로드맵 (1 컴파일러 -> 2 완성 -> 3 디자이너 -> 4 IDE -> 5 배포)
  MuseDelphi-COMPILER-DESIGN.md  컴파일러 설계 문서
  WINDOWS-CHECKLIST.md       Windows 검증 체크리스트
examples/                 샘플 프로젝트
```

자세한 사용법과 현재 상태는 `compiler/README.md` 참조.

## museDelphi란

- Delphi 호환 (목표): VCL, 3rd party 컴포넌트, Indy로 작성된
  Delphi 7 이하 프로젝트(`.dpr` / `.pas` / `.dfm`)를 불러들여
  호환되면서 .NET 10 기반으로 Windows 10/11에서 컴파일되게 한다.
  뼈대는 현재 Object Pascal 부분집합, 텍스트 DFM, VCL 컨트롤 몇 종만 지원한다.
- .NET 지원 (목표): museVB가 VB6 코드에서 .NET을 쓰게 하듯,
  같은 Object Pascal 코드에서 .NET 기능을 쓴다. 하이브리드 문법은 아직 미구현이다.
- 가벼움: Object Pascal -> C# 코드 생성 -> .NET 컴파일.
  뼈대에는 NuGet 의존성이 없다.
- 현대적인 도구: 폼 디자이너와 IDE는 museVB 배치를 따른다.
  어디서든 테스트 가능한 헤드리스 코어, Windows용 WinForms 셸,
  컴포넌트 팔레트와 Object Inspector.
- 외부 컴포넌트: 소스가 있는 3rd party 컴포넌트는 같은 트랜스파일러로
  처리하고, 바이너리만 있는 컴포넌트(`.dcu` / `.bpl`)는 호스팅이
  불가능하므로 같은 API 표면을 가진 .NET shim을 새로 구현해야 한다.

## 시작하기 (Windows)

.NET 10 SDK와 Visual Studio 2026 Community가 필요하다.

```
git clone https://github.com/sigmak/museDelphi.git
cd museDelphi\compiler
dotnet build MuseDelphi.slnx -c Release
```

2026-12-16 Windows에서 검증 완료: 경고 없는 빌드, 적합성 41/41.
만든 프로그램 실행에는 .NET 10 Desktop Runtime이 필요하다.

## 배경

museDelphi는 VB6에 같은 일을 하는
[museVB](https://github.com/sigmak/museVB)의 구조를 따른다. 레거시 소스를
그 시절 3rd party 컨트롤과 함께 불러들여 호환되면서 .NET 10 기반으로
Windows 10/11에서 컴파일되고, 같은 코드에서 .NET 기능도 쓸 수 있게 하는 것이다.
폼 디자이너와 Object Inspector 개념은 Delphi 4 시절, Delphi로 만든
Delphi식 IDE인 프리웨어 Handel에서도 참고했다 (Handel 코드는 포함되지 않았다).
Delphi 이름과 관련 상표의 권리는 Embarcadero에 있다.
