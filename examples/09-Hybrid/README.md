# 09-Hybrid

.NET 하이브리드 문법 콘솔 샘플. 기존 Delphi 코드는 그대로 두고,
원하는 곳에서만 .NET 기능을 Object Pascal 문법으로 쓴다.
외부 파일/네트워크 없이 자기완결로 확인한다.

- `uses System.Collections.Generic, System.IO;` -> 생성 C#의
  `using System.Collections.Generic;` / `using System.IO;`
- `TList<string>` / `Dictionary<string, Integer>` 제네릭 타입과
  `TList<string>.Create` -> `System.Collections.Generic.List<string>`
  등 .NET 제네릭으로 변환 (타입 인자도 Integer->int처럼 매핑)
- `System.Math.Max(3, 7)`, `System.IO.Path.Combine(...)` 같은
  정적 .NET 호출은 점 경로 그대로 통과
- `DotNet.Call('System.Math.Min', 3, 7)` 이스케이프 해치는
  직접 C# 호출 `System.Math.Min(3, 7)`로 변환. 첫 인자는
  문자열 리터럴만 허용한다

변환/빌드/실행 (compiler 폴더에서):

```powershell
dotnet src\musedelphic\bin\Release\net10.0\musedelphic.dll ..\examples\09-Hybrid\Hybrid.dpr out-hybrid --emit-cs
dotnet build out-hybrid\Hybrid.csproj
out-hybrid\bin\Debug\net10.0-windows\Hybrid.exe
```

기대 출력 (path 줄의 구분자는 Windows 기준 `\`):

```
count=3
raven
sigmak
muse
raven age=30
max=7
min=3
path=a\b.txt
via DotNet.Call
```

한계: 일반 제네릭 클래스 선언(`type TFoo<T> = class`)은 아직
지원하지 않는다. 제네릭 컬렉션 변수는 TStringList처럼 선언만으로
자동 생성되므로(Delphi의 nil과 다름) `Assigned(names)` 의미가
다르다. 점 포함 비System uses는 생성 코드에 주석을 남기고
무시한다.
