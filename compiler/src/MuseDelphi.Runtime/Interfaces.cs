using System;

namespace MuseDelphi.Runtime
{
    /// <summary>
    /// Delphi IInterface/IUnknown (subset). Interface identity in
    /// museDelphi is the C# interface type itself; the GUID-based
    /// QueryInterface protocol is kept only as a callable surface
    /// for source compatibility.
    /// </summary>
    public interface IInterface
    {
        int QueryInterface(Guid iid, out object obj);
        int _AddRef();
        int _Release();
    }

    /// <summary>
    /// Delphi TInterfacedObject: base class for interface
    /// implementations. Reference counting is nominal only - the
    /// .NET garbage collector owns the lifetime, so _Release never
    /// destroys the object. Delphi code that relies on destruction
    /// when the last interface reference goes away (destructor side
    /// effects) will not observe it here.
    /// </summary>
    public class TInterfacedObject : IInterface
    {
        private int _refCount;

        public int RefCount
        {
            get { return _refCount; }
        }

        public virtual int _AddRef()
        {
            return ++_refCount;
        }

        public virtual int _Release()
        {
            return --_refCount;
        }

        public virtual int QueryInterface(Guid iid, out object obj)
        {
            // Without a GUID registry there is nothing to look up;
            // `is`/`as`/Supports are the supported tests.
            obj = null;
            return unchecked((int)0x80004002); // E_NOINTERFACE
        }
    }
}
