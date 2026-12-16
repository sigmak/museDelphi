using System;
using System.Collections.Generic;
using System.IO;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.IDE.Core
{
    /// <summary>Headless IDE project model over a .dpr file.</summary>
    public class ProjectModel
    {
        public string ProjectPath = "";
        public DprModel Dpr;

        public string Name
        {
            get { return Dpr == null ? "" : Dpr.Name; }
        }

        public static ProjectModel Open(string dprPath)
        {
            var model = new ProjectModel();
            model.ProjectPath = Path.GetFullPath(dprPath);
            model.Dpr = DprModel.Parse(SourceText.ReadFile(model.ProjectPath));
            return model;
        }

        public List<string> UnitFiles()
        {
            var files = new List<string>();
            string dir = Path.GetDirectoryName(ProjectPath);
            foreach (UsesEntry entry in Dpr.Units)
            {
                if (entry.Path == null) continue;
                files.Add(Path.GetFullPath(
                    Path.Combine(dir, entry.Path.Replace('\\', '/'))));
            }
            return files;
        }
    }

    /// <summary>Recent project list, one path per line in a text file.</summary>
    public class RecentProjects
    {
        private readonly List<string> _items = new List<string>();

        public IReadOnlyList<string> Items
        {
            get { return _items; }
        }

        public void Add(string path)
        {
            string full = Path.GetFullPath(path);
            _items.Remove(full);
            _items.Insert(0, full);
            while (_items.Count > 10)
                _items.RemoveAt(_items.Count - 1);
        }

        public void Save(string filePath)
        {
            File.WriteAllLines(filePath, _items);
        }

        public static RecentProjects Load(string filePath)
        {
            var recent = new RecentProjects();
            if (!File.Exists(filePath)) return recent;
            foreach (string line in File.ReadAllLines(filePath))
                if (!string.IsNullOrWhiteSpace(line))
                    recent._items.Add(line.Trim());
            return recent;
        }
    }

    /// <summary>Build command construction for musedelphic.</summary>
    public static class BuildCommandBuilder
    {
        public static string BuildCommand(
            string musedelphicPath, string projectPath, string outputDirectory)
        {
            return Quote(musedelphicPath) + " " + Quote(projectPath) +
                " " + Quote(outputDirectory) + " --emit-cs";
        }

        private static string Quote(string path)
        {
            return "\"" + (path ?? "") + "\"";
        }
    }
}
