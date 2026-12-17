using System;
using System.Collections.Generic;

namespace MuseDelphi.Runtime
{
    /// <summary>
    /// Delphi set value (set of TDay, set of Char, set of 1..10).
    ///
    /// Representation choice: one non-generic struct holding the
    /// ordinal values of the elements. Delphi sets are ordinal sets
    /// of at most 256 elements and set literals in source do not
    /// carry their element type, so a generic TSet&lt;T&gt; would
    /// force the transpiler to know the element type at every
    /// literal. Ordinals keep literals, `in`, Include/Exclude and
    /// the + - * operators uniform across enum/char/integer sets.
    ///
    /// Value-copy semantics: Delphi sets copy on assignment. The
    /// operators below always build a new set, and Include/Exclude
    /// are generated as s = s.With(x) / s.Without(x), so a copied
    /// set is never mutated through another variable. The default
    /// struct value (null backing store) is the empty set, matching
    /// Delphi zero-initialization.
    /// </summary>
    public struct TSet : IEquatable<TSet>
    {
        private readonly HashSet<int> _items;

        public TSet(params int[] ordinals)
        {
            _items = new HashSet<int>();
            if (ordinals != null)
                foreach (int ordinal in ordinals)
                    _items.Add(ordinal);
        }

        private TSet(HashSet<int> items)
        {
            _items = items;
        }

        /// <summary>Set literal range element: [3..5], ['a'..'z'].</summary>
        public static TSet Range(int low, int high)
        {
            var items = new HashSet<int>();
            for (int i = low; i <= high; i++)
                items.Add(i);
            return new TSet(items);
        }

        public int Count
        {
            get { return _items == null ? 0 : _items.Count; }
        }

        public bool Contains(int ordinal)
        {
            return _items != null && _items.Contains(ordinal);
        }

        /// <summary>Include(S, x) as a value: returns S + [x].</summary>
        public TSet With(int ordinal)
        {
            var items = CopyItems();
            items.Add(ordinal);
            return new TSet(items);
        }

        /// <summary>Exclude(S, x) as a value: returns S - [x].</summary>
        public TSet Without(int ordinal)
        {
            var items = CopyItems();
            items.Remove(ordinal);
            return new TSet(items);
        }

        private HashSet<int> CopyItems()
        {
            return _items == null
                ? new HashSet<int>()
                : new HashSet<int>(_items);
        }

        public static TSet operator +(TSet a, TSet b)
        {
            var items = a.CopyItems();
            if (b._items != null) items.UnionWith(b._items);
            return new TSet(items);
        }

        public static TSet operator -(TSet a, TSet b)
        {
            var items = a.CopyItems();
            if (b._items != null) items.ExceptWith(b._items);
            return new TSet(items);
        }

        public static TSet operator *(TSet a, TSet b)
        {
            var items = a.CopyItems();
            if (b._items == null) items.Clear();
            else items.IntersectWith(b._items);
            return new TSet(items);
        }

        // Delphi subset/superset: A <= B, A >= B.
        public static bool operator <=(TSet a, TSet b)
        {
            if (a._items == null || a._items.Count == 0) return true;
            return b._items != null && a._items.IsSubsetOf(b._items);
        }

        public static bool operator >=(TSet a, TSet b)
        {
            return b <= a;
        }

        public static bool operator ==(TSet a, TSet b)
        {
            if (a.Count != b.Count) return false;
            if (a._items == null || b._items == null) return true;
            return a._items.SetEquals(b._items);
        }

        public static bool operator !=(TSet a, TSet b)
        {
            return !(a == b);
        }

        public bool Equals(TSet other)
        {
            return this == other;
        }

        public override bool Equals(object obj)
        {
            return obj is TSet && Equals((TSet)obj);
        }

        public override int GetHashCode()
        {
            int hash = 0;
            if (_items != null)
                foreach (int ordinal in _items)
                    hash ^= ordinal.GetHashCode();
            return hash;
        }

        public override string ToString()
        {
            if (_items == null || _items.Count == 0) return "[]";
            var sorted = new List<int>(_items);
            sorted.Sort();
            var parts = new List<string>();
            foreach (int ordinal in sorted)
                parts.Add(ordinal.ToString(
                    System.Globalization.CultureInfo.InvariantCulture));
            return "[" + string.Join(", ", parts) + "]";
        }
    }
}
