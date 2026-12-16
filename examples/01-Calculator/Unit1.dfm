object Form1: TForm1
  Left = 200
  Top = 150
  Width = 320
  Height = 200
  Caption = 'Calculator'
  object Edit1: TEdit
    Left = 16
    Top = 16
    Width = 120
    Height = 21
    Text = '0'
  end
  object Edit2: TEdit
    Left = 152
    Top = 16
    Width = 120
    Height = 21
    Text = '0'
  end
  object Button1: TButton
    Left = 16
    Top = 56
    Width = 75
    Height = 25
    Caption = 'Add'
    OnClick = Button1Click
  end
  object Label1: TLabel
    Left = 112
    Top = 60
    Width = 65
    Height = 17
    Caption = '0'
  end
end
