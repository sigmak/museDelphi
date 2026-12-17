# 08-Shims

3rd party shim 샘플: 소스 없는 컴포넌트(Delphi Samples의
TSpinEdit/TCalendar)를 같은 API의 C# shim으로 재구현해 쓰는
방식을 보여준다. .dcu/.bpl 바이너리는 호스팅/변환할 수 없으므로,
컴포넌트마다 shim 타입을 만들고 프로젝트 옆 선언 파일로
매핑을 알려주는 것이 museDelphi의 3rd party 대응 방식이다.

## shim 선언 방법

프로젝트 파일(.dpr/.pas) 옆에 `musedelphic.shims.json`을 둔다.
이 샘플의 선언 파일이 그대로 예시다:

```json
{"shims": [
  {"delphiClass": "TSpinEdit",
   "csharpType": "MuseDelphi.Shims.Samples.TSpinEdit",
   "reference": "../../compiler/src/MuseDelphi.Shims.Samples/MuseDelphi.Shims.Samples.csproj",
   "unit": "Spin"},
  {"delphiClass": "TCalendar",
   "csharpType": "MuseDelphi.Shims.Samples.TCalendar",
   "reference": "../../compiler/src/MuseDelphi.Shims.Samples/MuseDelphi.Shims.Samples.csproj",
   "unit": "Calendar"}
]}
```

- `delphiClass`: DFM/소스에 등장하는 Delphi 클래스명.
- `csharpType`: 대신 생성할 C# 타입(네임스페이스 포함).
  DFM 컴포넌트 생성, 필드/변수 타입, `TSpinEdit.Create`가
  모두 이 타입으로 변환된다. 프로젝트 안에 같은 이름의
  클래스가 선언되어 있으면 그쪽이 우선한다.
- `reference`: shim이 들어 있는 .csproj(ProjectReference)나
  .dll(Reference + HintPath) 경로. 선언 파일 기준 상대 경로.
  생성 .csproj에 참조가 추가된다. 이미 참조되는 라이브러리의
  타입이면 생략 가능.
- `unit`: 그 클래스를 선언하는 Delphi uses 유닛명(정보용,
  매칭은 클래스명으로 한다).
- `visual`: 비시각 컴포넌트면 false. 필드로만 생성되고
  Controls에 붙지 않으며 Left/Top 등 기하 속성은 건너뛴다.
  기본값 true.

선언 파일이 없으면 무시하고, 형식이 잘못되면 경고 후 무시한다.
매핑 없는 미지원 컴포넌트는 기존처럼 TODO 주석으로 건너뛴다.

shim 타입의 계약: 시각 shim은 WinForms Control이고 매개변수
없는 생성자가 있어야 한다. 생성 InitializeComponent는 공통
DFM 속성(Left/Top/Width/Height/Caption/Text/Visible/Enabled/
TabOrder, 이름으로 연결되는 이벤트, MinValue/MaxValue/Value/
Increment/Day/Month/Year 등)을 대입하므로, shim은 최소한
Caption/Text(의미 없으면 저장만)와 DFM이 연결하는 이벤트를
노출해야 한다. 첫 팩 `compiler/src/MuseDelphi.Shims.Samples`의
TSpinEdit(NumericUpDown 기반, MinValue/MaxValue/Value/Increment/
EditorEnabled/OnChange)와 TCalendar(MonthCalendar 기반,
Day/Month/Year/CalendarDate/StartOfWeek/UseCurrentDate/OnChange,
NextMonth 등)가 그 예시다.

TBitBtn은 이 팩에 없다. 표준 VCL(Buttons 유닛)이라 shim 팩이
아니라 MuseDelphi.Vcl 본체에 들어가는 것이 맞기 때문이다.
shim 팩은 소스를 구할 수 없는 컴포넌트용이다.

변환/빌드/실행 (compiler 폴더에서):

```powershell
dotnet run --project src\musedelphic -c Release -- ..\examples\08-Shims\Shims.dpr out-shims --emit-cs
dotnet build out-shims\Shims.csproj
.\out-shims\bin\Debug\net10.0-windows\Shims.exe
```

변환 출력에 `shims: loaded 2 mapping(s) from
musedelphic.shims.json`이 찍히고, 생성 `out-shims\Shims.csproj`에
MuseDelphi.Shims.Samples 프로젝트 참조가 들어간다.

기대 동작:

- 창 제목 `Shims`. 왼쪽 위에 SpinEdit(값 5, 범위 0..10),
  그 아래 2026년 12월 달력(17일 선택, 월요일 시작),
  아래 레이블 `Value: 5 / Date: 2026-12-17`.
- SpinEdit의 위/아래 화살표를 누르거나 값을 고치면 레이블의
  Value가 따라 바뀐다. 0 아래/10 위로는 내려가지 않는다.
- 달력에서 다른 날짜를 고르면 레이블의 Date가 그 날짜로
  바뀐다.

한계: DFM에 저장된 CalendarDate 같은 날짜(float) 속성은 아직
System.DateTime으로 변환되지 않아 TODO 주석으로 건너뛴다
(Day/Month/Year는 변환된다). shim에 없는 속성은 TODO 주석,
shim 계약에 없는 공통 속성 대입은 생성 프로젝트 빌드 오류가
될 수 있다.
