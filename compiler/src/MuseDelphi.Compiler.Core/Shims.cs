using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// One third-party component shim declaration: a Delphi class
    /// whose source is unavailable (only .dcu/.bpl, which cannot be
    /// hosted or transpiled) is reimplemented as a C# type with the
    /// same API surface, and the transpiler generates that type
    /// wherever the Delphi class appears (DFM component creation,
    /// field/variable types, TClass.Create).
    ///
    /// Declared in musedelphic.shims.json next to the .dpr/.pas:
    /// {
    ///   "shims": [
    ///     {
    ///       "delphiClass": "TSpinEdit",
    ///       "csharpType": "MuseDelphi.Shims.Samples.TSpinEdit",
    ///       "reference": "../../compiler/src/MuseDelphi.Shims.Samples/MuseDelphi.Shims.Samples.csproj",
    ///       "unit": "Spin",
    ///       "visual": true
    ///     }
    ///   ]
    /// }
    /// "reference" is a .csproj (ProjectReference) or .dll
    /// (Reference + HintPath) path relative to the shim file; it may
    /// be omitted when the type already comes from a referenced
    /// library. "unit" is the Delphi uses unit that declares the
    /// class; it is informational for now (matching is by class
    /// name). "visual": false marks a non-visual component that is
    /// created as a field but never added to a Controls collection.
    ///
    /// Shim contract: a visual shim type is a WinForms Control with
    /// a parameterless constructor. The generated InitializeComponent
    /// assigns the common DFM properties it knows (Left/Top/Width/
    /// Height/Caption/Text/Visible/Enabled/TabOrder, event handlers
    /// by name, plus the range/date properties in
    /// WinFormsCodeGen.MapPropertyName); a shim that lacks one of
    /// those properties will fail the generated project's build, so
    /// expose at least Caption/Text (stored if meaningless) and the
    /// events the DFM wires.
    /// </summary>
    public class ShimMapping
    {
        public string DelphiClass;
        public string CSharpType;
        // Absolute path of the .csproj/.dll to reference, or null.
        public string ReferencePath;
        public string Unit;
        public bool Visual = true;
    }

    public class ShimSet
    {
        public List<ShimMapping> Mappings = new List<ShimMapping>();

        private readonly Dictionary<string, ShimMapping> _byClass =
            new Dictionary<string, ShimMapping>(
                StringComparer.OrdinalIgnoreCase);

        public bool IsEmpty
        {
            get { return Mappings.Count == 0; }
        }

        public ShimMapping Find(string delphiClass)
        {
            if (string.IsNullOrEmpty(delphiClass)) return null;
            ShimMapping mapping;
            return _byClass.TryGetValue(
                ProjectContext.BaseName(delphiClass), out mapping)
                ? mapping : null;
        }

        public void Add(ShimMapping mapping)
        {
            if (mapping == null ||
                string.IsNullOrEmpty(mapping.DelphiClass) ||
                string.IsNullOrEmpty(mapping.CSharpType))
                return;
            // A later declaration for the same class replaces the
            // earlier one, so a project can override a pack entry.
            ShimMapping old = Find(mapping.DelphiClass);
            if (old != null) Mappings.Remove(old);
            Mappings.Add(mapping);
            _byClass[ProjectContext.BaseName(mapping.DelphiClass)] =
                mapping;
        }

        /// <summary>
        /// Load musedelphic.shims.json from a directory. A missing
        /// file is normal (empty set, no message); a malformed file
        /// or entry produces a warning and is ignored, never fatal.
        /// </summary>
        public static ShimSet LoadFromDirectory(
            string directory, List<string> messages)
        {
            var set = new ShimSet();
            if (string.IsNullOrEmpty(directory)) return set;
            string path = Path.Combine(directory, "musedelphic.shims.json");
            if (!File.Exists(path)) return set;
            try
            {
                set = Parse(File.ReadAllText(path), directory, messages);
                if (!set.IsEmpty && messages != null)
                    messages.Add("shims: loaded " + set.Mappings.Count +
                        " mapping(s) from musedelphic.shims.json");
            }
            catch (Exception ex)
            {
                if (messages != null)
                    messages.Add("warning: musedelphic.shims.json " +
                        "ignored: " + ex.Message);
                return new ShimSet();
            }
            return set;
        }

        // Parse the JSON text; baseDirectory resolves relative
        // reference paths. Invalid entries warn and are skipped.
        public static ShimSet Parse(
            string json, string baseDirectory, List<string> messages)
        {
            var set = new ShimSet();
            using (JsonDocument doc = JsonDocument.Parse(json))
            {
                JsonElement root = doc.RootElement;
                JsonElement list;
                if (root.ValueKind == JsonValueKind.Array)
                    list = root;
                else if (root.ValueKind == JsonValueKind.Object &&
                    root.TryGetProperty("shims", out list) &&
                    list.ValueKind == JsonValueKind.Array)
                {
                    // list is the "shims" array
                }
                else
                {
                    if (messages != null)
                        messages.Add("warning: musedelphic.shims.json " +
                            "has no \"shims\" array; ignored");
                    return set;
                }
                foreach (JsonElement entry in list.EnumerateArray())
                {
                    ShimMapping mapping = ParseEntry(
                        entry, baseDirectory, messages);
                    if (mapping != null) set.Add(mapping);
                }
            }
            return set;
        }

        private static ShimMapping ParseEntry(
            JsonElement entry, string baseDirectory,
            List<string> messages)
        {
            if (entry.ValueKind != JsonValueKind.Object)
            {
                Warn(messages, "entry is not an object");
                return null;
            }
            string delphiClass = GetString(entry, "delphiClass");
            string csharpType = GetString(entry, "csharpType");
            if (string.IsNullOrEmpty(delphiClass) ||
                string.IsNullOrEmpty(csharpType))
            {
                Warn(messages,
                    "entry needs delphiClass and csharpType");
                return null;
            }
            var mapping = new ShimMapping
            {
                DelphiClass = delphiClass,
                CSharpType = csharpType,
                Unit = GetString(entry, "unit")
            };
            JsonElement visual;
            if (entry.TryGetProperty("visual", out visual) &&
                (visual.ValueKind == JsonValueKind.True ||
                 visual.ValueKind == JsonValueKind.False))
                mapping.Visual = visual.GetBoolean();
            string reference = GetString(entry, "reference");
            if (!string.IsNullOrEmpty(reference))
            {
                string full = Path.GetFullPath(Path.Combine(
                    baseDirectory ?? "",
                    reference.Replace('\\', '/')));
                if (File.Exists(full))
                    mapping.ReferencePath = full;
                else
                    Warn(messages, delphiClass +
                        ": reference not found: " + reference);
            }
            return mapping;
        }

        private static string GetString(JsonElement entry, string name)
        {
            JsonElement value;
            if (entry.TryGetProperty(name, out value) &&
                value.ValueKind == JsonValueKind.String)
                return value.GetString();
            return null;
        }

        private static void Warn(List<string> messages, string text)
        {
            if (messages != null)
                messages.Add("warning: musedelphic.shims.json: " + text);
        }
    }
}
