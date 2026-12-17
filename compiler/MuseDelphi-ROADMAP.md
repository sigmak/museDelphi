# MuseDelphi 로드맵

museVB의 5단계(1 컴파일러 -> 2 완성 -> 3 디자이너 -> 4 IDE -> 5 배포)를
따른다. 각 단계는 Windows에서 빌드/실행 검증까지가 완료 조건이다.

## 1단계: 컴파일러 (뼈대 v0.1.0, 완료 2026-12-16)

- [x] 저장소 구조, 프로젝트 분리 (Runtime/Vcl/Indy/Compiler.Core/CLI)
- [x] 손으로 쓴 재귀 하강 파서, AST, C# 코드 생성 (부분집합)
- [x] .dpr 파싱, 텍스트 DFM 파싱/왕복, DFM -> InitializeComponent
- [x] 콘솔 샘플(Hello), 폼 샘플(01-Calculator), 적합성 하네스 골격
- [x] Windows 첫 빌드, 컴파일 오류 수정, 샘플 변환/실행 확인 (Hello, Calculator)
- [x] 적합성 하네스 통과 확인 (41/41, 이후 케이스 1개 추가), 케이스 누적 시작

## 2단계: 언어/VCL 완성 (2026-12-17 완료)

- [x] try/except/finally, raise, case, 열거형 (2026-12-16 구현,
  2026-12-17 Language 샘플 실행으로 검증)
- [x] with, 레코드, 프로퍼티 (2026-12-17 구현, Language 샘플 실행 검증)
- [x] 집합, 배열, 인터페이스, Variant 부분 지원 (2026-12-17 구현,
  Language 샘플 실행 검증): 집합은 Runtime TSet(서수 집합, 값 복사,
  in/Include/Exclude/+ - */비교), 정적 배열은 Delphi 경계 유지 +
  인덱스 오프셋 차감(다차원 포함), 동적 배열 SetLength/Length/
  Low/High, 배열 상수, 인터페이스 선언(GUID 스킵)/구현/
  as/is/Supports, TInterfacedObject 자리, Variant 구조체
  (암시 변환 입력, 명시 변환 출력, 연산/비교, Null/Unassigned).
  Language 샘플 확장, 검사 22개 추가(총 164개 예상)
- [x] 바이너리 DFM 파싱 (TPF0 + 구형 리소스 래퍼, 전 값 타입,
  filer flags; Delphi 4 코퍼스 55개 Python 교차 확인,
  2026-12-17 02-CalculatorBinary 실행 검증)
- [x] 폼 상속/프레임/데이터 모듈 (2026-12-17 구현, 06-Inherit
  실행 검증): C# 클래스 상속 방식(base 생성자가 조상 컨트롤 생성,
  자손 InitializeComponent는 inherited 덮어쓰기 + 신규 컨트롤만),
  핸들러 virtual/override, OnCreate는 최하위 자손에서만 호출,
  inline 프레임 임베드(프레임 필드 경유 덮어쓰기), TDataModule +
  DB 컴포넌트(TClientDataSet/TDataSource/ADO) DFM 생성, 컴포넌트
  참조(DataSet/Connection 등)와 Active/Connected 지연 대입,
  프로젝트 전체 컨텍스트(ProjectContext)와 uses 형제 유닛 탐색.
  샘플 examples/06-Inherit, 검사 15개 추가(총 179개 예상)
- [x] VCL 컨트롤 확장 1차 (2026-12-17 구현, 03-Controls 실행 검증.
  ItemIndex 순서/메뉴 겹침 수정 포함):
  TGroupBox/TRadioButton/TComboBox/TListBox/TImage/TShape/TBevel/
  TStaticText/TProgressBar/TTrackBar/TUpDown/TDateTimePicker/
  TPageControl/TTabSheet/TTimer/TMainMenu/TMenuItem/TPopupMenu/
  TOpenDialog/TSaveDialog (기존 7종 포함 27종), Items.Strings,
  메뉴 트리, 비시각 컴포넌트 처리. 그리드/트리뷰/리스트뷰는 다음
- [x] Indy 확장 (2026-12-17 구현, 04-Indy 에코 실행 검증):
  TIdTCPClient 확장(타임아웃/IOHandler/ReadString/ReadChar),
  TIdTCPServer(연결당 스레드, OnExecute/OnConnect/OnDisconnect,
  TIdContext/TIdPeerThread 양쪽 핸들러), TIdHTTP Get/Post +
  Request/ResponseCode, TIdFTP(패시브, TcpClient 직접 구현
  USER/PASS/PASV/LIST/RETR/STOR/CWD), TIdSMTP + TIdMessage,
  TIdPOP3(STAT/RETR/DELE), SSL IOHandler 자리(SslStream,
  implicit TLS). 샘플 examples/04-Indy (루프백 에코)
- [x] DB (2026-12-17 구현, 05-Db 실행 검증): 새 프로젝트
  MuseDelphi.Db. TDataSet 코어(DataTable 인메모리 커서,
  탐색/편집 상태/Locate/단순 등식 Filter/이벤트 자리),
  TClientDataSet(FieldDefs + CreateDataSet), TDataSource 모델,
  TADOConnection/TADOQuery/TADOTable/TADODataSet/TADOCommand.
  실제 DB 프로바이더는 .NET 10 기본 프레임워크에 없어 NuGet
  (Microsoft.Data.SqlClient/System.Data.OleDb) + RegisterProvider
  등록 훅 방식. 샘플 examples/05-Db (인메모리 자기완결)
- [x] 그리드류 컨트롤 (2026-12-17 구현, 07-Grids 실행 검증):
  TStringGrid/TDrawGrid(DataGridView 기반, ColCount/RowCount/
  FixedCols/FixedRows는 frozen+음영으로 근사, Cells/ColWidths/
  RowHeights 인덱서, Col/Row, OnSelectCell, Options의 goEditing
  -> ReadOnly), TDBGrid(DataSource 행 표시, 컬럼 자동 생성,
  선택 행 <-> 데이터셋 커서 양방향 동기화), TDBEdit/TDBText/
  TDBNavigator(DataField/DataSource, 편집/포스트, 탐색 버튼),
  TTreeView(Items.Add/AddChild/AddObject, Selected, OnChange),
  TListView(Columns/Items/SubItems, ViewStyle, Selected).
  TDataSet/TDataSource 변경 알림(Changed 이벤트) 추가,
  Vcl이 Db를 참조. 샘플 examples/07-Grids, 검사 14개 추가
  (총 193개 예상). DFM Items.Data/Columns 컬렉션, OnDrawCell,
  DBGrid 셀 편집 반영은 TODO
- [x] 3rd party shim 프레임워크 + 첫 팩 1종 (2026-12-17 구현,
  08-Shims 실행 검증): 프로젝트 옆 musedelphic.shims.json 선언
  (Delphi 클래스명 -> C# 타입, 참조 .csproj/.dll 상대 경로,
  uses 유닛명, visual 여부). 매핑된 클래스는 DFM 컴포넌트
  생성/부모 연결/공통 속성 대입, 필드/변수 타입, Create가
  shim 타입으로 변환되고 생성 .csproj에 참조가 추가된다.
  프로젝트 안에 같은 이름의 클래스가 있으면 그쪽 우선,
  매핑 없는 컴포넌트는 TODO 주석 유지, 잘못된 선언 파일은
  경고 후 무시. 첫 팩 MuseDelphi.Shims.Samples: Delphi
  Samples의 TSpinEdit(NumericUpDown 기반)/TCalendar
  (MonthCalendar 기반). TBitBtn은 표준 VCL이라 shim 팩이
  아니라 Vcl 본체행으로 판단해 제외. 샘플 examples/08-Shims,
  검사 10개 추가(총 203개 예상). 날짜(float) DFM 속성 변환,
  shim별 속성 화이트리스트는 TODO
- [x] .NET 하이브리드 문법 (2026-12-17 구현, 09-Hybrid 실행 검증):
  uses System.* -> 생성 C# using(Delphi 이름공간 유닛
  System.SysUtils/Vcl.Forms 등은 무시, 점 포함 비System은 주석
  후 무시, Generics.Collections -> System.Collections.Generic),
  제네릭 타입 TList<T>/TDictionary<K,V>와 List<T>/
  Dictionary<K,V>(타입 인자 매핑, 중첩, 별칭 해결) ->
  System.Collections.Generic 제네릭, TList<string>.Create와
  점 경로 .NET 타입 Create(생성자 인자 통과), 정적 .NET 호출
  System.Math.Max/System.DateTime.Now 점 경로 통과,
  DotNet.Call('System.Math.Max', a, b) -> 직접 C# 호출
  (문자열 리터럴 대상만, 아니면 TODO 주석). 제네릭 타입 식은
  <...> 뒤에 '.'가 올 때만 투기적으로 파싱해 비교 연산자와
  충돌하지 않는다. 샘플 examples/09-Hybrid, 검사 14개 추가
  (총 217개 예상). 일반 제네릭 클래스 선언/제네릭 캐스트는
  미지원, 제네릭 컬렉션은 선언만으로 자동 생성(TStringList
  선례, Assigned 의미 차이)

2단계 완료 (2026-12-17): 전 항목 구현 + 샘플 실행 검증.
적합성 총수(217개 예상)는 미보고.

## 3단계: 디자이너

- [x] 첫 묶음 캔버스 편집 (2026-12-17 구현, Windows 확인 대기):
  Designer.Core 확장(위치 지정 추가/컨테이너 내 추가/고유 이름,
  이동/크기 조절, 속성 설정, 이름 변경, 부모 조회, 8px 그리드
  스냅 순수 함수, 텍스트 DFM 저장 — 바이너리 DFM을 열면 텍스트로
  저장됨), DesignCanvas(DFM을 실제 WinForms 컨트롤 근사로 렌더링,
  중첩 컨테이너 재귀, 비시각/미지원은 이름표 박스, 클릭 선택 +
  선택 테두리/우하단 핸들, 드래그 이동, 핸들 크기 조절, Delete
  삭제, 방향키 미세 이동(Shift 1px), 팔레트 선택 후 캔버스 클릭
  배치), Object Inspector(공통 속성 표시/편집, 이름 편집),
  셸(Open/Save/Save As, 스냅 토글, 제목에 파일명/수정 * 표시,
  인자로 .dfm 열기, 인자 없으면 빈 폼). 검사 12개 추가
  (총 229개 예상)
- [x] 두 번째 묶음 편집 기능 (2026-12-17 구현, Windows 확인
  대기): 다중 선택(Shift/Ctrl 토글, Ctrl+A, 러버밴드 영역 선택),
  그룹 이동, 8방향 크기 핸들, undo/redo(직렬화 스냅샷 스택,
  드래그 트랜잭션 1단계), 정렬 6방향/같은 크기/가로·세로 간격
  분배, 복사/잘라내기/붙여넣기(자체 클립보드 마커, 이름 충돌
  자동 변경)/복제, 잠금(Locked, 이동/크기/삭제 방지), 앞/뒤
  순서(DFM 자식 순서), 우클릭 컨텍스트 메뉴, 툴바 undo/redo/
  정렬 버튼, 그리드 점 토글, 상태 표시줄(선택 개수/마우스 좌표/
  위치·크기), 다중 선택 인스펙터(공통 속성, 일괄 편집).
  검사 15개 추가 (총 244개 예상)
- [x] UI 현대화 (2026-12-17 구현, 사용자 PC 확인 대기):
  플랫 라이트 테마(Theme: 회색 배경/흰 표면/얇은 보더/파란
  액센트/Segoe UI), 팔레트 카테고리 그룹(Standard/Additional/
  Data Controls/Data Access/System/Menus & Dialogs)+검색 필터+
  코드로 그린 16x16 아이콘, Object Inspector 헤더/카테고리
  그룹/Properties·Events 탭(Events는 DFM에 저장된 On* 속성을
  읽기 전용으로 표시, 편집은 미구현), 캔버스 그림자 카드+
  폼 제목 바 흉내, 툴바/상태바/스플리터 플랫화. 다크 테마는
  범위 밖
- [x] 세 번째 묶음 핸들/인스펙터/이벤트 (2026-12-18 구현,
  사용자 PC 확인 대기): 리사이즈 핸들 히트 테스트를 표면
  좌표 기준 핸들 중심 ±7px로 수정(핸들이 컨트롤 밖에 그려져
  클릭이 표면/이웃 컨트롤로 빠지던 문제, hover 리사이즈
  커서, 루트 폼 핸들 포함), 클래스별 속성 카탈로그
  (35종+루트, 카테고리/기본값/편집 종류, 기본값 뮤트 표시,
  bool/enum/색상 드롭다운, 숫자 검증, 기본값 복귀 시 DFM
  제거, 카탈로그 외 속성은 Other 표시), 이벤트 카탈로그
  (VCL 래퍼가 실제 구현한 이벤트만), 이벤트 탭 편집/해제,
  더블클릭 기본 핸들러명 생성, 옆 .pas에 선언+본문 스텁
  추가(인코딩 보존, 이미 있으면 무변경). 검사 14개 추가
  (총 258개 예상)
- 남은 것: 줌, 속성 편집기 심화(집합/문자열 목록 전용
  편집기), 미구현 VCL 이벤트 확장
- Handel의 디자이너 UX 개념 참고 (코드 복사 아님)

## 4단계: IDE

- 프로젝트 탐색기, 코드 편집기(구문 강조), 디자인/코드 전환,
  Build/Make/Run, 오류 목록과 줄 점프, 최근 프로젝트

## 5단계: 배포

- 배포 형태 (framework 기본 등), 릴리스 패키지, 문서 정리
- Handel 자체를 변환하는 도그푸딩 시험
