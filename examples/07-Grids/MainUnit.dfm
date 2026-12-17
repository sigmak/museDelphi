object MainForm: TMainForm
  Left = 200
  Top = 120
  Width = 820
  Height = 500
  Caption = 'Grids'
  OnCreate = FormCreate
  object StringGrid1: TStringGrid
    Left = 16
    Top = 16
    Width = 368
    Height = 160
    ColCount = 4
    RowCount = 5
    FixedCols = 1
    FixedRows = 1
    Options = [goFixedVertLine, goFixedHorzLine, goVertLine,
      goHorzLine, goRangeSelect, goEditing]
    TabOrder = 0
    OnSelectCell = StringGrid1SelectCell
  end
  object Label1: TLabel
    Left = 16
    Top = 184
    Width = 368
    Height = 17
    Caption = 'Select a cell, node or item'
  end
  object TreeView1: TTreeView
    Left = 400
    Top = 16
    Width = 176
    Height = 160
    TabOrder = 1
    OnChange = TreeView1Change
  end
  object ListView1: TListView
    Left = 592
    Top = 16
    Width = 200
    Height = 160
    TabOrder = 2
    ViewStyle = vsReport
    OnClick = ListView1Click
  end
  object DBGrid1: TDBGrid
    Left = 16
    Top = 216
    Width = 480
    Height = 160
    DataSource = DataModule1.DataSource1
    TabOrder = 3
  end
  object DBNavigator1: TDBNavigator
    Left = 16
    Top = 384
    Width = 380
    Height = 26
    DataSource = DataModule1.DataSource1
    TabOrder = 4
  end
  object DBEdit1: TDBEdit
    Left = 512
    Top = 216
    Width = 160
    Height = 21
    DataField = 'Name'
    DataSource = DataModule1.DataSource1
    TabOrder = 5
  end
  object DBText1: TDBText
    Left = 512
    Top = 248
    Width = 160
    Height = 17
    DataField = 'Age'
    DataSource = DataModule1.DataSource1
  end
  object Button1: TButton
    Left = 512
    Top = 280
    Width = 160
    Height = 25
    Caption = 'Next (code)'
    TabOrder = 6
    OnClick = Button1Click
  end
end
