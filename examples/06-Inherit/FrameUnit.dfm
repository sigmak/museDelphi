object InfoFrame: TInfoFrame
  Left = 0
  Top = 0
  Width = 400
  Height = 72
  object FrameLabel: TLabel
    Left = 8
    Top = 8
    Width = 340
    Height = 16
    Caption = 'Frame label'
  end
  object FrameButton: TButton
    Left = 8
    Top = 32
    Width = 160
    Height = 28
    Caption = 'Frame button'
    OnClick = FrameButtonClick
  end
end
