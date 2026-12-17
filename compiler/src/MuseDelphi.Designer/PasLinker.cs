using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace MuseDelphi.Designer
{
    /// <summary>
    /// Adds an event-handler stub to the .pas file beside the
    /// .dfm: a procedure declaration inside the form class and
    /// an empty body in the implementation section. Existing
    /// handlers are left untouched. The file encoding is
    /// preserved: UTF-16/UTF-8 BOMs are honoured, valid UTF-8
    /// stays UTF-8, and anything else (CP949 and other ANSI
    /// code pages) round-trips byte-for-byte through Latin-1,
    /// which is safe because the inserted stub is pure ASCII.
    /// </summary>
    internal static class PasLinker
    {
        /// <summary>
        /// Ensure the handler exists in the unit beside dfmPath.
        /// Returns a status message for the status bar; never
        /// throws for a missing or unparsable unit.
        /// </summary>
        public static string EnsureHandler(string dfmPath,
            string handlerName, string signature)
        {
            if (string.IsNullOrEmpty(dfmPath))
                return "Handler wired in DFM; save the form " +
                    "beside its .pas to add the stub.";
            string pasPath = Path.ChangeExtension(dfmPath, ".pas");
            if (!File.Exists(pasPath))
                return "Handler wired in DFM; no " +
                    Path.GetFileName(pasPath) +
                    " beside the .dfm, stub not added.";
            try
            {
                byte[] bytes = File.ReadAllBytes(pasPath);
                Encoding encoding;
                string text = Decode(bytes, out encoding);
                string updated = AddStub(text, handlerName,
                    signature);
                if (updated == null)
                    return "Handler wired in DFM; could not " +
                        "find the form class in " +
                        Path.GetFileName(pasPath) + ".";
                if (updated == text)
                    return "Handler " + handlerName +
                        " already exists in " +
                        Path.GetFileName(pasPath) + ".";
                File.WriteAllBytes(pasPath,
                    Encode(updated, encoding));
                return "Handler stub " + handlerName +
                    " added to " + Path.GetFileName(pasPath) +
                    ".";
            }
            catch (Exception ex)
            {
                return "Handler wired in DFM; .pas stub failed: " +
                    ex.Message;
            }
        }

        /// <summary>
        /// Pure text transform (also unit-testable): returns the
        /// updated unit, the original when the handler already
        /// exists, or null when no form class was found.
        /// </summary>
        internal static string AddStub(string text,
            string handlerName, string signature)
        {
            if (Regex.IsMatch(text,
                    @"\bprocedure\s+" +
                    Regex.Escape(handlerName) + @"\s*[;(]",
                    RegexOptions.IgnoreCase))
                return text;

            Match classMatch = Regex.Match(text,
                @"(\w+)\s*=\s*class\s*\(\s*T(Form|Frame|DataModule)\b",
                RegexOptions.IgnoreCase);
            if (!classMatch.Success)
                classMatch = Regex.Match(text,
                    @"(\w+)\s*=\s*class\s*\(",
                    RegexOptions.IgnoreCase);
            if (!classMatch.Success) return null;
            string className = classMatch.Groups[1].Value;

            // Declaration: insert before the class's closing
            // "end;" (the first end; at line start after the
            // class declaration).
            string afterClass = text.Substring(classMatch.Index);
            Match classEnd = Regex.Match(afterClass,
                @"(?m)^[ \t]*end\s*;");
            if (!classEnd.Success) return null;
            // Prefer the published section (before private/
            // protected/public) so real Delphi RTTI finds the
            // handler too; fall back to just before "end;".
            Match section = Regex.Match(afterClass,
                @"(?m)^[ \t]*(private|protected|public)\b");
            int insertAt = section.Success &&
                    section.Index < classEnd.Index
                ? classMatch.Index + section.Index
                : classMatch.Index + classEnd.Index;
            string declaration = "    procedure " + handlerName +
                signature + ";\r\n";
            text = text.Substring(0, insertAt) + declaration +
                text.Substring(insertAt);

            // Body: insert before the unit's final "end.".
            Match unitEnd = Regex.Match(text,
                @"(?m)^end\s*\.\s*$");
            string body = "\r\nprocedure " + className + "." +
                handlerName + signature + ";\r\nbegin\r\nend;\r\n";
            if (unitEnd.Success)
            {
                text = text.Substring(0, unitEnd.Index) + body +
                    "\r\n" + text.Substring(unitEnd.Index);
            }
            else
            {
                text = text + body;
            }
            return text;
        }

        private static string Decode(byte[] bytes,
            out Encoding encoding)
        {
            if (bytes.Length >= 2 && bytes[0] == 0xFF &&
                bytes[1] == 0xFE)
            {
                encoding = Encoding.Unicode;
                return Encoding.Unicode.GetString(bytes, 2,
                    bytes.Length - 2);
            }
            if (bytes.Length >= 3 && bytes[0] == 0xEF &&
                bytes[1] == 0xBB && bytes[2] == 0xBF)
            {
                encoding = new UTF8Encoding(true);
                return Encoding.UTF8.GetString(bytes, 3,
                    bytes.Length - 3);
            }
            try
            {
                var strict = new UTF8Encoding(false, true);
                string text = strict.GetString(bytes);
                encoding = new UTF8Encoding(false);
                return text;
            }
            catch (DecoderFallbackException)
            {
                // ANSI (CP949 etc.): Latin-1 maps bytes 1:1, so
                // re-encoding preserves the file exactly.
                encoding = Encoding.Latin1;
                return Encoding.Latin1.GetString(bytes);
            }
        }

        private static byte[] Encode(string text,
            Encoding encoding)
        {
            byte[] preamble = encoding.GetPreamble();
            byte[] body = encoding.GetBytes(text);
            if (preamble.Length == 0) return body;
            var result = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, result, 0,
                preamble.Length);
            Buffer.BlockCopy(body, 0, result, preamble.Length,
                body.Length);
            return result;
        }
    }
}
