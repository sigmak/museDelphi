unit MainUnit;

interface

uses
  Windows, Messages, SysUtils, Classes, Graphics, Controls, Forms,
  Dialogs, StdCtrls, Grids, DBGrids, ComCtrls, DBCtrls, DataModUnit;

type
  TMainForm = class(TForm)
    StringGrid1: TStringGrid;
    Label1: TLabel;
    TreeView1: TTreeView;
    ListView1: TListView;
    DBGrid1: TDBGrid;
    DBNavigator1: TDBNavigator;
    DBEdit1: TDBEdit;
    DBText1: TDBText;
    Button1: TButton;
    procedure FormCreate(Sender: TObject);
    procedure StringGrid1SelectCell(Sender: TObject; ACol,
      ARow: Integer; var CanSelect: Boolean);
    procedure TreeView1Change(Sender: TObject; Node: TTreeNode);
    procedure ListView1Click(Sender: TObject);
    procedure Button1Click(Sender: TObject);
  private
    { Private declarations }
  public
    { Public declarations }
  end;

var
  MainForm: TMainForm;

implementation

{$R *.dfm}

procedure TMainForm.FormCreate(Sender: TObject);
var
  root: TTreeNode;
  col: TListColumn;
  item: TListItem;
begin
  StringGrid1.ColWidths[0] := 40;
  StringGrid1.ColWidths[1] := 120;
  StringGrid1.Cells[1, 0] := 'Name';
  StringGrid1.Cells[2, 0] := 'Age';
  StringGrid1.Cells[0, 1] := '1';
  StringGrid1.Cells[1, 1] := 'raven';
  StringGrid1.Cells[2, 1] := '30';
  StringGrid1.Cells[0, 2] := '2';
  StringGrid1.Cells[1, 2] := 'muse';
  StringGrid1.Cells[2, 2] := '10';

  root := TreeView1.Items.Add(nil, 'Fruit');
  TreeView1.Items.AddChild(root, 'Apple');
  TreeView1.Items.AddChild(root, 'Banana');
  root.Expand;
  root := TreeView1.Items.Add(nil, 'Vegetable');
  TreeView1.Items.AddChild(root, 'Carrot');
  root.Expand;

  col := ListView1.Columns.Add;
  col.Caption := 'Name';
  col.Width := 100;
  col := ListView1.Columns.Add;
  col.Caption := 'Age';
  col.Width := 60;
  item := ListView1.Items.Add;
  item.Caption := 'raven';
  item.SubItems.Add('30');
  item := ListView1.Items.Add;
  item.Caption := 'muse';
  item.SubItems.Add('10');
end;

procedure TMainForm.StringGrid1SelectCell(Sender: TObject; ACol,
  ARow: Integer; var CanSelect: Boolean);
begin
  Label1.Caption := 'Selected ' + IntToStr(ACol) + ',' +
    IntToStr(ARow) + ' = ' + StringGrid1.Cells[ACol, ARow];
end;

procedure TMainForm.TreeView1Change(Sender: TObject; Node: TTreeNode);
begin
  Label1.Caption := 'Node: ' + Node.Text;
end;

procedure TMainForm.ListView1Click(Sender: TObject);
begin
  if ListView1.Selected <> nil then
    Label1.Caption := 'Item: ' + ListView1.Selected.Caption;
end;

procedure TMainForm.Button1Click(Sender: TObject);
begin
  DataModule1.ClientDataSet1.Next;
  if DataModule1.ClientDataSet1.Eof then
    DataModule1.ClientDataSet1.First;
end;

end.
