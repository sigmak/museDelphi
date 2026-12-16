using System;
using System.Collections.Generic;
using System.Windows.Forms;
using MuseDelphi.Runtime;

namespace MuseDelphi.Vcl
{
    /// <summary>Delphi TNotifyEvent: procedure(Sender: TObject) of object.</summary>
    public delegate void TNotifyEvent(object Sender);

    public class TForm : Form
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new void Show()
        {
            base.Show();
        }

        public int ShowModal()
        {
            return (int)ShowDialog();
        }
    }

    public class TButton : Button
    {
        public TButton()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }
    }

    public class TEdit : TextBox
    {
        public TEdit()
        {
            TextChanged += delegate { if (OnChange != null) OnChange(this); };
        }

        public TNotifyEvent OnChange { get; set; }
    }

    public class TLabel : Label
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }

        public TLabel()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }
    }

    /// <summary>Lines collection for TMemo (subset of TStrings).</summary>
    public class TMemoLines
    {
        private readonly TMemo _memo;

        public TMemoLines(TMemo memo)
        {
            _memo = memo;
        }

        public int Count
        {
            get { return _memo.LinesArray.Length; }
        }

        public string this[int index]
        {
            get { return _memo.LinesArray[index]; }
            set
            {
                string[] lines = _memo.LinesArray;
                lines[index] = value ?? "";
                _memo.LinesArray = lines;
            }
        }

        public int Add(string s)
        {
            var lines = new List<string>(_memo.LinesArray);
            lines.Add(s ?? "");
            _memo.LinesArray = lines.ToArray();
            return lines.Count - 1;
        }

        public void Clear()
        {
            _memo.Text = "";
        }
    }

    public class TMemo : TextBox
    {
        private TMemoLines _lines;

        public TMemo()
        {
            Multiline = true;
            ScrollBars = ScrollBars.Vertical;
            TextChanged += delegate { if (OnChange != null) OnChange(this); };
        }

        internal string[] LinesArray
        {
            get { return base.Lines; }
            set { base.Lines = value; }
        }

        public new TMemoLines Lines
        {
            get
            {
                if (_lines == null) _lines = new TMemoLines(this);
                return _lines;
            }
        }

        public TNotifyEvent OnChange { get; set; }
    }

    public class TCheckBox : CheckBox
    {
        public TCheckBox()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }
    }

    public class TPanel : Panel
    {
        private string _caption = "";

        public string Caption
        {
            get { return _caption; }
            set { _caption = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }

        public TPanel()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }
    }

    /// <summary>Delphi Dialogs unit (subset).</summary>
    public static class Dialogs
    {
        public static void ShowMessage(string msg)
        {
            MessageBox.Show(msg ?? "");
        }
    }

    /// <summary>Delphi Application object (subset).</summary>
    public static class Application
    {
        public static string Title { get; set; } = "";
        public static TForm MainForm { get; private set; }

        public static void Initialize()
        {
            System.Windows.Forms.Application.EnableVisualStyles();
            System.Windows.Forms.Application.SetCompatibleTextRenderingDefault(false);
        }

        public static void CreateForm<T>(out T form) where T : TForm, new()
        {
            form = new T();
            if (MainForm == null) MainForm = form;
        }

        public static void Run()
        {
            if (MainForm != null)
                System.Windows.Forms.Application.Run(MainForm);
            else
                System.Windows.Forms.Application.Run(new Form());
        }
    }
}
