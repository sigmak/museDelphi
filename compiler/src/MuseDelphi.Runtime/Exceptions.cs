namespace MuseDelphi.Runtime
{
    /// <summary>
    /// Delphi Exception base class. Delphi code raises both
    /// Exception.Create('msg') and Exception.Create, and user-defined
    /// subclasses (type EMy = class(Exception)) get an implicit
    /// parameterless constructor, so both constructors must exist.
    /// </summary>
    public class Exception : System.Exception
    {
        public Exception() { }
        public Exception(string message) : base(message) { }
    }

    public class EConvertError : Exception
    {
        public EConvertError() { }
        public EConvertError(string message) : base(message) { }
    }

    public class EAccessViolation : Exception
    {
        public EAccessViolation() { }
        public EAccessViolation(string message) : base(message) { }
    }

    public class EDivByZero : Exception
    {
        public EDivByZero() { }
        public EDivByZero(string message) : base(message) { }
    }
}
