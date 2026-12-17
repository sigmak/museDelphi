# 06-Inherit

폼 상속 / 프레임 / 데이터모듈 샘플. 자기완결(외부 DB 없음).

- `BaseUnit`: 조상 폼 `TBaseForm` (라벨 + 버튼, 버튼 핸들러 포함)
- `MainUnit`: `TMainForm = class(TBaseForm)`. DFM은
  `inherited MainForm`으로 조상 라벨/버튼 캡션을 덮어쓰고,
  새 컨트롤(`DataLabel`, `NextButton`)과 인라인 프레임을 추가한다.
  버튼 핸들러는 조상과 같은 이름(`Button1Click`)으로 재정의되어,
  DFM에 OnClick을 다시 적지 않아도 자손 핸들러가 호출된다.
- `FrameUnit`: `TInfoFrame = class(TFrame)` (라벨 + 버튼).
  메인 폼에 `inline InfoFrame1`로 임베드되고, 프레임 라벨 캡션은
  호스트 DFM에서 덮어쓴다.
- `DataModUnit`: `TDataModule1 = class(TDataModule)`.
  `TClientDataSet` + `TDataSource`를 담고, OnCreate에서 인메모리
  행 2개(raven 30, muse 10)를 채운다. `.dpr`에서 메인 폼보다
  먼저 `Application.CreateForm(TDataModule1, DataModule1)`로 만든다.

기대 동작: 창 제목 `Inherited main form`, 상단에
`Inherited label (overridden)` 라벨과 `Inherited button` 버튼,
그 아래 `Data: raven 30` 라벨과 `Next record` 버튼, 하단에
프레임(`Frame label (overridden in host)` + `Frame button`)이 보인다.

- `Inherited button` 클릭 -> 상단 라벨이
  `Derived handler clicked`로 바뀐다 (조상 핸들러가 아님).
- `Next record` 클릭 -> `Data: muse 10`, 다시 클릭하면
  `Data: raven 30`으로 돌아온다.
- 프레임의 `Frame button` 클릭 -> 프레임 라벨이
  `Frame button clicked`로 바뀐다.

변환/빌드/실행 (compiler 폴더에서):

```powershell
dotnet build MuseDelphi.slnx -c Release
dotnet src\musedelphic\bin\Release\net10.0\musedelphic.dll ..\examples\06-Inherit\Inherit.dpr out-inherit --emit-cs
dotnet build out-inherit\Inherit.csproj
out-inherit\bin\Debug\net10.0-windows\Inherit.exe
```

아직 Windows에서 검증되지 않았다. `compiler/WINDOWS-CHECKLIST.md` 참조.
