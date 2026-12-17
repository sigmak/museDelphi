# Windows 검증 체크리스트

뼈대 v0.1.0의 Windows 검증 기록. 아래 순서로 확인하고 결과를 기록한다.

## 첫 빌드

- [ ] .NET 10 SDK 설치 확인 (`dotnet --info`)
- [x] `cd compiler && dotnet build MuseDelphi.slnx -c Release` (2026-12-16 첫 실행: 11개 중 10개 성공)
- [x] 빌드 오류 기록 후 수정 (아래 기록 참조)
- [x] 재빌드: 경고 없이 성공 (2026-12-16)
- [ ] Visual Studio 2026에서 MuseDelphi.slnx 열기 확인

## 적합성 하네스

- [x] `dotnet tests/MuseDelphi.Conformance/bin/Release/net10.0/MuseDelphi.Conformance.dll`
- [x] 41 passed, 0 failed (2026-12-16)
- [x] 98 passed, 0 failed (바이너리 DFM 묶음, 2026-12-17 실행 검증과 함께)
- [ ] 115 passed, 0 failed (VCL 컨트롤 확장 묶음. 112/113에서 낡은
      bindfm 검사 수정, ItemIndex 순서/메뉴 겹침 검사 추가)
- [ ] 130 passed, 0 failed (Indy 확장 묶음, indy 검사 15개 추가)
- [ ] 142 passed, 0 failed (DB 묶음, db 검사 12개 추가)
- [ ] 164 passed, 0 failed (언어 완성 묶음: 집합/배열/인터페이스/
      Variant 검사 22개 추가)
- [ ] 179 passed, 0 failed (폼 상속/프레임/데이터모듈 묶음:
      inherit/frame/datamodule/db dfm/compiler 검사 15개 추가)
- [ ] 193 passed, 0 failed (그리드류 컨트롤 묶음:
      grid/dbgrid/dbctl/tree/list 검사 14개 추가)
- [ ] 203 passed, 0 failed (3rd party shim 묶음:
      shim 검사 10개 추가)
- [ ] 217 passed, 0 failed (.NET 하이브리드 문법 묶음:
      hybrid 검사 14개 추가)
- [ ] 229 passed, 0 failed (디자이너 캔버스 묶음:
      designer 검사 12개 추가)
- [ ] 244 passed, 0 failed (디자이너 편집 묶음:
      designer 검사 15개 추가)
- [ ] 258 passed, 0 failed (디자이너 핸들/인스펙터/이벤트 묶음:
      designer 검사 14개 추가)
- [ ] 디자이너: 선택 컨트롤 8방향 핸들(컨트롤 밖 부분 포함)
      드래그로 크기 조절, hover 커서 변경, 루트 폼 핸들
- [ ] 디자이너: 인스펙터 전체 속성 표시(기본값 뮤트),
      bool/enum/색상 드롭다운, 숫자 검증
- [ ] 디자이너: 이벤트 탭 더블클릭 핸들러 생성 + 옆 .pas
      스텁 추가, 이름 편집/해제 DFM 반영

## 샘플 변환/실행

- [x] Hello: musedelphic으로 변환 -> 생성 프로젝트 dotnet build -> 실행,
      WriteLn/for/함수 출력 확인 (2026-12-16, "Hello from museDelphi",
      1..5 squared 출력)
- [x] 01-Calculator: 변환 -> 빌드 -> 실행, 폼 표시, 버튼 클릭 시
      Label 갱신 확인 (2026-12-16, 창 표시와 더하기 결과 확인.
      괄호 없는 멤버 호출 수정 842f910 후)
- [x] Language: 변환 -> 빌드 -> 실행, try/case/열거형 기대 출력
      확인 (2026-12-17, weekday Ord=2 / mid / caught / finally /
      outer: boom / empty raise caught)
- [x] Language 확장: with/레코드/프로퍼티 추가 후 변환 -> 빌드 -> 실행,
      기존 6줄 뒤에 point 3,4 / raven (30) / 5 31 출력 확인 (2026-12-17)
- [x] 02-CalculatorBinary: 바이너리 Unit1.dfm 생성 -> 변환 -> 빌드
      -> 실행, 창 표시와 더하기 확인 (2026-12-17)
- [x] 03-Controls: 변환 -> 빌드 -> 실행, 메뉴바/그룹박스/라디오/
      콤보/리스트/프로그레스바 표시, 타이머 진행, Apply 라벨 갱신
      확인 (2026-12-17 캡처. ItemIndex 순서 수정 후. 메뉴바가
      상단 컨트롤을 가리는 문제는 메뉴 높이만큼 내리는 수정 후
      정상 표시 확인)
- [x] 04-Indy: 변환 -> 빌드 -> 실행, 루프백 에코 서버/클라이언트
      출력 확인 (2026-12-17, "server replied: echo: hello" / "done".
      적합성 129/130 후 검사 기대값 수정, 총수 재확인은 미보고)
- [x] 05-Db: 변환 -> 빌드 -> 실행, TClientDataSet 인메모리
      출력 확인 (2026-12-17, count=3 / 순회 3줄 / locate muse: 10 /
      after edit muse: 11 / done. 적합성 총수는 미보고)

- [x] Language 확장 2: 집합/배열/인터페이스/Variant 추가 후
      변환 -> 빌드 -> 실행, 기존 9줄 뒤에 wed in days / overlap sat /
      mon excluded / squares 55 score 20 / grid 15 / names 3 b /
      hello greeter 2 / supports greeter / variant 42 /
      variant hello / variant total 7 / variant null 출력 확인
      (2026-12-17 실행 검증. 적합성은 수정 전 163/164,
      Null 매핑 수정 후 총수는 미보고)

- [x] 06-Inherit: 변환 -> 빌드 -> 실행, 창 제목 Inherited main
      form, Inherited label (overridden)/Inherited button/Data:
      raven 30/프레임 표시, Inherited button 클릭 시 Derived
      handler clicked, Next record 클릭 시 Data: muse 10 ->
      raven 30, Frame button 클릭 시 Frame button clicked 확인
      (2026-12-17 버튼 클릭 시 레이블 변경 확인. 데이터모듈
      SuspendLayout 수정 후. 적합성 총수는 미보고)

- [x] 07-Grids: 변환 -> 빌드 -> 실행, StringGrid 고정 행/열과
      셀 선택 레이블(Selected 1,1 = raven), TreeView 노드 선택
      레이블(Node: Apple), ListView vsReport 행 클릭 레이블
      (Item: raven), DBGrid 세 행 표시와 첫 행 선택, DBEdit
      raven/DBText 30 표시, DBGrid 행 클릭 시 DBEdit/DBText
      동기화, DBNavigator/Next (code) 버튼으로 데이터셋 이동 시
      DBGrid 선택 행 동기화, DBEdit 수정 후 이동 시 DBGrid 반영
      확인 (2026-12-17 실행 확인. Add 인자 호출/프로그램명 충돌
      수정 후. 적합성 총수는 미보고)

- [x] 08-Shims: 변환 시 `shims: loaded 2 mapping(s)` 출력,
      생성 Shims.csproj에 MuseDelphi.Shims.Samples 참조 포함,
      빌드 -> 실행, 창 제목 Shims, SpinEdit 값 5(범위 0..10)와
      2026년 12월 달력(17일 선택, 월요일 시작), 레이블
      `Value: 5 / Date: 2026-12-17` 표시, SpinEdit 값 변경과
      달력 날짜 선택 시 레이블 갱신 확인 (2026-12-17 실행 확인.
      적합성 총수는 미보고)
- [x] 09-Hybrid: 변환 -> 빌드 -> 실행, count=3 / raven /
      sigmak / muse / raven age=30 / max=7 / min=3 /
      path=a\b.txt / via DotNet.Call 출력 확인 (2026-12-17 실행
      확인. 적합성 총수는 미보고)
- [ ] 생성 C#를 눈으로 확인 (--emit-cs)

## 셸

- [x] MuseDelphi.Designer 실행, 팔레트/인스펙터 표시 확인 (2026-12-16)
- [ ] MuseDelphi.Designer 캔버스 편집: 인자 없이 실행 시 빈 폼,
      팔레트에서 Button 선택 후 캔버스 클릭 배치(Button1), 클릭
      선택 테두리, 드래그 이동(8px 스냅), 우하단 핸들 크기 조절,
      방향키 이동, Delete 삭제, Object Inspector에서 Caption/
      Left/Width 편집 시 캔버스 반영, 제목 * 표시, Save로 텍스트
      DFM 저장 후 다시 열기, 기존 예제 DFM(예: 01-Calculator
      Unit1.dfm) 인자로 열어 렌더링/편집 확인, 100% 배율에서
      하단 잘림 없음
- [ ] MuseDelphi.Designer 편집 기능: Shift/Ctrl 클릭 다중 선택,
      빈 영역 드래그 러버밴드 선택, 그룹 드래그 이동, 8방향
      핸들 크기 조절, Ctrl+Z/Y undo/redo(드래그 1회=1단계),
      툴바/우클릭 메뉴 정렬(왼쪽/가운데/오른쪽/위/중간/아래)·
      같은 크기·간격 분배, Ctrl+C/X/V/D 복사/잘라내기/붙여넣기/
      복제(이름 자동 변경), 잠금 시 이동/삭제 방지, 앞/뒤 순서,
      그리드 점 토글, 상태 표시줄(선택 개수/좌표/위치·크기),
      다중 선택 시 인스펙터 공통 속성 편집
- [ ] MuseDelphi.Designer UI 현대화 확인 (사용자 PC 확인 대기):
      플랫 라이트 테마 일관 적용, 팔레트 카테고리/검색/아이콘/
      선택 하이라이트, 인스펙터 헤더·카테고리 그룹·
      Properties/Events 탭(Events 읽기 전용), 캔버스 그림자
      카드와 폼 제목 바, 툴바/상태바 플랫, 기존 배치/이동/
      리사이즈/러버밴드/우클릭 메뉴/단축키 동작 유지,
      100% 배율에서 잘림 없음
- [x] MuseDelphi.IDE 실행, 프로젝트 경로 입력과 빌드 명령 표시 확인 (2026-12-16, Hello.dpr)

## 기록

| 날짜 | 항목 | 결과 |
|---|---|---|
| 2026-12-16 | 첫 빌드 | 1 오류 86 경고. 오류: Conformance Program.cs(208) `Compiler.CompileProject`가 `MuseDelphi.Compiler` 네임스페이스로 해석됨 -> `MuseDelphi.Compiler.Core.Compiler`로 한정. 경고 대부분 Nullable enable 때문 -> museVB처럼 disable. Vcl OnClick 4곳 `new` 추가. 재빌드 성공, 적합성 41/41. Hello 변환/빌드/실행 성공 (라이브러리 경로 off-by-one 수정 fd2b748 후) |
