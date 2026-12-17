unit FrameUnit;

interface

uses
  Windows, Messages, SysUtils, Classes, Graphics, Controls, Forms,
  Dialogs, StdCtrls;

type
  TInfoFrame = class(TFrame)
    FrameLabel: TLabel;
    FrameButton: TButton;
    procedure FrameButtonClick(Sender: TObject);
  private
    { Private declarations }
  public
    { Public declarations }
  end;

implementation

{$R *.dfm}

procedure TInfoFrame.FrameButtonClick(Sender: TObject);
begin
  FrameLabel.Caption := 'Frame button clicked';
end;

end.
