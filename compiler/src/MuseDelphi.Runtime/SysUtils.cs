using System;
using System.Globalization;

namespace MuseDelphi.Runtime
{
    /// <summary>Delphi SysUtils compatibility functions (subset).</summary>
    public static class SysUtils
    {
        public static string IntToStr(int value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static string IntToStr(long value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static int StrToInt(string s)
        {
            int result;
            if (!int.TryParse((s ?? "").Trim(), NumberStyles.Integer,
                    CultureInfo.InvariantCulture, out result))
                throw new EConvertError("'" + s + "' is not a valid integer value");
            return result;
        }

        public static int StrToIntDef(string s, int def)
        {
            int result;
            return int.TryParse((s ?? "").Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out result) ? result : def;
        }

        public static double StrToFloat(string s)
        {
            double result;
            if (!double.TryParse((s ?? "").Trim(), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out result))
                throw new EConvertError("'" + s + "' is not a valid floating point value");
            return result;
        }

        public static double StrToFloatDef(string s, double def)
        {
            double result;
            return double.TryParse((s ?? "").Trim(), NumberStyles.Float,
                CultureInfo.InvariantCulture, out result) ? result : def;
        }

        public static string FloatToStr(double value)
        {
            return value.ToString(CultureInfo.InvariantCulture);
        }

        public static string Trim(string s)
        {
            return (s ?? "").Trim();
        }

        public static string UpperCase(string s)
        {
            return (s ?? "").ToUpperInvariant();
        }

        public static string LowerCase(string s)
        {
            return (s ?? "").ToLowerInvariant();
        }

        /// <summary>Delphi Copy: 1-based index, count characters.</summary>
        public static string Copy(string s, int index, int count)
        {
            if (string.IsNullOrEmpty(s) || count <= 0) return "";
            int start = Math.Max(0, index - 1);
            if (start >= s.Length) return "";
            int len = Math.Min(count, s.Length - start);
            return s.Substring(start, len);
        }

        /// <summary>Delphi Pos: 1-based position, 0 when not found.</summary>
        public static int Pos(string sub, string s)
        {
            if (string.IsNullOrEmpty(sub) || string.IsNullOrEmpty(s)) return 0;
            return s.IndexOf(sub, StringComparison.Ordinal) + 1;
        }

        public static int Length(string s)
        {
            return s == null ? 0 : s.Length;
        }

        public static bool SameText(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        public static string BoolToStr(bool value, bool useBoolStrs = false)
        {
            if (useBoolStrs) return value ? "True" : "False";
            return value ? "-1" : "0";
        }
    }
}
