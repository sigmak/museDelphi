# 05-Db

`TClientDataSet` 인메모리 샘플. 외부 DB 없이 필드 정의
(`FieldDefs.Add`), 행 추가(`Append`/`Post`), 순회
(`First`/`Eof`/`Next`), `FieldByName`, `Locate`, 수정
(`Edit`/`Post`)까지 자기완결로 확인한다.

변환/빌드/실행 (compiler 폴더에서):

```powershell
dotnet src\musedelphic\bin\Release\net10.0\musedelphic.dll ..\examples\05-Db\DbDemo.dpr out-db --emit-cs
dotnet build out-db\DbDemo.csproj
out-db\bin\Debug\net10.0-windows\DbDemo.exe
```

기대 출력:

```
count=3
raven 30
sigmak 25
muse 10
locate muse: 10
after edit muse: 11
done
```

실제 DB 연결(TADOConnection/TADOQuery 등)은 .NET 10 기본
프레임워크에 SqlClient/OleDb 프로바이더가 없어 NuGet 패키지
(Microsoft.Data.SqlClient 또는 System.Data.OleDb)를 추가하고
.NET 코드에서 `TADOConnection.RegisterProvider(factory)`로
등록해야 한다. 등록 없이 열면 그 안내를 담은 예외가 난다.
