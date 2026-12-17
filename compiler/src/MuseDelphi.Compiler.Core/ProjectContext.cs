using System;
using System.Collections.Generic;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// Whole-project knowledge shared by code generation: every unit
    /// in the project, its classes and its DFM root. Form inheritance,
    /// frames and data modules need this because the ancestor form /
    /// frame class / data module usually lives in another unit than
    /// the one being generated.
    ///
    /// Design choice (form inheritance): generated C# classes keep
    /// the Delphi inheritance (TForm2 : TForm1). The base constructor
    /// runs the base InitializeComponent, which creates the inherited
    /// components; the derived InitializeComponent then only applies
    /// the property overrides stored in the `inherited` DFM nodes and
    /// creates the newly added components. The alternative - merging
    /// the ancestor DFM into the descendant and generating one flat
    /// InitializeComponent - was rejected: the base constructor would
    /// still create its own copies (duplicate controls), and dropping
    /// the C# base class to avoid that would lose the ancestor's
    /// methods and event handlers. Event handlers of form/frame/data
    /// module classes are generated virtual, and a same-signature
    /// method in a descendant becomes override, which mimics Delphi's
    /// by-name method lookup during streaming (a descendant handler
    /// with the ancestor's name receives the inherited event even
    /// when the descendant DFM does not restate OnClick).
    /// </summary>
    public class ProjectContext
    {
        public HashSet<string> UnitNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Units that emit a static class holding their globals, so
        // `using static Unit;` is only generated when it exists.
        public HashSet<string> UnitsWithStaticClass =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Class name -> declaration, across all project units.
        public Dictionary<string, ClassDecl> Classes =
            new Dictionary<string, ClassDecl>(
                StringComparer.OrdinalIgnoreCase);

        // Class name -> unit that declares it.
        public Dictionary<string, string> ClassUnits =
            new Dictionary<string, string>(
                StringComparer.OrdinalIgnoreCase);

        // DFM root class name -> DFM model.
        public Dictionary<string, DfmNode> DfmRoots =
            new Dictionary<string, DfmNode>(
                StringComparer.OrdinalIgnoreCase);

        // Third-party component shims declared in
        // musedelphic.shims.json next to the project (see Shims.cs).
        // Empty when the project declares none.
        public ShimSet Shims = new ShimSet();

        public void AddUnit(UnitNode unit, DfmNode dfm)
        {
            if (unit == null) return;
            // The program's generated class is named Program, not
            // the program name; registering it would make a Delphi
            // standard unit of the same name (program Grids; uses
            // Grids) look like a project unit.
            if (!unit.IsProgram)
            {
                UnitNames.Add(unit.Name);
                if (HasStaticClass(unit))
                    UnitsWithStaticClass.Add(unit.Name);
            }
            foreach (ClassDecl cls in unit.Classes)
            {
                if (!Classes.ContainsKey(cls.Name))
                {
                    Classes[cls.Name] = cls;
                    ClassUnits[cls.Name] = unit.Name;
                }
            }
            if (dfm != null && !DfmRoots.ContainsKey(dfm.ClassName))
                DfmRoots[dfm.ClassName] = dfm;
        }

        public static bool HasStaticClass(UnitNode unit)
        {
            if (unit.IsProgram) return true;
            if (unit.Vars.Count > 0 || unit.Consts.Count > 0)
                return true;
            foreach (ProcDecl proc in unit.Procs)
                if (proc.OwnerClass == null && proc.Body != null)
                    return true;
            return false;
        }

        public ClassDecl FindClass(string className)
        {
            if (string.IsNullOrEmpty(className)) return null;
            ClassDecl cls;
            return Classes.TryGetValue(BaseName(className), out cls)
                ? cls : null;
        }

        internal static string BaseName(string typeName)
        {
            if (string.IsNullOrEmpty(typeName)) return typeName;
            int dot = typeName.LastIndexOf('.');
            return dot >= 0 ? typeName.Substring(dot + 1) : typeName;
        }

        /// <summary>
        /// User-class ancestors of cls, nearest first. Stops at a
        /// class that is not declared in the project (TForm, TFrame,
        /// TDataModule, third-party bases, ...).
        /// </summary>
        public List<ClassDecl> Ancestors(ClassDecl cls)
        {
            var result = new List<ClassDecl>();
            var seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            string baseName = cls == null ? null : cls.BaseClass;
            while (!string.IsNullOrEmpty(baseName) &&
                   seen.Add(BaseName(baseName)))
            {
                ClassDecl ancestor = FindClass(baseName);
                if (ancestor == null) break;
                result.Add(ancestor);
                baseName = ancestor.BaseClass;
            }
            return result;
        }

        /// <summary>
        /// "form", "frame", "datamodule" or null, by walking the base
        /// chain until TForm/TFrame/TDataModule (or an unknown base).
        /// </summary>
        public string ClassKind(ClassDecl cls)
        {
            if (cls == null) return null;
            var seen = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);
            string baseName = cls.BaseClass;
            while (!string.IsNullOrEmpty(baseName) &&
                   seen.Add(BaseName(baseName)))
            {
                string name = BaseName(baseName);
                if (string.Equals(name, "TForm",
                        StringComparison.OrdinalIgnoreCase))
                    return "form";
                if (string.Equals(name, "TFrame",
                        StringComparison.OrdinalIgnoreCase))
                    return "frame";
                if (string.Equals(name, "TDataModule",
                        StringComparison.OrdinalIgnoreCase))
                    return "datamodule";
                ClassDecl ancestor = FindClass(name);
                if (ancestor == null) return null;
                baseName = ancestor.BaseClass;
            }
            return null;
        }

        public string ClassKind(string className)
        {
            string name = BaseName(className);
            if (string.Equals(name, "TFrame",
                    StringComparison.OrdinalIgnoreCase))
                return "frame";
            if (string.Equals(name, "TDataModule",
                    StringComparison.OrdinalIgnoreCase))
                return "datamodule";
            if (string.Equals(name, "TForm",
                    StringComparison.OrdinalIgnoreCase))
                return "form";
            return ClassKind(FindClass(name));
        }

        public bool IsFrameClass(string className)
        {
            return ClassKind(className) == "frame";
        }

        public bool IsDataModuleClass(string className)
        {
            return ClassKind(className) == "datamodule";
        }

        /// <summary>
        /// True when any ancestor form's DFM already has a main menu,
        /// so the derived InitializeComponent must not shift the
        /// inherited controls down a second time (only newly added
        /// top-level controls still need the menu offset).
        /// </summary>
        public bool AncestorHasMainMenu(ClassDecl cls)
        {
            foreach (ClassDecl ancestor in Ancestors(cls))
            {
                DfmNode root;
                if (DfmRoots.TryGetValue(ancestor.Name, out root) &&
                    WinFormsCodeGen.HasMainMenu(root))
                    return true;
            }
            return false;
        }
    }
}
