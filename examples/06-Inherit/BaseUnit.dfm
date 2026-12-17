object BaseForm: TBaseForm
  Left = 200
  Top = 120
  Width = 460
  Height = 260
  Caption = 'Base form'
  object Label1: TLabel
    Left = 16
    Top = 16
    Width = 300
    Height = 16
    Caption = 'Base label'
  end
  object Button1: TButton
    Left = 16
    Top = 48
    Width = 160
    Height = 28
    Caption = 'Base button'
    OnClick = Button1Click
  end
end
