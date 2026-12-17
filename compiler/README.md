# MuseDelphi 컴파일러 + 디자이너 + IDE (뼈대 v0.1.0)

Delphi 7 이하 소스(.dpr/.pas/.dfm)를 C#으로 생성해 .NET 10
(net10-windows, WinForms) 프로젝트로 만드는 트랜스파일러의 뼈대다.
전체 계획은 `MuseDelphi-ROADMAP.md`, 설계 배경은
`MuseDelphi-COMPILER-DESIGN.md`, Windows 검증 항목은
`WINDOWS-CHECKLIST.md` 참조.

**2026-12-16 Windows 빌드 검증 완료**: 경고 없이 빌드 성공,
적합성 하네스 41/41 통과. 샘플 변환/실행과 셸 실행 확인이 남아 있다
(`WINDOWS-CHECKLIST.md`).

## 구조

```
src/MuseDelphi.Runtime/       RTL 호환 (SysUtils 함수, TStringList, 예외,
                              TSet/Variant/TInterfacedObject)
src/MuseDelphi.Vcl/           WinForms 위 VCL 래퍼 (TForm/TFrame/
                              TDataModule/TButton/TEdit/
                              TLabel/TMemo/TCheckBox/TPanel + TGroupBox/
                              TRadioButton/TComboBox/TListBox/TImage/TShape/
                              TBevel/TStaticText/TProgressBar/TTrackBar/
                              TUpDown/TDateTimePicker/TPageControl/TTabSheet/
                              TTimer/TMainMenu/TMenuItem/TPopupMenu/
                              TOpenDialog/TSaveDialog +
                              TStringGrid/TDrawGrid/TDBGrid/TDBEdit/
                              TDBText/TDBNavigator/TTreeView/TListView
                              (Grids.cs, Db 참조), Caption,
                              TNotifyEvent/OnClick, Application)
src/MuseDelphi.Indy/          Indy 호환 부분집합 (TIdTCPClient/Server,
                              TIdHTTP Get/Post, TIdFTP, TIdSMTP +
                              TIdMessage, TIdPOP3, SSL IOHandler 자리)
src/MuseDelphi.Db/            DB 호환 부분집합 (TDataSet 코어,
                              TClientDataSet 인메모리, TDataSource,
                              TADOConnection/Query/Table/DataSet;
                              실제 프로바이더는 NuGet + 등록 훅)
src/MuseDelphi.Shims.Samples/ 첫 3rd party shim 팩 (Delphi Samples의
                              TSpinEdit/TCalendar를 NumericUpDown/
                              MonthCalendar 기반으로 재구현, Vcl 참조)
src/MuseDelphi.Compiler.Core/ 렉서 -> 재귀 하강 파서 -> AST -> C# 코드 생성
                              + DprModel(.dpr 파싱) + DfmModel(텍스트/바이너리 DFM
                              파싱/직렬화) + WinFormsCodeGen(DFM ->
                              InitializeComponent) + SourceText(인코딩 감지)
                              + Shims(musedelphic.shims.json 선언 로딩)
src/musedelphic/              커맨드 라인 컴파일러 (.dpr/.pas, --emit-cs)
src/MuseDelphi.Designer.Core/ 헤드리스 디자이너 세션 (DFM 모델 편집:
                              다중 선택/러버밴드, 추가/그룹 이동/크기/
                              삭제/속성/이름/스냅, undo/redo, 정렬/
                              같은 크기/분배, 복사/붙여넣기/복제,
                              잠금, 앞/뒤 순서, 텍스트 DFM 저장,
                              클래스별 속성/이벤트 카탈로그
                              (PropertyCatalog), 핸들 히트 테스트
                              순수 함수(HandleHitTest))
src/MuseDelphi.Designer.UI/   디자인 캔버스(8방향 핸들, 그룹 드래그,
                              러버밴드, 그리드 점, 컨텍스트 메뉴,
                              단축키, 팔레트 배치), 카테고리/검색/
                              아이콘 팔레트, Object Inspector
                              (클래스별 전체 속성 카탈로그+기본값
                              뮤트 표시, bool/enum/색상 드롭다운,
                              숫자 검증, 기본값 복귀 시 DFM에서
                              제거, 이벤트 탭 편집/더블클릭 핸들러
                              생성, 다중 선택 공통 속성),
                              플랫 라이트 테마(Theme)
src/MuseDelphi.Designer/      디자이너 단독 셸 (Windows): DFM 열기
                              (텍스트/바이너리)/편집/텍스트 DFM 저장,
                              툴바(undo/redo/정렬/스냅/그리드),
                              상태 표시줄, 이벤트 연결 시 옆 .pas에
                              핸들러 스텁 추가(PasLinker, 인코딩
                              보존)
src/MuseDelphi.IDE.Core/      헤드리스 IDE 코어 (.dpr 프로젝트 모델,
                              최근 프로젝트, 빌드 명령 구성)
src/MuseDelphi.IDE/           IDE 셸 (Windows, 최소)
tests/MuseDelphi.Conformance/ 적합성 하네스 (변환/DFM 왕복/.dpr 파싱)
samples/Hello/                콘솔 샘플
samples/Language/             언어 확장 콘솔 샘플 (try/case/열거형/with/레코드/
                              프로퍼티/집합/배열/인터페이스/Variant)
```

## 사용법 (예정, 미검증)

```bash
cd compiler
dotnet build MuseDelphi.slnx -c Release
# 콘솔 샘플 변환: 출력 폴더에 생성 C# + .csproj (obj/ 중간 산출물 개념)
dotnet src/musedelphic/bin/Release/net10.0/musedelphic.dll samples/Hello/Hello.dpr /tmp/hello-out --emit-cs
# 적합성 하네스
dotnet tests/MuseDelphi.Conformance/bin/Release/net10.0/MuseDelphi.Conformance.dll
```

생성된 .csproj는 MuseDelphi.Runtime/Vcl/Indy/Db 프로젝트를 절대 경로로
참조한다(뼈대 단계의 단순화). 이식 가능한 참조 방식은 로드맵에서 정한다.

## 파서/코드생성 지원 범위 (뼈대)

지원:
- program/unit, uses (`in '파일' {폼}` 포함), `{$APPTYPE CONSOLE}`,
  `{$R *.dfm}` 등 지시어 처리/무시
- var/const 선언, procedure/function(파라미터, 반환형, Result),
  클래스 선언(TForm 상속, 컴포넌트 필드, 메서드 선언과
  `TForm1.Button1Click` 형태 구현)
- 문장: begin/end, 대입, if/then/else, while, for to/downto,
  repeat/until, 프로시저 호출, WriteLn/ReadLn, Exit/Break/Continue,
  Inc/Dec, try/except(on E: 타입 do/else 포함)/finally, raise
  (재던지기, Exception.Create('msg')), case(쉼표 라벨, 범위 라벨,
  else) -> switch, with(단일/다중/중첩) -> 임시 변수 + 멤버 한정
- 열거형 타입 선언(type TDay = (dMon, ...); 명시적 서수값 포함) ->
  C# enum, 멤버 참조 자동 한정(dMon -> TDay.dMon), Ord(x) -> (int)x
- 레코드 타입 선언(type TPoint = record X, Y: Integer; end;) ->
  C# struct (문자열 필드는 ''로 초기화하는 생성자 포함)
- 프로퍼티 선언(property Name: string read FName write FName;,
  read/write 메서드, read-only, published 섹션) -> C# 프로퍼티
- 식: 정수/실수/문자열/True/False/nil 리터럴, 식별자, 멤버 접근,
  호출, 인덱스, 단항 -/not, 이항 + - * / div mod and or xor
  = <> < > <= >=, 괄호, 문자열 연결
- 집합: type TDays = set of TDay; / set of Char / set of 1..10,
  리터럴 [dMon, dWed..dFri]와 [], in, +(합집합) -(차집합)
  *(교집합), =/<> 비교, <=/>= 부분집합, Include/Exclude.
  Runtime TSet(서수 집합 구조체, 값 복사 의미 유지)
- 배열: 정적 array[1..5] of Integer(Delphi 경계 유지, 인덱스에서
  하한 차감), 다차원 array[0..1, 1..2], 동적 array of string,
  SetLength(문자열 포함), Length/Low/High, 배열 상수
  const A: array[1..3] of Integer = (10, 20, 30)
- 인터페이스: type IFoo = interface ['{GUID}'] ... end;(GUID는
  스킵), class(TInterfacedObject, IFoo) 구현, 인터페이스 변수
  대입/호출, as/is, Supports. TInterfacedObject는 Runtime 자리
  클래스(참조 카운팅은 명목상, 실제 수명은 GC)
- Variant: Runtime Variant 구조체. 리터럴/타입값 대입과 연산
  + - * /, 비교, VarToStr/VarIsNull/VarIsEmpty, Null/Unassigned.
  타입 변수에 대입하면 명시 변환 캐스트를 삽입한다
- 타입 매핑: Integer->int, string->string, Boolean->bool,
  Double/Real->double, Char->char, TObject->object, 그 외 이름 유지
- Application.Initialize/CreateForm(TForm1, Form1)/Run 패턴
- 텍스트 DFM 파싱/직렬화 왕복 (object/속성/중첩/end),
  DFM -> InitializeComponent 코드와 OnClick 등 이벤트 연결
- VCL 컨트롤 35종(위 구조 참조) DFM -> InitializeComponent:
  컨테이너 자식 연결(그룹박스/탭시트), Items.Strings/Lines.Strings
  문자열 리스트, Checked/ItemIndex/Position/Min/Max/Interval 등
  프로퍼티, 메뉴 트리(MainMenu/PopupMenu/MenuItem), 비시각
  컴포넌트(TTimer/다이얼로그)는 필드로만 생성
- 그리드류: TStringGrid/TDrawGrid는 DataGridView 기반
  (ColCount/RowCount/FixedCols/FixedRows, Cells[col,row]/
  ColWidths/RowHeights 인덱서, Col/Row, OnClick/OnSelectCell,
  Options의 goEditing -> ReadOnly 해제; 고정 셀은 frozen+음영
  근사, OnDrawCell 미지원). TDBGrid는 DataSource 데이터셋 행
  표시 + 컬럼 자동 생성 + 선택 행/데이터셋 커서 양방향 동기화
  (셀 편집 반영 미지원). TDBEdit/TDBText/TDBNavigator는
  DataField/DataSource 연결(편집 시 AutoEdit, 이탈 시 Post,
  탐색 버튼). TTreeView Items.Add/AddChild/AddObject, Selected,
  OnChange(노드 파라미터). TListView Columns/Items/SubItems,
  ViewStyle(vsReport 등), Selected, OnClick/OnChange.
  TDataSet/TDataSource는 Changed 이벤트로 DB 컨트롤에 알린다.
  샘플 examples/07-Grids
- 폼 상속/프레임/데이터모듈: generated C# 클래스가 Delphi 상속을
  유지한다(base 생성자가 조상 컨트롤을 만들고, 자손
  InitializeComponent는 `inherited` 노드의 프로퍼티 덮어쓰기와
  신규 컨트롤만 처리). 핸들러는 virtual/override라 자손에서 같은
  이름으로 재정의하면 조상 DFM의 OnClick도 자손 핸들러를 부른다.
  OnCreate는 최하위 자손 생성자에서만 호출된다. `inline` 프레임은
  프레임 인스턴스 생성 + 프레임 필드 경유 덮어쓰기
  (this.Frame1.Button1), 데이터모듈은 TDataModule + DB 컴포넌트
  (TClientDataSet/TDataSource/ADO) DFM 생성과
  Application.CreateForm(TDataModule1, DataModule1) 변환,
  DataModule1.ClientDataSet1 같은 교차 유닛 참조를 지원한다.
  컴포넌트 참조 프로퍼티(DataSet/Connection/Menu/PopupMenu/
  ActivePage)와 Active/Connected는 InitializeComponent 끝으로
  지연 대입한다(Delphi 참조 fixup 방식). 변환은 2패스라 조상 폼/
  프레임/데이터모듈이 다른 유닛에 있어도 되고, .dpr에 없는 uses
  유닛은 참조 유닛 옆에서 찾는다. 샘플 examples/06-Inherit
- 바이너리 DFM(TPF0) 파싱: Delphi 스트리밍 포맷 전체 값 타입
  (vaNull/vaList/vaInt8/16/32/64/vaExtended/vaString/vaIdent/
  vaFalse/vaTrue/vaBinary/vaSet/vaLString/vaNil/vaCollection/
  vaSingle/vaCurrency/vaDate/vaWString/vaUTF8String), filer flags
  (inherited/inline/child pos), 구형 리소스 래퍼(FF 0A ...) 형식,
  ANSI 문자열 CP949 디코딩. 바이너리로 읽은 폼도 텍스트 DFM으로
  직렬화 가능. 실제 Delphi 4 바이너리 DFM 55개 코퍼스 파싱을
  Python 프로토타입으로 교차 확인 (C# 빌드 검증은 Windows 대기)
- 소스 인코딩 감지: UTF-8 BOM/UTF-8/CP949 (CP949 디코딩 테이블 내장)
- 3rd party shim: 프로젝트 옆 musedelphic.shims.json에 Delphi
  클래스명 -> C# 타입, 참조할 .csproj/.dll 상대 경로, uses
  유닛명, visual 여부를 선언하면, 매핑된 클래스가 DFM
  컴포넌트 생성/부모 연결/공통 속성 대입과 필드/변수 타입,
  Create에서 shim 타입으로 변환되고 생성 .csproj에 참조가
  추가된다(.dcu/.bpl은 호스팅 불가라 같은 API의 C# 재구현으로
  대응). 프로젝트 안에 같은 이름의 클래스가 있으면 그쪽이
  우선하고, 매핑 없는 미지원 컴포넌트는 TODO 주석으로
  건너뛰며, 잘못된 선언 파일은 경고 후 무시한다. 첫 팩
  MuseDelphi.Shims.Samples(TSpinEdit/TCalendar), 샘플
  examples/08-Shims. TBitBtn은 표준 VCL이라 shim 팩이 아니라
  Vcl 본체에 넣는 것이 맞다고 판단해 팩에서 제외했다
- .NET 하이브리드 문법: 기존 Delphi 소스는 그대로 두고 원하는
  곳에서만 .NET 기능을 쓴다. `uses System.Collections.Generic,
  System.IO;` -> 생성 C# `using` 지시어(Delphi 이름공간 유닛
  System.SysUtils/Vcl.Forms 등은 무시, 점 포함 비System 이름은
  생성 코드 주석을 남기고 무시, Generics.Collections는
  System.Collections.Generic으로 대응). 제네릭 타입
  `TList<string>`/`TDictionary<string, Integer>`(Delphi 표기)와
  `List<string>`/`Dictionary<string, Integer>`(.NET 표기, 타입
  인자도 Integer->int 등 매핑, 중첩 제네릭 포함) ->
  System.Collections.Generic 제네릭으로 변환하고,
  `TList<string>.Create` -> `new ...List<string>()`(제네릭/점
  경로 타입의 생성자 인자는 통과). 정적 .NET 호출
  `System.Math.Max(a, b)`/`System.DateTime.Now`는 점 경로 그대로
  통과한다. 이스케이프 해치 `DotNet.Call('System.Math.Max', a, b)`
  -> 직접 C# 호출 `System.Math.Max(a, b)`(첫 인자는 점 경로
  문자열 리터럴만 허용, 아니면 TODO 주석). 샘플
  examples/09-Hybrid. 일반 제네릭 클래스 선언
  (`type TFoo<T> = class`)은 미지원이고, 제네릭 컬렉션 변수는
  TStringList처럼 선언만으로 자동 생성된다(Assigned 의미 차이)

미구현 (대표 항목):
- 폼 상속/프레임/데이터모듈의 잔여: 조상 클래스나 프레임 클래스가
  프로젝트에 없으면(3rd party 폼 등) 경고만 내고 inherited
  컴포넌트는 생성되지 않는다. 프레임 인스턴스에 새로 추가한
  컴포넌트, 프레임 핸들러를 호스트 DFM에서 이름으로 참조하는
  경우, OnDestroy의 정확한 시점(폼 닫힘/Dispose)은 부분 지원이다.
  집합/ident(색상 등)/
  바이너리 데이터(Glyph.Data 등)/컬렉션/리스트 프로퍼티는 모델에
  보존되지만 InitializeComponent 생성에서는 TODO 주석으로 건너뛴다
- 일반 제네릭 클래스 선언(type TFoo<T> = class), 제네릭 캐스트
  (TList<string>(obj)), 포인터/메모리, asm 블록, 메서드 포인터
  일반형.
  집합/배열/인터페이스/Variant의 잔여: 열거형 타입 경계 배열
  (array[TDay]), open array 리터럴 전달([1, 2]를 array of const
  파라미터로), 다차원 SetLength, 인터페이스 GUID 기반
  QueryInterface, Variant 배열/레코드, 동적 배열의 Assigned
  (빈 배열로 초기화되어 Delphi의 nil과 다름)
- 레코드 메서드/프로퍼티, variant part(case inside record: 파싱에서
  건너뜀), indexed/default 프로퍼티(파싱에서 건너뜀, 주석 생성),
  stored/default 지시자 무시
- with는 같은 유닛에 선언된 클래스/레코드와 런타임/VCL/Indy 호환
  타입의 멤버만 한정한다. 대상 타입을 알 수 없으면 한정하지 않으며,
  지역 변수/매개변수/전역 이름과 겹치는 멤버는 그 이름이 우선한다
  (Delphi의 with 우선순위와 다를 수 있다). 레코드 대상이 lvalue가
  아니면 복사본에 써서 대입이 사라진다
- 열거형은 유닛 단위 선언만(프로시저 지역 type, 다른 유닛의 열거
  멤버 한정 미지원). case 안의 Break는 C# switch를 빠져나가므로
  루프 안 case에서 Delphi와 의미가 다를 수 있다
- 의미 분석/타입 검사 없음: 이름 풀이는 단순 매핑이라, 동명 심볼이나
  오버로드는 깨질 수 있다. Char 리터럴은 문자열로 생성되고,
  문자열 1-기반 인덱스(s[1])는 조정하지 않는다. Free는 GC 기준
  no-op으로, Create의 Owner 인자는 버리고 생성한다
- VCL 컨트롤 35종 외 전부, DB 컨트롤 잔여(DFM Items.Data/
  Columns 컬렉션, DBGrid 셀 편집 반영, TListView OnChange의
  Delphi 시그니처)와 BDE, ADO 편집 반영(UpdateBatch),
  TBitBtn 등 남은 표준 VCL 컨트롤, shim 잔여(날짜(float) DFM
  속성 변환, shim별 속성 화이트리스트), Indy 부분집합 외 전부(UDP, explicit TLS/STARTTLS,
  MIME 첨부, FTP 액티브 모드 등). TImage.Picture/Glyph 등
  바이너리 그림, Font/Color 같은 ident·집합 프로퍼티는 TODO 주석
- Roslyn 직접 컴파일/배포 형태 — 생성 .csproj를 dotnet build로 빌드하는
  방식부터 시작한다
