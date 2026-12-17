object DataModule1: TDataModule1
  Left = 200
  Top = 120
  Height = 160
  Width = 240
  OnCreate = DataModuleCreate
  object DataSource1: TDataSource
    DataSet = ClientDataSet1
    Left = 24
    Top = 64
  end
  object ClientDataSet1: TClientDataSet
    Left = 24
    Top = 16
  end
end
