using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    public class CompilerOptions
    {
        /// <summary>Also copy generated C# next to the .csproj.</summary>
        public bool EmitCs;

        /// <summary>
        /// Directory containing MuseDelphi.Runtime/Vcl/Indy/Db project
        /// folders (compiler/src). Generated .csproj references them by
        /// absolute path; a portable reference scheme is future work.
        /// </summary>
        public string LibraryDirectory;
    }

    public class CompileResult
    {
        public string ProjectName = "";
        public string OutputDirectory = "";
        public string ProjectFile = "";
        public List<string> GeneratedFiles = new List<string>();
        public List<string> Messages = new List<string>();
    }

    /// <summary>
    /// Project conversion: .dpr/.pas (+ sibling .dfm) -> generated C#
    /// under obj/ plus a .csproj. Building the generated project is
    /// done by dotnet build; Roslyn direct compilation is future work.
    ///
    /// Conversion is two passes: parse every unit first and build a
    /// ProjectContext, then generate. Form inheritance, frames and
    /// data modules need the whole project in view because the
    /// ancestor form / frame class / data module usually lives in
    /// another unit. Units named in a uses clause but not listed in
    /// the .dpr are looked up next to the referencing unit (and the
    /// .dpr), like a Delphi search path with one entry.
    /// </summary>
    public static class Compiler
    {
        private class ParsedUnit
        {
            public string Name;
            public string Path;
            public UnitNode Unit;
            public DfmNode Dfm;
        }

        public static CompileResult CompileProject(
            string inputPath, string outputDirectory, CompilerOptions options)
        {
            options = options ?? new CompilerOptions();
            string inputFull = Path.GetFullPath(inputPath);
            string inputDir = Path.GetDirectoryName(inputFull);
            string ext = Path.GetExtension(inputFull).ToLowerInvariant();

            var result = new CompileResult();
            result.OutputDirectory = Path.GetFullPath(outputDirectory);
            string objDir = Path.Combine(result.OutputDirectory, "obj");
            Directory.CreateDirectory(objDir);

            var pending = new Queue<KeyValuePair<string, string>>();
            bool isConsole = false;

            if (ext == ".dpr")
            {
                string dprSource = SourceText.ReadFile(inputFull);
                DprModel dpr = DprModel.Parse(dprSource);
                result.ProjectName = dpr.Name;
                isConsole = dpr.IsConsole;
                pending.Enqueue(new KeyValuePair<string, string>(
                    dpr.Name, inputFull));
                foreach (UsesEntry entry in dpr.Units)
                {
                    if (entry.Path == null) continue; // RTL/VCL unit
                    string unitPath = Path.GetFullPath(
                        Path.Combine(inputDir, entry.Path.Replace('\\', '/')));
                    if (!File.Exists(unitPath))
                    {
                        result.Messages.Add("warning: unit file not found: " + entry.Path);
                        continue;
                    }
                    pending.Enqueue(new KeyValuePair<string, string>(
                        entry.Name, unitPath));
                }
            }
            else if (ext == ".pas")
            {
                result.ProjectName = Path.GetFileNameWithoutExtension(inputFull);
                pending.Enqueue(new KeyValuePair<string, string>(
                    result.ProjectName, inputFull));
            }
            else
            {
                throw new ArgumentException(
                    "Input must be a .dpr or .pas file: " + inputPath);
            }

            // Pass 1: parse all units (discovering uses-clause units
            // next to the referencing file) and their DFMs.
            var parsed = new List<ParsedUnit>();
            var loadedPaths = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            var loadedNames = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            while (pending.Count > 0)
            {
                KeyValuePair<string, string> unitFile = pending.Dequeue();
                string fullPath = Path.GetFullPath(unitFile.Value);
                if (!loadedPaths.Add(fullPath)) continue;
                string source = SourceText.ReadFile(fullPath);
                UnitNode unit = new Parser(source).ParseUnit();
                if (unit.IsConsole) isConsole = true;
                loadedNames.Add(unit.Name);

                DfmNode dfm = null;
                string dfmPath = Path.ChangeExtension(fullPath, ".dfm");
                if (File.Exists(dfmPath))
                {
                    try
                    {
                        // Text or binary (TPF0) DFM, by signature.
                        dfm = DfmModel.ParseBytes(File.ReadAllBytes(dfmPath));
                    }
                    catch (Exception ex)
                    {
                        if (!(ex is FormatException) &&
                            !(ex is NotSupportedException))
                            throw;
                        result.Messages.Add("warning: " +
                            Path.GetFileName(dfmPath) + ": " + ex.Message);
                    }
                }
                parsed.Add(new ParsedUnit
                {
                    Name = unit.Name,
                    Path = fullPath,
                    Unit = unit,
                    Dfm = dfm
                });

                string unitDir = Path.GetDirectoryName(fullPath);
                foreach (UsesEntry entry in unit.Uses)
                {
                    if (loadedNames.Contains(entry.Name)) continue;
                    string found = null;
                    if (entry.Path != null)
                    {
                        string candidate = Path.GetFullPath(Path.Combine(
                            unitDir, entry.Path.Replace('\\', '/')));
                        if (File.Exists(candidate)) found = candidate;
                    }
                    if (found == null)
                        found = FindSiblingUnit(unitDir, entry.Name) ??
                            FindSiblingUnit(inputDir, entry.Name);
                    if (found != null &&
                        !loadedPaths.Contains(Path.GetFullPath(found)))
                        pending.Enqueue(new KeyValuePair<string, string>(
                            entry.Name, found));
                }
            }

            var context = new ProjectContext();
            // Third-party shims declared next to the project file;
            // a missing file is normal, a malformed one warns.
            context.Shims = ShimSet.LoadFromDirectory(
                inputDir, result.Messages);
            foreach (ParsedUnit unit in parsed)
                context.AddUnit(unit.Unit, unit.Dfm);
            WarnMissingAncestors(result, parsed, context);

            // Pass 2: generate, with the whole project in view.
            foreach (ParsedUnit unit in parsed)
            {
                string code = CodeGen.Generate(
                    unit.Unit, unit.Dfm, context);
                string csPath = Path.Combine(objDir, unit.Unit.Name + ".cs");
                File.WriteAllText(csPath, code, Encoding.UTF8);
                result.GeneratedFiles.Add(csPath);
                if (options.EmitCs)
                {
                    string copyPath = Path.Combine(
                        result.OutputDirectory, unit.Unit.Name + ".cs");
                    File.WriteAllText(copyPath, code, Encoding.UTF8);
                    result.GeneratedFiles.Add(copyPath);
                }
            }

            result.ProjectFile = Path.Combine(
                result.OutputDirectory, result.ProjectName + ".csproj");
            if (string.IsNullOrEmpty(options.LibraryDirectory) ||
                !File.Exists(Path.Combine(options.LibraryDirectory,
                    "MuseDelphi.Runtime", "MuseDelphi.Runtime.csproj")))
                result.Messages.Add(
                    "warning: library projects not found; generated " +
                    ".csproj will have no usable references " +
                    "(use --lib-dir <compiler/src>)");
            File.WriteAllText(result.ProjectFile,
                GenerateCsproj(result.ProjectName, isConsole, options,
                    context.Shims),
                Encoding.UTF8);
            result.GeneratedFiles.Add(result.ProjectFile);
            return result;
        }

        // An inherited DFM root needs its ancestor class (and the
        // ancestor's DFM) in the project; an inline frame needs the
        // frame class. Without them the generated code references
        // fields/types that do not exist, so say so up front.
        private static void WarnMissingAncestors(
            CompileResult result, List<ParsedUnit> parsed,
            ProjectContext context)
        {
            foreach (ParsedUnit unit in parsed)
            {
                if (unit.Dfm == null) continue;
                if (unit.Dfm.Inherited)
                {
                    ClassDecl cls = context.FindClass(unit.Dfm.ClassName);
                    string baseName = cls == null ? null : cls.BaseClass;
                    if (baseName == null ||
                        context.FindClass(baseName) == null)
                        result.Messages.Add("warning: " +
                            Path.GetFileName(unit.Path) +
                            ": inherited form " + unit.Dfm.ClassName +
                            " but ancestor class " +
                            (baseName ?? "(unknown)") +
                            " is not in the project; inherited " +
                            "components will not be created");
                }
                WarnMissingFrames(result, unit, unit.Dfm, context);
            }
        }

        private static void WarnMissingFrames(
            CompileResult result, ParsedUnit unit, DfmNode node,
            ProjectContext context)
        {
            foreach (DfmNode child in node.Children)
            {
                if (child.Inline &&
                    context.FindClass(child.ClassName) == null)
                    result.Messages.Add("warning: " +
                        Path.GetFileName(unit.Path) +
                        ": inline frame " + child.Name + ": " +
                        child.ClassName +
                        " but the frame class is not in the project");
                WarnMissingFrames(result, unit, child, context);
            }
        }

        // Case-insensitive <UnitName>.pas lookup in one directory
        // (Delphi file systems are case-insensitive; this one may
        // not be).
        private static string FindSiblingUnit(string dir, string unitName)
        {
            if (string.IsNullOrEmpty(dir) ||
                string.IsNullOrEmpty(unitName) ||
                unitName.IndexOf('.') >= 0)
                return null;
            string direct = Path.Combine(dir, unitName + ".pas");
            if (File.Exists(direct)) return direct;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*.pas"))
                {
                    if (string.Equals(
                            Path.GetFileNameWithoutExtension(file),
                            unitName, StringComparison.OrdinalIgnoreCase))
                        return file;
                }
            }
            catch (Exception)
            {
                // Unreadable directory: treated as not found.
            }
            return null;
        }

        private static string GenerateCsproj(
            string projectName, bool isConsole, CompilerOptions options,
            ShimSet shims)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<Project Sdk=\"Microsoft.NET.Sdk\">");
            sb.AppendLine("  <PropertyGroup>");
            sb.AppendLine("    <OutputType>" + (isConsole ? "Exe" : "WinExe") + "</OutputType>");
            sb.AppendLine("    <TargetFramework>net10.0-windows</TargetFramework>");
            sb.AppendLine("    <UseWindowsForms>true</UseWindowsForms>");
            sb.AppendLine("    <EnableWindowsTargeting>true</EnableWindowsTargeting>");
            sb.AppendLine("    <NoWarn>$(NoWarn);WFO1000</NoWarn>");
            sb.AppendLine("    <ImplicitUsings>disable</ImplicitUsings>");
            sb.AppendLine("    <Nullable>disable</Nullable>");
            sb.AppendLine("    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>");
            sb.AppendLine("    <AssemblyName>" + projectName + "</AssemblyName>");
            sb.AppendLine("  </PropertyGroup>");
            sb.AppendLine("  <ItemGroup>");
            sb.AppendLine("    <Compile Include=\"obj\\*.cs\" />");
            sb.AppendLine("  </ItemGroup>");
            if (!string.IsNullOrEmpty(options.LibraryDirectory))
            {
                sb.AppendLine("  <ItemGroup>");
                foreach (string lib in new[]
                    { "MuseDelphi.Runtime", "MuseDelphi.Vcl",
                      "MuseDelphi.Indy", "MuseDelphi.Db" })
                {
                    string path = Path.Combine(options.LibraryDirectory,
                        lib, lib + ".csproj");
                    sb.AppendLine("    <ProjectReference Include=\"" + path + "\" />");
                }
                sb.AppendLine("  </ItemGroup>");
            }
            // Shim pack references declared in musedelphic.shims.json:
            // .csproj -> ProjectReference, .dll -> Reference with a
            // HintPath. Absolute paths, like the library references
            // above; each distinct path is emitted once.
            if (shims != null && !shims.IsEmpty)
            {
                var seen = new HashSet<string>(
                    StringComparer.OrdinalIgnoreCase);
                var lines = new List<string>();
                foreach (ShimMapping mapping in shims.Mappings)
                {
                    string path = mapping.ReferencePath;
                    if (string.IsNullOrEmpty(path) || !seen.Add(path))
                        continue;
                    if (path.EndsWith(".csproj",
                            StringComparison.OrdinalIgnoreCase))
                        lines.Add("    <ProjectReference Include=\"" +
                            path + "\" />");
                    else if (path.EndsWith(".dll",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        string name = Path.GetFileNameWithoutExtension(path);
                        lines.Add("    <Reference Include=\"" + name + "\">");
                        lines.Add("      <HintPath>" + path + "</HintPath>");
                        lines.Add("    </Reference>");
                    }
                }
                if (lines.Count > 0)
                {
                    sb.AppendLine("  <ItemGroup>");
                    foreach (string line in lines)
                        sb.AppendLine(line);
                    sb.AppendLine("  </ItemGroup>");
                }
            }
            sb.AppendLine("</Project>");
            return sb.ToString();
        }
    }
}
