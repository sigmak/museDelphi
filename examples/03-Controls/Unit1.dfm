object Form1: TForm1
  Left = 200
  Top = 150
  Width = 420
  Height = 340
  Caption = 'Controls'
  Menu = MainMenu1
  object MainMenu1: TMainMenu
    Left = 16
    Top = 8
    object File1: TMenuItem
      Caption = 'File'
      object Exit1: TMenuItem
        Caption = 'Exit'
        OnClick = Exit1Click
      end
    end
    object Help1: TMenuItem
      Caption = 'Help'
      object About1: TMenuItem
        Caption = 'About'
        OnClick = About1Click
      end
    end
  end
  object GroupBox1: TGroupBox
    Left = 16
    Top = 16
    Width = 180
    Height = 80
    Caption = 'Speed'
    object RadioButton1: TRadioButton
      Left = 16
      Top = 24
      Width = 90
      Height = 17
      Caption = 'Fast'
      Checked = True
      TabOrder = 0
    end
    object RadioButton2: TRadioButton
      Left = 16
      Top = 48
      Width = 90
      Height = 17
      Caption = 'Slow'
      TabOrder = 1
    end
  end
  object ComboBox1: TComboBox
    Left = 216
    Top = 16
    Width = 160
    Height = 21
    ItemIndex = 0
    TabOrder = 1
    Text = 'Apple'
    Items.Strings = (
      'Apple'
      'Banana'
      'Cherry')
  end
  object ListBox1: TListBox
    Left = 216
    Top = 48
    Width = 160
    Height = 80
    ItemHeight = 13
    TabOrder = 2
    Items.Strings = (
      'Red'
      'Green'
      'Blue')
  end
  object ProgressBar1: TProgressBar
    Left = 16
    Top = 160
    Width = 360
    Height = 20
    Max = 100
    Position = 0
    TabOrder = 3
  end
  object Button1: TButton
    Left = 16
    Top = 196
    Width = 90
    Height = 25
    Caption = 'Apply'
    TabOrder = 4
    OnClick = Button1Click
  end
  object Label1: TLabel
    Left = 120
    Top = 200
    Width = 240
    Height = 17
    Caption = '(not applied yet)'
  end
  object Timer1: TTimer
    Interval = 500
    OnTimer = Timer1Timer
    Left = 376
    Top = 8
  end
end
