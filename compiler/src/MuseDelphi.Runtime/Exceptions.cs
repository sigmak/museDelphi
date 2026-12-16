namespace MuseDelphi.Runtime
{
    /// <summary>Delphi Exception base class.</summary>
    public class Exception : System.Exception
    {
        public Exception(string message) : base(message) { }
    }

    public class EConvertError : Exception
    {
        public EConvertError(string message) : base(message) { }
    }

    public class EAccessViolation : Exception
    {
        public EAccessViolation(string message) : base(message) { }
    }

    public class EDivByZero : Exception
    {
        public EDivByZero(string message) : base(message) { }
    }
}
