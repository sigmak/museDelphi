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
    /// </summary>
    public static class Compiler
    {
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

            var units = new List<KeyValuePair<string, string>>(); // name, source path
            bool isConsole = false;

            if (ext == ".dpr")
            {
                string dprSource = SourceText.ReadFile(inputFull);
                DprModel dpr = DprModel.Parse(dprSource);
                result.ProjectName = dpr.Name;
                isConsole = dpr.IsConsole;
                units.Add(new KeyValuePair<string, string>(dpr.Name, inputFull));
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
                    units.Add(new KeyValuePair<string, string>(entry.Name, unitPath));
                }
            }
            else if (ext == ".pas")
            {
                result.ProjectName = Path.GetFileNameWithoutExtension(inputFull);
                units.Add(new KeyValuePair<string, string>(result.ProjectName, inputFull));
            }
            else
            {
                throw new ArgumentException(
                    "Input must be a .dpr or .pas file: " + inputPath);
            }

            foreach (KeyValuePair<string, string> unitFile in units)
            {
                string source = SourceText.ReadFile(unitFile.Value);
                UnitNode unit = new Parser(source).ParseUnit();
                if (unit.IsConsole) isConsole = true;

                DfmNode dfm = null;
                string dfmPath = Path.ChangeExtension(unitFile.Value, ".dfm");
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

                string code = CodeGen.Generate(unit, dfm);
                string csPath = Path.Combine(objDir, unit.Name + ".cs");
                File.WriteAllText(csPath, code, Encoding.UTF8);
                result.GeneratedFiles.Add(csPath);
                if (options.EmitCs)
                {
                    string copyPath = Path.Combine(
                        result.OutputDirectory, unit.Name + ".cs");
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
                GenerateCsproj(result.ProjectName, isConsole, options),
                Encoding.UTF8);
            result.GeneratedFiles.Add(result.ProjectFile);
            return result;
        }

        private static string GenerateCsproj(
            string projectName, bool isConsole, CompilerOptions options)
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
            sb.AppendLine("</Project>");
            return sb.ToString();
        }
    }
}
