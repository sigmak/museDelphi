# 07-Grids

그리드류 컨트롤 샘플: TStringGrid, TDBGrid + TDBNavigator +
TDBEdit/TDBText, TTreeView, TListView를 한 폼에 올리고,
데이터모듈의 TClientDataSet(raven 30 / muse 10 / sigmak 25)을
DataSource로 연결한다.

변환/빌드/실행 (compiler 폴더에서):

```powershell
dotnet run --project src\musedelphic -c Release -- ..\examples\07-Grids\Grids.dpr out-grids --emit-cs
dotnet build out-grids\Grids.csproj
.\out-grids\bin\Debug\net10.0-windows\Grids.exe
```

기대 동작:

- 창 제목 `Grids`. 왼쪽 위 StringGrid에 고정 행/열(회색)과
  Name/Age 헤더, raven/muse 두 행이 보인다. 셀을 선택하면
  아래 레이블이 `Selected 1,1 = raven`처럼 바뀐다(처음 표시될 때
  첫 셀이 선택되며 레이블이 한 번 바뀔 수 있다).
- 오른쪽 위 TreeView에 Fruit(Apple, Banana), Vegetable(Carrot)이
  펼쳐져 보이고, 노드를 고르면 레이블이 `Node: Apple`처럼
  바뀐다. ListView는 vsReport로 Name/Age 컬럼과 두 행이 보이고,
  행을 클릭하면 레이블이 `Item: raven`처럼 바뀐다.
- 아래 DBGrid에 Name/Age 컬럼과 세 행이 보이고 첫 행(raven)이
  선택되어 있다. DBEdit에는 `raven`, DBText에는 `30`이 보인다.
- DBGrid에서 다른 행을 클릭하면 DBEdit/DBText가 그 행 값으로
  바뀐다(그리드 -> 데이터셋). DBNavigator의 `>`/`<` 버튼이나
  `Next (code)` 버튼을 누르면 DBGrid 선택 행과 DBEdit/DBText가
  함께 이동한다(데이터셋 -> 그리드). 마지막 행에서 Next를
  누르면 첫 행으로 돌아온다.
- DBEdit의 이름을 고치고 다른 컨트롤로 이동하면 데이터셋에
  반영되어 DBGrid의 이름도 바뀐다.
