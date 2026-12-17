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
        public TForm()
        {
            FormClosed += delegate
            {
                if (OnDestroy != null) OnDestroy(this);
            };
        }

        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        // Delphi OnCreate/OnDestroy. The generated constructor
        // invokes OnCreate after InitializeComponent (only in the
        // most-derived class, so a derived form's handler runs
        // after its overrides and new controls exist).
        public TNotifyEvent OnCreate { get; set; }
        public TNotifyEvent OnDestroy { get; set; }

        public new void Show()
        {
            base.Show();
        }

        public int ShowModal()
        {
            return (int)ShowDialog();
        }
    }

    /// <summary>
    /// Delphi TFrame: a reusable control container. A frame unit's
    /// DFM becomes its InitializeComponent; a form embeds it with
    /// an `inline` DFM node, which creates the frame instance and
    /// applies property overrides to its components.
    /// </summary>
    public class TFrame : UserControl
    {
        private string _caption = "";

        public TFrame()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public string Caption
        {
            get { return _caption; }
            set { _caption = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnCreate { get; set; }
        public TNotifyEvent OnDestroy { get; set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing && OnDestroy != null) OnDestroy(this);
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Delphi TDataModule: a non-visual component container
    /// (datasets, data sources, timers, ...). Created with
    /// Application.CreateForm like a form; other units reach its
    /// components through the global variable
    /// (DataModule1.ClientDataSet1).
    /// </summary>
    public class TDataModule : System.ComponentModel.Component
    {
        public string Name { get; set; } = "";

        public TNotifyEvent OnCreate { get; set; }
        public TNotifyEvent OnDestroy { get; set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing && OnDestroy != null) OnDestroy(this);
            base.Dispose(disposing);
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

    /// <summary>
    /// TStrings adapter over a WinForms item collection (ComboBox /
    /// ListBox Items), so Delphi code like Items.Add('x'),
    /// Items.Count, Items[0] works unchanged.
    /// </summary>
    public class TStrings
    {
        private readonly System.Collections.IList _items;
        private readonly Action _onChanged;

        public TStrings(System.Collections.IList items)
            : this(items, null)
        {
        }

        public TStrings(System.Collections.IList items, Action onChanged)
        {
            _items = items;
            _onChanged = onChanged;
        }

        private void Changed()
        {
            if (_onChanged != null) _onChanged();
        }

        public int Count
        {
            get { return _items.Count; }
        }

        public string this[int index]
        {
            get { return _items[index] == null ? "" : _items[index].ToString(); }
            set { _items[index] = value ?? ""; }
        }

        public int Add(string s)
        {
            int index = _items.Add(s ?? "");
            Changed();
            return index;
        }

        public void Delete(int index)
        {
            _items.RemoveAt(index);
            Changed();
        }

        public void Clear()
        {
            _items.Clear();
            Changed();
        }

        public int IndexOf(string s)
        {
            return _items.IndexOf(s ?? "");
        }

        public string Text
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (object item in _items)
                    sb.AppendLine(item == null ? "" : item.ToString());
                return sb.ToString();
            }
            set
            {
                _items.Clear();
                if (string.IsNullOrEmpty(value)) return;
                foreach (string line in value.Replace("\r\n", "\n").Split('\n'))
                    if (line.Length > 0) _items.Add(line);
            }
        }
    }

    public class TGroupBox : GroupBox
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }

        public TGroupBox()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }
    }

    public class TRadioButton : RadioButton
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }

        public TRadioButton()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }
    }

    public class TComboBox : ComboBox
    {
        private TStrings _items;
        private int _pendingItemIndex = -1;

        public TComboBox()
        {
            SelectedIndexChanged += delegate
            {
                if (OnChange != null) OnChange(this);
            };
            Click += delegate { if (OnClick != null) OnClick(this); };
            DoubleClick += delegate { if (OnDblClick != null) OnDblClick(this); };
        }

        public new TStrings Items
        {
            get
            {
                if (_items == null)
                    _items = new TStrings(base.Items, ApplyPendingItemIndex);
                return _items;
            }
        }

        // Delphi DFM order puts ItemIndex before Items.Strings;
        // WinForms throws when SelectedIndex is set with no items,
        // so remember it and apply once items exist.
        private void ApplyPendingItemIndex()
        {
            if (_pendingItemIndex >= 0 &&
                _pendingItemIndex < base.Items.Count)
                SelectedIndex = _pendingItemIndex;
        }

        public int ItemIndex
        {
            get { return SelectedIndex; }
            set
            {
                _pendingItemIndex = value;
                if (value < 0) SelectedIndex = -1;
                else ApplyPendingItemIndex();
            }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnChange { get; set; }
        public TNotifyEvent OnDblClick { get; set; }
    }

    public class TListBox : ListBox
    {
        private TStrings _items;
        private int _pendingItemIndex = -1;

        public TListBox()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
            DoubleClick += delegate { if (OnDblClick != null) OnDblClick(this); };
        }

        public new TStrings Items
        {
            get
            {
                if (_items == null)
                    _items = new TStrings(base.Items, ApplyPendingItemIndex);
                return _items;
            }
        }

        private void ApplyPendingItemIndex()
        {
            if (_pendingItemIndex >= 0 &&
                _pendingItemIndex < base.Items.Count)
                SelectedIndex = _pendingItemIndex;
        }

        public int ItemIndex
        {
            get { return SelectedIndex; }
            set
            {
                _pendingItemIndex = value;
                if (value < 0) SelectedIndex = -1;
                else ApplyPendingItemIndex();
            }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnDblClick { get; set; }
    }

    public class TImage : PictureBox
    {
        public bool Stretch
        {
            get { return SizeMode == PictureBoxSizeMode.StretchImage; }
            set
            {
                SizeMode = value
                    ? PictureBoxSizeMode.StretchImage
                    : PictureBoxSizeMode.Normal;
            }
        }

        public bool Center
        {
            get { return SizeMode == PictureBoxSizeMode.CenterImage; }
            set
            {
                if (value) SizeMode = PictureBoxSizeMode.CenterImage;
            }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnDblClick { get; set; }

        public TImage()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
            DoubleClick += delegate { if (OnDblClick != null) OnDblClick(this); };
        }
    }

    /// <summary>TShape: outline only (Brush/Pen colors not mapped yet).</summary>
    public class TShape : Panel
    {
        // Delphi TShapeType ident from the DFM (stRectangle, stEllipse, ...)
        public string Shape { get; set; } = "stRectangle";

        public new TNotifyEvent OnClick { get; set; }

        public TShape()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            int w = Math.Max(0, Width - 1);
            int h = Math.Max(0, Height - 1);
            if (Shape == "stEllipse" || Shape == "stCircle")
                e.Graphics.DrawEllipse(System.Drawing.Pens.Black, 0, 0, w, h);
            else if (Shape == "stRoundRect" || Shape == "stRoundSquare")
                e.Graphics.DrawRectangle(System.Drawing.Pens.Black, 0, 0, w, h);
            else
                e.Graphics.DrawRectangle(System.Drawing.Pens.Black, 0, 0, w, h);
        }
    }

    public class TBevel : Panel
    {
        // Delphi TBevelStyle ident (bsLowered, bsRaised, ...)
        public string Style { get; set; } = "bsLowered";

        public TBevel()
        {
            BorderStyle = BorderStyle.FixedSingle;
        }
    }

    public class TStaticText : Label
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public new TNotifyEvent OnClick { get; set; }

        public TStaticText()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }
    }

    public class TProgressBar : ProgressBar
    {
        public int Min
        {
            get { return Minimum; }
            set { Minimum = value; }
        }

        public int Max
        {
            get { return Maximum; }
            set { Maximum = value; }
        }

        public int Position
        {
            get { return Value; }
            set { Value = Math.Max(Minimum, Math.Min(Maximum, value)); }
        }

        public void StepIt()
        {
            PerformStep();
        }
    }

    public class TTrackBar : TrackBar
    {
        public TTrackBar()
        {
            ValueChanged += delegate { if (OnChange != null) OnChange(this); };
        }

        public int Min
        {
            get { return Minimum; }
            set { Minimum = value; }
        }

        public int Max
        {
            get { return Maximum; }
            set { Maximum = value; }
        }

        public int Position
        {
            get { return Value; }
            set { Value = Math.Max(Minimum, Math.Min(Maximum, value)); }
        }

        public int Frequency
        {
            get { return TickFrequency; }
            set { TickFrequency = value; }
        }

        public TNotifyEvent OnChange { get; set; }
    }

    public class TUpDown : NumericUpDown
    {
        public TUpDown()
        {
            ValueChanged += delegate { if (OnChange != null) OnChange(this); };
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public int Min
        {
            get { return (int)Minimum; }
            set { Minimum = value; }
        }

        public int Max
        {
            get { return (int)Maximum; }
            set { Maximum = value; }
        }

        public int Position
        {
            get { return (int)Value; }
            set { Value = Math.Max(Minimum, Math.Min(Maximum, value)); }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnChange { get; set; }
    }

    public class TDateTimePicker : DateTimePicker
    {
        public TDateTimePicker()
        {
            ValueChanged += delegate { if (OnChange != null) OnChange(this); };
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        // Delphi Date/Time are TDateTime; here they are System.DateTime.
        public DateTime Date
        {
            get { return Value.Date; }
            set { Value = value.Date + Value.TimeOfDay; }
        }

        public DateTime Time
        {
            get { return Value; }
            set { Value = Value.Date + value.TimeOfDay; }
        }

        public new TNotifyEvent OnClick { get; set; }
        public TNotifyEvent OnChange { get; set; }
    }

    public class TPageControl : TabControl
    {
        public TPageControl()
        {
            SelectedIndexChanged += delegate
            {
                if (OnChange != null) OnChange(this);
            };
        }

        public int ActivePageIndex
        {
            get { return SelectedIndex; }
            set { SelectedIndex = value; }
        }

        public TTabSheet ActivePage
        {
            get { return SelectedTab as TTabSheet; }
            set { SelectedTab = value; }
        }

        public int PageCount
        {
            get { return TabCount; }
        }

        public TNotifyEvent OnChange { get; set; }
    }

    public class TTabSheet : TabPage
    {
        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public TPageControl PageControl
        {
            get { return Parent as TPageControl; }
        }

        public TNotifyEvent OnShow { get; set; }
        public TNotifyEvent OnHide { get; set; }
    }

    /// <summary>Non-visual: created as a form field, never added to Controls.</summary>
    public class TTimer : System.ComponentModel.Component
    {
        private readonly Timer _timer = new Timer();

        public TTimer()
        {
            // Delphi TTimer defaults to Enabled = True.
            _timer.Enabled = true;
            _timer.Tick += delegate { if (OnTimer != null) OnTimer(this); };
        }

        public string Name { get; set; } = "";

        public int Interval
        {
            get { return _timer.Interval; }
            set { _timer.Interval = Math.Max(1, value); }
        }

        public bool Enabled
        {
            get { return _timer.Enabled; }
            set { _timer.Enabled = value; }
        }

        public TNotifyEvent OnTimer { get; set; }
    }

    public class TMenuItem : ToolStripMenuItem
    {
        public TMenuItem()
        {
            Click += delegate { if (OnClick != null) OnClick(this); };
        }

        public string Caption
        {
            get { return Text; }
            set { Text = value ?? ""; }
        }

        public int Count
        {
            get { return DropDownItems.Count; }
        }

        public TMenuItem this[int index]
        {
            get { return DropDownItems[index] as TMenuItem; }
        }

        public void Add(TMenuItem item)
        {
            DropDownItems.Add(item);
        }

        public new TNotifyEvent OnClick { get; set; }
    }

    public class TMainMenu : MenuStrip
    {
    }

    /// <summary>Non-visual: items only, shown via Popup or PopupMenu property.</summary>
    public class TPopupMenu : ContextMenuStrip
    {
        public void Popup(int x, int y)
        {
            Show(x, y);
        }
    }

    /// <summary>Non-visual file dialog (TOpenDialog subset).</summary>
    public class TOpenDialog : System.ComponentModel.Component
    {
        protected readonly OpenFileDialog Dialog = new OpenFileDialog();

        public string Name { get; set; } = "";

        public string Title
        {
            get { return Dialog.Title; }
            set { Dialog.Title = value ?? ""; }
        }

        public string Filter
        {
            get { return Dialog.Filter; }
            set { Dialog.Filter = value ?? ""; }
        }

        public string FileName
        {
            get { return Dialog.FileName; }
            set { Dialog.FileName = value ?? ""; }
        }

        public string InitialDir
        {
            get { return Dialog.InitialDirectory; }
            set { Dialog.InitialDirectory = value ?? ""; }
        }

        public string DefaultExt
        {
            get { return Dialog.DefaultExt; }
            set { Dialog.DefaultExt = value ?? ""; }
        }

        public bool Execute()
        {
            return Dialog.ShowDialog() == DialogResult.OK;
        }
    }

    /// <summary>Non-visual file dialog (TSaveDialog subset).</summary>
    public class TSaveDialog : System.ComponentModel.Component
    {
        protected readonly SaveFileDialog Dialog = new SaveFileDialog();

        public string Name { get; set; } = "";

        public string Title
        {
            get { return Dialog.Title; }
            set { Dialog.Title = value ?? ""; }
        }

        public string Filter
        {
            get { return Dialog.Filter; }
            set { Dialog.Filter = value ?? ""; }
        }

        public string FileName
        {
            get { return Dialog.FileName; }
            set { Dialog.FileName = value ?? ""; }
        }

        public string InitialDir
        {
            get { return Dialog.InitialDirectory; }
            set { Dialog.InitialDirectory = value ?? ""; }
        }

        public string DefaultExt
        {
            get { return Dialog.DefaultExt; }
            set { Dialog.DefaultExt = value ?? ""; }
        }

        public bool Execute()
        {
            return Dialog.ShowDialog() == DialogResult.OK;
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

        // Delphi Application.CreateForm, also used for data
        // modules: the first TForm created becomes the main form,
        // data modules are simply constructed (their OnCreate runs
        // from the generated constructor).
        public static void CreateForm<T>(out T form) where T : class, new()
        {
            form = new T();
            TForm main = form as TForm;
            if (MainForm == null && main != null) MainForm = main;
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
