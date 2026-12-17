inherited MainForm: TMainForm
  Caption = 'Inherited main form'
  OnCreate = FormCreate
  inherited Label1: TLabel
    Caption = 'Inherited label (overridden)'
  end
  inherited Button1: TButton
    Caption = 'Inherited button'
  end
  object DataLabel: TLabel
    Left = 16
    Top = 92
    Width = 300
    Height = 16
    Caption = 'Data: (not loaded)'
  end
  object NextButton: TButton
    Left = 196
    Top = 48
    Width = 140
    Height = 28
    Caption = 'Next record'
    OnClick = NextButtonClick
  end
  inline InfoFrame1: TInfoFrame
    Left = 16
    Top = 128
    Width = 400
    Height = 72
    inherited FrameLabel: TLabel
      Caption = 'Frame label (overridden in host)'
    end
  end
end
