object MainForm: TMainForm
  Left = 200
  Top = 120
  Width = 420
  Height = 320
  Caption = 'Shims'
  OnCreate = FormCreate
  object SpinEdit1: TSpinEdit
    Left = 16
    Top = 16
    Width = 121
    Height = 22
    MaxValue = 10
    MinValue = 0
    TabOrder = 0
    Value = 5
    OnChange = SpinEdit1Change
  end
  object Calendar1: TCalendar
    Left = 16
    Top = 56
    Width = 227
    Height = 160
    Day = 17
    Month = 12
    Year = 2026
    StartOfWeek = dowMonday
    TabOrder = 1
    OnChange = Calendar1Change
  end
  object Label1: TLabel
    Left = 16
    Top = 232
    Width = 300
    Height = 17
    Caption = 'Value: ? / Date: ?'
  end
end
