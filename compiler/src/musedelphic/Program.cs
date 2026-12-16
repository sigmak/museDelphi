using System;
using System.IO;
using MuseDelphi.Compiler.Core;

namespace musedelphic
{
    /// <summary>
    /// musedelphic: Delphi 7 era project (.dpr/.pas) -> generated C#
    /// project. Usage:
    ///   musedelphic &lt;input.dpr|input.pas&gt; &lt;output-dir&gt; [--emit-cs] [--lib-dir &lt;dir&gt;]
    /// </summary>
    internal static class Program
    {
        private static int Main(string[] args)
        {
            if (args.Length < 2)
            {
                Console.WriteLine(
                    "usage: musedelphic <input.dpr|input.pas> <output-dir> [--emit-cs] [--lib-dir <dir>]");
                return 2;
            }

            var options = new CompilerOptions();
            options.LibraryDirectory = DefaultLibraryDirectory();
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--emit-cs") options.EmitCs = true;
                else if (args[i] == "--lib-dir" && i + 1 < args.Length)
                    options.LibraryDirectory = Path.GetFullPath(args[++i]);
                else
                {
                    Console.WriteLine("unknown option: " + args[i]);
                    return 2;
                }
            }

            try
            {
                CompileResult result = Compiler.CompileProject(args[0], args[1], options);
                foreach (string message in result.Messages)
                    Console.WriteLine(message);
                Console.WriteLine("generated: " + result.ProjectFile);
                foreach (string file in result.GeneratedFiles)
                    Console.WriteLine("  " + file);
                Console.WriteLine("build with: dotnet build \"" + result.ProjectFile + "\"");
                return 0;
            }
            catch (Exception ex)
            {
                Console.WriteLine("error: " + ex.Message);
                return 1;
            }
        }

        private static string DefaultLibraryDirectory()
        {
            // src/musedelphic/bin/<config>/net10.0 -> src/
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 4; i++)
            {
                DirectoryInfo parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
            return dir;
        }
    }
}
