using System;
using System.Text;

namespace MuseDelphi.Compiler.Core
{
    /// <summary>
    /// Binary DFM parser: the Delphi component streaming format
    /// (TReader/TWriter, "TPF0" signature) used by Delphi 7 and
    /// earlier form files. Also accepts the older resource-wrapped
    /// variant found in Delphi 4 era files:
    ///   FF 0A 00 &lt;resource name&gt; 00 30 10 &lt;int32 size&gt; TPF0 ...
    ///
    /// Stream layout per component:
    ///   [filer flags byte 0xF0|flags, flags: 1=inherited,
    ///    2=child position follows as a typed integer, 4=inline]
    ///   class name (short string), instance name (short string),
    ///   properties: (name short string, typed value)*, empty name,
    ///   child components*, 0x00.
    /// Property names may be dotted sub-properties (Font.Name).
    ///
    /// All TValueType kinds up to Delphi 7 are decoded (vaNull ..
    /// vaUTF8String), plus vaUString (Delphi 2009+) for robustness.
    /// ANSI strings (vaString/vaLString) are decoded with
    /// SourceText.Decode: strict UTF-8 first, CP949 fallback, matching
    /// Korean Delphi 7 sources. The result is the same DfmNode model
    /// as text DFM, with DfmProperty.Data carrying the structured
    /// value and Value its canonical text form.
    /// </summary>
    public static class BinaryDfm
    {
        // TValueType ordinals (Classes.pas).
        private const byte VaNull = 0;
        private const byte VaList = 1;
        private const byte VaInt8 = 2;
        private const byte VaInt16 = 3;
        private const byte VaInt32 = 4;
        private const byte VaExtended = 5;
        private const byte VaString = 6;
        private const byte VaIdent = 7;
        private const byte VaFalse = 8;
        private const byte VaTrue = 9;
        private const byte VaBinary = 10;
        private const byte VaSet = 11;
        private const byte VaLString = 12;
        private const byte VaNil = 13;
        private const byte VaCollection = 14;
        private const byte VaSingle = 15;
        private const byte VaCurrency = 16;
        private const byte VaDate = 17;
        private const byte VaWString = 18;
        private const byte VaInt64 = 19;
        private const byte VaUtf8String = 20;
        private const byte VaUString = 21; // Delphi 2009+, not Delphi 7

        private const int MaxDepth = 512;

        /// <summary>
        /// True for a bare TPF0 stream or the resource-wrapped variant.
        /// </summary>
        public static bool IsBinary(byte[] bytes)
        {
            return SignatureOffset(bytes) >= 0;
        }

        // Offset of the "TPF0" signature, or -1. Bare streams start
        // with it; wrapped streams carry it after the resource header.
        private static int SignatureOffset(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 4) return -1;
            if (HasSignature(bytes, 0)) return 0;
            // Resource wrapper: FF 0A 00 <name> 00 30 10 <size int32>
            if (bytes.Length > 10 && bytes[0] == 0xFF && bytes[1] == 0x0A &&
                bytes[2] == 0x00)
            {
                int nul = -1;
                for (int i = 3; i < bytes.Length && i < 3 + 256; i++)
                    if (bytes[i] == 0) { nul = i; break; }
                if (nul > 3 && nul + 7 <= bytes.Length &&
                    HasSignature(bytes, nul + 7))
                    return nul + 7;
            }
            return -1;
        }

        private static bool HasSignature(byte[] bytes, int offset)
        {
            return offset + 4 <= bytes.Length &&
                bytes[offset] == (byte)'T' && bytes[offset + 1] == (byte)'P' &&
                bytes[offset + 2] == (byte)'F' && bytes[offset + 3] == (byte)'0';
        }

        public static DfmNode Parse(byte[] bytes)
        {
            int offset = SignatureOffset(bytes);
            if (offset < 0)
                throw new FormatException(
                    "Not a binary DFM: missing TPF0 signature.");
            var reader = new Reader(bytes, offset + 4);
            DfmNode root = ReadComponent(reader, 0);
            // Tolerate zero padding; anything else is a corrupt stream
            // (or a second form, which a .dfm never contains).
            while (!reader.AtEnd)
            {
                if (reader.ReadByte() != 0)
                    throw new FormatException(
                        "Trailing data after binary DFM root component at offset " +
                        (reader.Position - 1) + ".");
            }
            return root;
        }

        private static DfmNode ReadComponent(Reader reader, int depth)
        {
            if (depth > MaxDepth)
                throw new FormatException(
                    "Binary DFM nested too deeply at offset " + reader.Position + ".");
            var node = new DfmNode();

            // Filer flags prefix, present only when the high nibble is F.
            if ((reader.PeekByte() & 0xF0) == 0xF0)
            {
                int flags = reader.ReadByte() & 0x0F;
                node.Inherited = (flags & 0x01) != 0; // ffInherited
                node.Inline = (flags & 0x04) != 0;    // ffInline
                if ((flags & 0x02) != 0)              // ffChildPos
                    node.ChildPos = (int)ReadIntegerValue(reader);
            }

            node.ClassName = reader.ReadShortString();
            node.Name = reader.ReadShortString();

            while (true)
            {
                string propName = reader.ReadShortString();
                if (propName.Length == 0) break;
                DfmValue value = ReadValue(reader, depth);
                node.Properties.Add(new DfmProperty
                {
                    Name = propName,
                    Data = value,
                    Value = value.ToText()
                });
            }

            while (reader.PeekByte() != 0)
                node.Children.Add(ReadComponent(reader, depth + 1));
            reader.ReadByte(); // child list terminator
            return node;
        }

        private static DfmValue ReadValue(Reader reader, int depth)
        {
            if (depth > MaxDepth)
                throw new FormatException(
                    "Binary DFM value nested too deeply at offset " +
                    reader.Position + ".");
            int typeOffset = reader.Position;
            byte type = reader.ReadByte();
            switch (type)
            {
                case VaNull:
                    return new DfmValue { Kind = DfmValueKind.Null };
                case VaNil:
                    return new DfmValue { Kind = DfmValueKind.Nil };
                case VaFalse:
                    return DfmValue.OfBoolean(false);
                case VaTrue:
                    return DfmValue.OfBoolean(true);
                case VaInt8:
                    return DfmValue.OfInteger((sbyte)reader.ReadByte());
                case VaInt16:
                    return DfmValue.OfInteger(reader.ReadInt16());
                case VaInt32:
                    return DfmValue.OfInteger(reader.ReadInt32());
                case VaInt64:
                    return DfmValue.OfInteger(reader.ReadInt64());
                case VaExtended:
                    return DfmValue.OfFloat(
                        ExtendedToDouble(reader.ReadBytes(10)));
                case VaSingle:
                    return DfmValue.OfFloat(
                        BitConverter.ToSingle(reader.ReadBytes(4), 0));
                case VaCurrency:
                    return new DfmValue
                    {
                        Kind = DfmValueKind.Currency,
                        Float = reader.ReadInt64() / 10000.0
                    };
                case VaDate:
                    return new DfmValue
                    {
                        Kind = DfmValueKind.Date,
                        Float = BitConverter.ToDouble(reader.ReadBytes(8), 0)
                    };
                case VaString:
                    return DfmValue.OfString(
                        SourceText.Decode(reader.ReadShortBytes()));
                case VaLString:
                    return DfmValue.OfString(
                        SourceText.Decode(reader.ReadLongBytes()));
                case VaWString:
                case VaUString:
                    {
                        int chars = reader.ReadLength("wide string");
                        byte[] raw = reader.ReadBytes(chars * 2);
                        return DfmValue.OfString(Encoding.Unicode.GetString(raw));
                    }
                case VaUtf8String:
                    return DfmValue.OfString(
                        Encoding.UTF8.GetString(reader.ReadLongBytes()));
                case VaIdent:
                    return DfmValue.OfIdent(reader.ReadShortString());
                case VaBinary:
                    return new DfmValue
                    {
                        Kind = DfmValueKind.Binary,
                        Binary = reader.ReadLongBytes()
                    };
                case VaSet:
                    {
                        var set = new DfmValue { Kind = DfmValueKind.Set };
                        while (true)
                        {
                            string element = reader.ReadShortString();
                            if (element.Length == 0) break;
                            set.Items.Add(DfmValue.OfIdent(element));
                        }
                        return set;
                    }
                case VaList:
                    {
                        var list = new DfmValue { Kind = DfmValueKind.List };
                        while (reader.PeekByte() != VaNull)
                            list.Items.Add(ReadValue(reader, depth + 1));
                        reader.ReadByte(); // list terminator
                        return list;
                    }
                case VaCollection:
                    {
                        var collection = new DfmValue
                        {
                            Kind = DfmValueKind.Collection
                        };
                        while (reader.PeekByte() != VaNull)
                        {
                            var item = new DfmValue
                            {
                                Kind = DfmValueKind.Collection
                            };
                            // An item may carry its index first, when it
                            // differs from its position in the stream.
                            byte peek = reader.PeekByte();
                            if (peek == VaInt8 || peek == VaInt16 ||
                                peek == VaInt32)
                            {
                                item.HasIndex = true;
                                item.Index = (int)ReadIntegerValue(reader);
                            }
                            if (reader.ReadByte() != VaList)
                                throw new FormatException(
                                    "Binary DFM collection item without vaList " +
                                    "at offset " + (reader.Position - 1) + ".");
                            while (true)
                            {
                                string propName = reader.ReadShortString();
                                if (propName.Length == 0) break;
                                DfmValue value = ReadValue(reader, depth + 1);
                                item.Properties.Add(new DfmProperty
                                {
                                    Name = propName,
                                    Data = value,
                                    Value = value.ToText()
                                });
                            }
                            collection.Items.Add(item);
                        }
                        reader.ReadByte(); // collection terminator
                        return collection;
                    }
                default:
                    throw new FormatException(
                        "Unknown binary DFM value type " + type +
                        " at offset " + typeOffset + ".");
            }
        }

        // TReader.ReadInteger: a typed integer value (vaInt8/16/32/64).
        private static long ReadIntegerValue(Reader reader)
        {
            int typeOffset = reader.Position;
            byte type = reader.ReadByte();
            switch (type)
            {
                case VaInt8: return (sbyte)reader.ReadByte();
                case VaInt16: return reader.ReadInt16();
                case VaInt32: return reader.ReadInt32();
                case VaInt64: return reader.ReadInt64();
                default:
                    throw new FormatException(
                        "Expected integer value in binary DFM, got type " +
                        type + " at offset " + typeOffset + ".");
            }
        }

        // x87 80-bit extended (1 sign, 15 exponent, 64 mantissa with
        // explicit integer bit) -> double. Little-endian layout.
        internal static double ExtendedToDouble(byte[] bytes)
        {
            ulong mantissa = BitConverter.ToUInt64(bytes, 0);
            int expSign = bytes[8] | (bytes[9] << 8);
            bool negative = (expSign & 0x8000) != 0;
            int exponent = expSign & 0x7FFF;
            double value;
            if (exponent == 0x7FFF)
            {
                // Infinity (mantissa == integer bit only) or NaN.
                value = mantissa == 0x8000000000000000UL
                    ? double.PositiveInfinity : double.NaN;
            }
            else if (exponent == 0 && mantissa == 0)
            {
                value = 0.0;
            }
            else if (exponent == 0)
            {
                // Denormal: 0.f * 2^-16382, mantissa = 0.f * 2^63.
                value = mantissa * Math.Pow(2.0, -16445);
            }
            else
            {
                // Normal: 1.f * 2^(e-16383), mantissa = 1.f * 2^63.
                value = mantissa * Math.Pow(2.0, exponent - 16383 - 63);
            }
            return negative ? -value : value;
        }

        /// <summary>Bounds-checked little-endian byte reader.</summary>
        private class Reader
        {
            private readonly byte[] _bytes;
            public int Position { get; private set; }

            public Reader(byte[] bytes, int position)
            {
                _bytes = bytes;
                Position = position;
            }

            public bool AtEnd
            {
                get { return Position >= _bytes.Length; }
            }

            private void Ensure(int count)
            {
                if (count < 0 || Position + count > _bytes.Length)
                    throw new FormatException(
                        "Unexpected end of binary DFM at offset " + Position +
                        " (needed " + count + " bytes, " +
                        (_bytes.Length - Position) + " left).");
            }

            public byte PeekByte()
            {
                Ensure(1);
                return _bytes[Position];
            }

            public byte ReadByte()
            {
                Ensure(1);
                return _bytes[Position++];
            }

            public byte[] ReadBytes(int count)
            {
                Ensure(count);
                var result = new byte[count];
                Array.Copy(_bytes, Position, result, 0, count);
                Position += count;
                return result;
            }

            public short ReadInt16()
            {
                Ensure(2);
                short value = (short)(_bytes[Position] |
                    (_bytes[Position + 1] << 8));
                Position += 2;
                return value;
            }

            public int ReadInt32()
            {
                Ensure(4);
                int value = _bytes[Position] | (_bytes[Position + 1] << 8) |
                    (_bytes[Position + 2] << 16) | (_bytes[Position + 3] << 24);
                Position += 4;
                return value;
            }

            public long ReadInt64()
            {
                Ensure(8);
                long value = 0;
                for (int i = 7; i >= 0; i--)
                    value = (value << 8) | _bytes[Position + i];
                Position += 8;
                return value;
            }

            public int ReadLength(string what)
            {
                int length = ReadInt32();
                if (length < 0)
                    throw new FormatException(
                        "Negative " + what + " length in binary DFM at offset " +
                        (Position - 4) + ".");
                return length;
            }

            // Short string raw bytes: 1-byte length + payload.
            public byte[] ReadShortBytes()
            {
                return ReadBytes(ReadByte());
            }

            // Long string / binary raw bytes: int32 length + payload.
            public byte[] ReadLongBytes()
            {
                return ReadBytes(ReadLength("value"));
            }

            // Names and identifiers are ANSI; CP949 decoding is a
            // superset for the ASCII they contain in practice.
            public string ReadShortString()
            {
                return SourceText.DecodeCp949(ReadShortBytes());
            }
        }
    }
}
