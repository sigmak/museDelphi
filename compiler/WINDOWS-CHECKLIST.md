# Windows 검증 체크리스트

뼈대 v0.1.0은 작성 환경에 .NET SDK가 없어 **빌드/실행 검증을 하지
못했다**. Windows에서 아래 순서로 확인하고, 결과를 이 파일에 기록한다.

## 첫 빌드

- [ ] .NET 10 SDK 설치 확인 (`dotnet --info`)
- [ ] `cd compiler && dotnet build MuseDelphi.slnx -c Release`
- [ ] 빌드 오류 목록 기록 (프로젝트/파일/메시지) 후 수정
- [ ] Visual Studio 2026에서 MuseDelphi.slnx 열기 확인

## 적합성 하네스

- [ ] `dotnet tests/MuseDelphi.Conformance/bin/Release/net10.0/MuseDelphi.Conformance.dll`
- [ ] 통과/실패 개수 기록, 실패 케이스 수정

## 샘플 변환/실행

- [ ] Hello: musedelphic으로 변환 -> 생성 프로젝트 dotnet build -> 실행,
      WriteLn/for/함수 출력 확인
- [ ] 01-Calculator: 변환 -> 빌드 -> 실행, 폼 표시, 버튼 클릭 시
      Label 갱신 확인
- [ ] 생성 C#를 눈으로 확인 (--emit-cs)

## 셸

- [ ] MuseDelphi.Designer 실행, 팔레트/인스펙터 표시 확인
- [ ] MuseDelphi.IDE 실행, 프로젝트 경로 입력과 빌드 명령 표시 확인

## 기록

| 날짜 | 항목 | 결과 |
|---|---|---|
| | | |
