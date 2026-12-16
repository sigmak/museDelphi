# MuseDelphi 컴파일러 설계

## 목표

Delphi 7 이하 + 3rd party 컴포넌트 + Indy 소스를 불러들여 호환되면서
.NET 10(Windows 10/11)에서 컴파일되고, .NET 기능도 쓸 수 있게 한다.
museVB와 같은 방식: **Object Pascal -> C# 트랜스파일 + 호환 런타임**.

## 파이프라인

```
.dpr/.pas/.dfm
  -> DprModel / DfmModel (프로젝트/폼 모델)
  -> Lexer -> Parser (재귀 하강) -> AST
  -> CodeGen (C#) + WinFormsCodeGen (InitializeComponent)
  -> 생성 .csproj (net10-windows, WinForms) -> dotnet build
  -> MuseDelphi.Runtime / .Vcl / .Indy 참조
```

생성 C#는 출력 폴더의 obj/ 아래 중간 산출물로 둔다(museVB 방식).
--emit-cs를 주면 출력 폴더에도 복사해 눈으로 확인할 수 있다.

## 결정: ANTLR/Roslyn을 뼈대에 넣지 않는다

museVB는 ANTLR 파서와 Roslyn 직접 컴파일을 쓰지만, museDelphi 뼈대는
**손으로 쓴 재귀 하강 파서**로 시작하고 NuGet 의존성을 넣지 않는다.

이유:
- 작성 환경에 .NET SDK가 없고 오프라인이라, 생성 파서/패키지 복원이
  필요한 구조는 첫 빌드 검증 자체를 막는다.
- Object Pascal 문법은 재귀 하강으로 다루기 좋은 편이고, 뼈대 범위
  (선언/문장/식의 부분집합)에서는 손 파서가 더 단순하고 확실하다.
- 생성 프로젝트를 dotnet build로 빌드하면 Roslyn 참조 없이도
  exe를 만들 수 있다. Roslyn 직접 컴파일(작은 exe, 배포 형태)은
  로드맵 5단계에서 museVB 방식을 참고해 도입을 검토한다.

문법이 커져 손 파서가 부담이 되면 그때 ANTLR 전환을 다시 판단한다.
AST와 코드 생성은 파서 구현과 분리해 두었다.

## 핵심 매핑

- 유닛 -> C# 정적 클래스(전역 var/const/프로시저) + 클래스 선언은
  최상위 클래스로. 폼 클래스의 메서드 구현(TForm1.Click)은 선언과 합친다.
- 폼 DFM -> InitializeComponent: 컴포넌트 생성, 속성 대입,
  Controls.Add, OnClick 등 이벤트 핸들러 이름 연결.
- VCL 이름/속성은 MuseDelphi.Vcl 래퍼가 흡수한다 (Caption 등).
  생성 코드는 WinForms API가 아니라 VCL 표면을 쓴다.
- Indy는 블로킹 모델을 유지하는 동기식 파사드를 .NET 소켓/HTTP 위에 씌운다.
- SysUtils 함수는 MuseDelphi.Runtime.SysUtils 정적 메서드로,
  생성 코드에서 using static으로 끌어온다.
- 소스 인코딩: UTF-8 BOM/UTF-8/CP949 감지. CP949 디코딩 테이블을
  소스에 내장해 외부 패키지 없이 읽는다. 저장 시 인코딩 보존은 미구현.

## 한계 (뼈대)

의미 분석/타입 검사가 없어 이름 풀이는 단순 매핑이다. 지원/미지원
목록은 compiler/README.md 참조. 3rd party 바이너리(.dcu/.bpl)는
변환할 수 없고 같은 API의 .NET shim 재구현이 필요하다.
