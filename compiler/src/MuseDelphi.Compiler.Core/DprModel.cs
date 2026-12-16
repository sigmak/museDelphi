using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>Delphi project file (.dpr) model.</summary>
    public class DprModel
    {
        public string Name = "";
        public bool IsConsole;
        public List<UsesEntry> Units = new List<UsesEntry>();

        public static DprModel Parse(string source)
        {
            var model = new DprModel();
            var unit = new Parser(source).ParseUnit();
            model.Name = unit.Name;
            model.IsConsole = unit.IsConsole;
            model.Units = unit.Uses;

            // The {Form1} comment after a uses entry is dropped by the
            // lexer, so recover form names from the raw text:
            //   Unit1 in 'Unit1.pas' {Form1}
            var regex = new Regex(
                @"(?<unit>[A-Za-z_]\w*)\s+in\s+'[^']*'\s*\{(?<form>[A-Za-z_]\w*)\}",
                RegexOptions.IgnoreCase);
            foreach (Match m in regex.Matches(source))
            {
                foreach (UsesEntry entry in model.Units)
                {
                    if (string.Equals(entry.Name, m.Groups["unit"].Value,
                            StringComparison.OrdinalIgnoreCase))
                        entry.FormName = m.Groups["form"].Value;
                }
            }
            return model;
        }
    }
}
