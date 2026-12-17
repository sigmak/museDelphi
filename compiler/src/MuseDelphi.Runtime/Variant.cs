using System;
using System.Globalization;

namespace MuseDelphi.Runtime
{
    /// <summary>
    /// Delphi Variant (subset). A struct holding a kind tag plus a
    /// boxed value; the default struct value is Unassigned, matching
    /// Delphi zero-initialization of Variant variables.
    ///
    /// Conversions INTO Variant are implicit (v := 3, v := 'x'), so
    /// literals and typed values assign and compare directly.
    /// Conversions OUT of Variant are explicit operators only: if
    /// they were implicit, calls like WriteLn(v) or IntToStr(v)
    /// would be ambiguous between the int/string/bool/double
    /// overloads. The transpiler inserts a cast when a Variant is
    /// assigned to a typed variable (x := v becomes x = (int)v).
    /// </summary>
    public struct Variant : IEquatable<Variant>
    {
        private enum Kind
        {
            Unassigned,
            Null,
            Integer,
            Float,
            String,
            Boolean,
            DateTime
        }

        private readonly Kind _kind;
        private readonly object _value;

        private Variant(Kind kind, object value)
        {
            _kind = kind;
            _value = value;
        }

        public static Variant Null
        {
            get { return new Variant(Kind.Null, null); }
        }

        public static Variant Unassigned
        {
            get { return new Variant(Kind.Unassigned, null); }
        }

        public bool IsNull
        {
            get { return _kind == Kind.Null; }
        }

        public bool IsEmpty
        {
            get { return _kind == Kind.Unassigned; }
        }

        // ---- implicit conversions in ----

        public static implicit operator Variant(int value)
        {
            return new Variant(Kind.Integer, (long)value);
        }

        public static implicit operator Variant(long value)
        {
            return new Variant(Kind.Integer, value);
        }

        public static implicit operator Variant(double value)
        {
            return new Variant(Kind.Float, value);
        }

        public static implicit operator Variant(float value)
        {
            return new Variant(Kind.Float, (double)value);
        }

        public static implicit operator Variant(decimal value)
        {
            return new Variant(Kind.Float, (double)value);
        }

        public static implicit operator Variant(string value)
        {
            return value == null
                ? Null
                : new Variant(Kind.String, value);
        }

        public static implicit operator Variant(bool value)
        {
            return new Variant(Kind.Boolean, value);
        }

        public static implicit operator Variant(char value)
        {
            return new Variant(Kind.String, value.ToString());
        }

        public static implicit operator Variant(DateTime value)
        {
            return new Variant(Kind.DateTime, value);
        }

        // ---- explicit conversions out ----

        public static explicit operator int(Variant value)
        {
            return (int)value.ToInteger();
        }

        public static explicit operator long(Variant value)
        {
            return value.ToInteger();
        }

        public static explicit operator double(Variant value)
        {
            return value.ToFloat();
        }

        public static explicit operator string(Variant value)
        {
            return value.ToString();
        }

        public static explicit operator bool(Variant value)
        {
            return value.ToBoolean();
        }

        public static explicit operator DateTime(Variant value)
        {
            return value.ToDateTime();
        }

        // ---- typed views ----

        public long ToInteger()
        {
            switch (_kind)
            {
                case Kind.Integer: return (long)_value;
                case Kind.Float: return (long)Math.Round((double)_value);
                case Kind.Boolean: return (bool)_value ? 1 : 0;
                case Kind.String:
                    long parsed;
                    if (long.TryParse(((string)_value).Trim(),
                            NumberStyles.Integer,
                            CultureInfo.InvariantCulture, out parsed))
                        return parsed;
                    throw new EConvertError(
                        "Could not convert variant of type String into type Integer");
                default:
                    throw new EConvertError(
                        "Could not convert variant into type Integer");
            }
        }

        public double ToFloat()
        {
            switch (_kind)
            {
                case Kind.Integer: return (long)_value;
                case Kind.Float: return (double)_value;
                case Kind.Boolean: return (bool)_value ? 1.0 : 0.0;
                case Kind.String:
                    double parsed;
                    if (double.TryParse(((string)_value).Trim(),
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture, out parsed))
                        return parsed;
                    throw new EConvertError(
                        "Could not convert variant of type String into type Double");
                default:
                    throw new EConvertError(
                        "Could not convert variant into type Double");
            }
        }

        public bool ToBoolean()
        {
            switch (_kind)
            {
                case Kind.Boolean: return (bool)_value;
                case Kind.Integer: return (long)_value != 0;
                case Kind.Float: return (double)_value != 0.0;
                case Kind.String:
                    string s = ((string)_value).Trim();
                    if (string.Equals(s, "True",
                            StringComparison.OrdinalIgnoreCase)) return true;
                    if (string.Equals(s, "False",
                            StringComparison.OrdinalIgnoreCase)) return false;
                    throw new EConvertError(
                        "Could not convert variant of type String into type Boolean");
                default:
                    throw new EConvertError(
                        "Could not convert variant into type Boolean");
            }
        }

        public DateTime ToDateTime()
        {
            if (_kind == Kind.DateTime) return (DateTime)_value;
            if (_kind == Kind.Float)
                return DateTime.FromOADate((double)_value);
            if (_kind == Kind.Integer)
                return DateTime.FromOADate((long)_value);
            throw new EConvertError(
                "Could not convert variant into type DateTime");
        }

        private bool IsNumeric
        {
            get { return _kind == Kind.Integer || _kind == Kind.Float; }
        }

        // ---- arithmetic ----

        public static Variant operator +(Variant a, Variant b)
        {
            // Delphi: string + anything concatenates.
            if (a._kind == Kind.String || b._kind == Kind.String)
                return a.ToString() + b.ToString();
            if (a._kind == Kind.DateTime && b.IsNumeric)
                return a.ToDateTime().AddDays(b.ToFloat());
            if (b._kind == Kind.DateTime && a.IsNumeric)
                return b.ToDateTime().AddDays(a.ToFloat());
            if (a._kind == Kind.Integer && b._kind == Kind.Integer)
                return (long)a._value + (long)b._value;
            return a.ToFloat() + b.ToFloat();
        }

        public static Variant operator -(Variant a, Variant b)
        {
            if (a._kind == Kind.DateTime && b._kind == Kind.DateTime)
                return (a.ToDateTime() - b.ToDateTime()).TotalDays;
            if (a._kind == Kind.DateTime && b.IsNumeric)
                return a.ToDateTime().AddDays(-b.ToFloat());
            if (a._kind == Kind.Integer && b._kind == Kind.Integer)
                return (long)a._value - (long)b._value;
            return a.ToFloat() - b.ToFloat();
        }

        public static Variant operator *(Variant a, Variant b)
        {
            if (a._kind == Kind.Integer && b._kind == Kind.Integer)
                return (long)a._value * (long)b._value;
            return a.ToFloat() * b.ToFloat();
        }

        public static Variant operator /(Variant a, Variant b)
        {
            return a.ToFloat() / b.ToFloat();
        }

        public static Variant operator -(Variant a)
        {
            if (a._kind == Kind.Integer) return -(long)a._value;
            return -a.ToFloat();
        }

        // ---- comparison ----

        private int CompareToVariant(Variant other)
        {
            if (IsNumeric && other.IsNumeric)
                return ToFloat().CompareTo(other.ToFloat());
            if (_kind == Kind.String || other._kind == Kind.String)
                return string.Compare(ToString(), other.ToString(),
                    StringComparison.Ordinal);
            if (_kind == Kind.Boolean && other._kind == Kind.Boolean)
                return ((bool)_value).CompareTo((bool)other._value);
            if (_kind == Kind.DateTime && other._kind == Kind.DateTime)
                return ((DateTime)_value).CompareTo((DateTime)other._value);
            return ToString().CompareTo(other.ToString());
        }

        public static bool operator ==(Variant a, Variant b)
        {
            if (a._kind == Kind.Null || b._kind == Kind.Null)
                return a._kind == b._kind;
            if (a._kind == Kind.Unassigned ||
                b._kind == Kind.Unassigned)
                return a._kind == b._kind;
            return a.CompareToVariant(b) == 0;
        }

        public static bool operator !=(Variant a, Variant b)
        {
            return !(a == b);
        }

        public static bool operator <(Variant a, Variant b)
        {
            return a.CompareToVariant(b) < 0;
        }

        public static bool operator >(Variant a, Variant b)
        {
            return a.CompareToVariant(b) > 0;
        }

        public static bool operator <=(Variant a, Variant b)
        {
            return a.CompareToVariant(b) <= 0;
        }

        public static bool operator >=(Variant a, Variant b)
        {
            return a.CompareToVariant(b) >= 0;
        }

        public bool Equals(Variant other)
        {
            return this == other;
        }

        public override bool Equals(object obj)
        {
            return obj is Variant && Equals((Variant)obj);
        }

        public override int GetHashCode()
        {
            return _value == null ? (int)_kind : _value.GetHashCode();
        }

        public override string ToString()
        {
            switch (_kind)
            {
                case Kind.Unassigned:
                case Kind.Null:
                    return "";
                case Kind.Integer:
                    return ((long)_value).ToString(
                        CultureInfo.InvariantCulture);
                case Kind.Float:
                    return ((double)_value).ToString(
                        CultureInfo.InvariantCulture);
                case Kind.Boolean:
                    return (bool)_value ? "True" : "False";
                case Kind.DateTime:
                    return ((DateTime)_value).ToString(
                        CultureInfo.CurrentCulture);
                default:
                    return (string)_value;
            }
        }
    }
}
