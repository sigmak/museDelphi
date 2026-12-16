using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace MuseDelphi.Runtime
{
    /// <summary>Delphi TStringList compatibility (subset).</summary>
    public class TStringList
    {
        private readonly List<string> _items = new List<string>();

        public int Count
        {
            get { return _items.Count; }
        }

        public string this[int index]
        {
            get { return _items[index]; }
            set { _items[index] = value ?? ""; }
        }

        public int Add(string s)
        {
            _items.Add(s ?? "");
            return _items.Count - 1;
        }

        public void Delete(int index)
        {
            _items.RemoveAt(index);
        }

        public void Clear()
        {
            _items.Clear();
        }

        public int IndexOf(string s)
        {
            return _items.IndexOf(s ?? "");
        }

        public string Text
        {
            get
            {
                if (_items.Count == 0) return "";
                return string.Join("\r\n", _items) + "\r\n";
            }
            set
            {
                _items.Clear();
                if (string.IsNullOrEmpty(value)) return;
                string[] lines = value.Replace("\r\n", "\n").Split('\n');
                int count = lines.Length;
                if (count > 0 && lines[count - 1] == "") count--;
                for (int i = 0; i < count; i++) _items.Add(lines[i]);
            }
        }

        public void LoadFromFile(string fileName)
        {
            Text = File.ReadAllText(fileName, Encoding.UTF8);
        }

        public void SaveToFile(string fileName)
        {
            File.WriteAllText(fileName, Text, Encoding.UTF8);
        }
    }
}
