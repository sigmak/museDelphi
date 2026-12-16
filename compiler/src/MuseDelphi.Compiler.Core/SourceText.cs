using System;
using System.IO;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// Source file decoding: UTF-8 BOM / UTF-16 BOM / UTF-8 / CP949.
    /// Delphi 7 era Korean sources are usually CP949. Saving back in the
    /// original encoding is not implemented yet.
    /// </summary>
    public static class SourceText
    {
        public static string ReadFile(string path)
        {
            return Decode(File.ReadAllBytes(path));
        }

        public static string Decode(byte[] bytes)
        {
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE)
                return Encoding.Unicode.GetString(bytes, 2, bytes.Length - 2);
            if (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(bytes, 2, bytes.Length - 2);

            // Strict UTF-8 first; fall back to CP949.
            try
            {
                var strict = new UTF8Encoding(false, true);
                return strict.GetString(bytes);
            }
            catch (DecoderFallbackException)
            {
                return DecodeCp949(bytes);
            }
        }

        public static string DecodeCp949(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length);
            int i = 0;
            while (i < bytes.Length)
            {
                byte b = bytes[i];
                if (b < 0x80)
                {
                    sb.Append((char)b);
                    i++;
                }
                else if (i + 1 < bytes.Length)
                {
                    char ch;
                    if (Cp949Table.TryGet(b, bytes[i + 1], out ch))
                        sb.Append(ch);
                    else
                        sb.Append('\uFFFD');
                    i += 2;
                }
                else
                {
                    sb.Append('\uFFFD');
                    i++;
                }
            }
            return sb.ToString();
        }
    }
}
