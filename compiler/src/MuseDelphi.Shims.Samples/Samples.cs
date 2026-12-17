using System;
using System.Windows.Forms;
using MuseDelphi.Vcl;

namespace MuseDelphi.Shims.Samples
{
    /// <summary>
    /// First third-party shim pack: the Delphi "Samples" components
    /// (Spin / Calendar units) that shipped with Delphi as demo
    /// source and ended up in many real projects, usually without
    /// the source at hand. A project uses this pack by declaring
    /// the mappings in musedelphic.shims.json next to its .dpr
    /// (see examples/08-Shims); the transpiler then generates these
    /// types wherever TSpinEdit/TCalendar appear.
    ///
    /// TBitBtn is deliberately NOT in this pack: it is standard VCL
    /// (Buttons unit), so it belongs in MuseDelphi.Vcl itself in a
    /// later VCL batch, not in a third-party shim pack. Shim packs
    /// are for components whose source the user does not have.
    /// </summary>
    public class TSpinEdit : NumericUpDown
    {
        private int _minValue;
        private int _maxValue;
        private string _caption = "";

        public TSpinEdit()
        {
            // Delphi defaults: MinValue/MaxValue 0/0 (unrestricted),
            // Increment 1. NumericUpDown defaults to 0..100, which
            // would clamp a Delphi value before the DFM range is
            // applied, so start unrestricted.
            Minimum = int.MinValue;
            Maximum = int.MaxValue;
            Increment = 1;
            ValueChanged += delegate
            {
                if (OnChange != null) OnChange(this);
            };
            Click += delegate
            {
                if (OnClick != null) OnClick(this);
            };
        }

        // Delphi Value is Integer; NumericUpDown.Value is decimal.
        public new int Value
        {
            get { return (int)base.Value; }
            set { base.Value = Clamp(value); }
        }

        // Delphi: when MinValue == MaxValue there is no range
        // restriction. The DFM may set Value before the range, so
        // applying a range re-clamps through NumericUpDown itself.
        public int MinValue
        {
            get { return _minValue; }
            set
            {
                _minValue = value;
                ApplyRange();
            }
        }

        public int MaxValue
        {
            get { return _maxValue; }
            set
            {
                _maxValue = value;
                ApplyRange();
            }
        }

        public new int Increment
        {
            get { return (int)base.Increment; }
            set { base.Increment = value < 1 ? 1 : value; }
        }

        // Delphi EditorEnabled=False forbids typing (spin only).
        public bool EditorEnabled
        {
            get { return !ReadOnly; }
            set { ReadOnly = !value; }
        }

        // Stored only: the shim contract exposes Caption so a DFM
        // Caption assignment compiles (see Shims.cs).
        public string Caption
        {
            get { return _caption; }
            set { _caption = value ?? ""; }
        }

        public TNotifyEvent OnChange { get; set; }
        public new TNotifyEvent OnClick { get; set; }

        private void ApplyRange()
        {
            if (_minValue < _maxValue)
            {
                // Widen first so neither setter clamps the other.
                Minimum = int.MinValue;
                Maximum = int.MaxValue;
                Minimum = _minValue;
                Maximum = _maxValue;
            }
            else
            {
                Minimum = int.MinValue;
                Maximum = int.MaxValue;
            }
        }

        private int Clamp(int value)
        {
            if (_minValue < _maxValue)
            {
                if (value < _minValue) return _minValue;
                if (value > _maxValue) return _maxValue;
            }
            return value;
        }
    }

    /// <summary>
    /// Delphi Samples TCalendar (Calendar unit): a month calendar
    /// with Day/Month/Year/CalendarDate and OnChange. Backed by
    /// WinForms MonthCalendar. CalendarDate is System.DateTime
    /// (Delphi TDateTime maps to it); a DFM-stored CalendarDate
    /// float is not converted by the transpiler yet (TODO comment),
    /// Day/Month/Year in the DFM do convert.
    /// </summary>
    public class TCalendar : MonthCalendar
    {
        private string _caption = "";
        private string _startOfWeek = "dowSunday";
        private bool _useCurrentDate;

        public TCalendar()
        {
            MaxSelectionCount = 1;
            DateChanged += delegate
            {
                if (OnChange != null) OnChange(this);
            };
            Click += delegate
            {
                if (OnClick != null) OnClick(this);
            };
        }

        public DateTime CalendarDate
        {
            get { return SelectionStart.Date; }
            set { SetDate(value.Date); }
        }

        public int Day
        {
            get { return SelectionStart.Day; }
            set { SetDate(SafeDate(Year, Month, value)); }
        }

        public int Month
        {
            get { return SelectionStart.Month; }
            set { SetDate(SafeDate(Year, value, Day)); }
        }

        public int Year
        {
            get { return SelectionStart.Year; }
            set { SetDate(SafeDate(value, Month, Day)); }
        }

        // Delphi TDayOfWeek ident (dowSunday..dowSaturday), kept as
        // a string like TShape.Shape; applied to FirstDayOfWeek.
        public string StartOfWeek
        {
            get { return _startOfWeek; }
            set
            {
                _startOfWeek = value ?? "dowSunday";
                FirstDayOfWeek = ParseDayOfWeek(_startOfWeek);
            }
        }

        public bool UseCurrentDate
        {
            get { return _useCurrentDate; }
            set
            {
                _useCurrentDate = value;
                if (value) SetDate(DateTime.Today);
            }
        }

        // Stored only, per the shim contract (see TSpinEdit).
        public string Caption
        {
            get { return _caption; }
            set { _caption = value ?? ""; }
        }

        public TNotifyEvent OnChange { get; set; }
        public new TNotifyEvent OnClick { get; set; }

        public void NextMonth()
        {
            SetDate(SelectionStart.AddMonths(1));
        }

        public void PrevMonth()
        {
            SetDate(SelectionStart.AddMonths(-1));
        }

        public void NextYear()
        {
            SetDate(SelectionStart.AddYears(1));
        }

        public void PrevYear()
        {
            SetDate(SelectionStart.AddYears(-1));
        }

        private new void SetDate(DateTime date)
        {
            if (date < MinDate) date = MinDate;
            if (date > MaxDate) date = MaxDate;
            SelectionStart = date;
            SelectionEnd = date;
        }

        // DFM order may set Day=31 before Month=2; clamp instead of
        // throwing during InitializeComponent.
        private static DateTime SafeDate(int year, int month, int day)
        {
            if (year < 1) year = 1;
            if (year > 9999) year = 9999;
            if (month < 1) month = 1;
            if (month > 12) month = 12;
            int days = DateTime.DaysInMonth(year, month);
            if (day < 1) day = 1;
            if (day > days) day = days;
            return new DateTime(year, month, day);
        }

        private static System.Windows.Forms.Day ParseDayOfWeek(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                case "dowmonday": return System.Windows.Forms.Day.Monday;
                case "dowtuesday": return System.Windows.Forms.Day.Tuesday;
                case "dowwednesday": return System.Windows.Forms.Day.Wednesday;
                case "dowthursday": return System.Windows.Forms.Day.Thursday;
                case "dowfriday": return System.Windows.Forms.Day.Friday;
                case "dowsaturday": return System.Windows.Forms.Day.Saturday;
                default: return System.Windows.Forms.Day.Sunday;
            }
        }
    }
}
