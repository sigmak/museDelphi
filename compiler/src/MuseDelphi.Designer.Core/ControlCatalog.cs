using System.Collections.Generic;

namespace MuseDelphi.Designer.Core
{
    public class ControlInfo
    {
        public string ClassName = "";
        public string DisplayName = "";
        public int DefaultWidth;
        public int DefaultHeight;
        public bool HasCaption;
    }

    /// <summary>Components the skeleton designer can place.</summary>
    public static class ControlCatalog
    {
        public static readonly List<ControlInfo> Controls = new List<ControlInfo>
        {
            new ControlInfo { ClassName = "TButton", DisplayName = "Button",
                DefaultWidth = 75, DefaultHeight = 25, HasCaption = true },
            new ControlInfo { ClassName = "TEdit", DisplayName = "Edit",
                DefaultWidth = 121, DefaultHeight = 21 },
            new ControlInfo { ClassName = "TLabel", DisplayName = "Label",
                DefaultWidth = 65, DefaultHeight = 17, HasCaption = true },
            new ControlInfo { ClassName = "TMemo", DisplayName = "Memo",
                DefaultWidth = 185, DefaultHeight = 89 },
            new ControlInfo { ClassName = "TCheckBox", DisplayName = "CheckBox",
                DefaultWidth = 97, DefaultHeight = 17, HasCaption = true },
            new ControlInfo { ClassName = "TPanel", DisplayName = "Panel",
                DefaultWidth = 185, DefaultHeight = 41, HasCaption = true },
            new ControlInfo { ClassName = "TGroupBox", DisplayName = "GroupBox",
                DefaultWidth = 185, DefaultHeight = 105, HasCaption = true },
            new ControlInfo { ClassName = "TRadioButton", DisplayName = "RadioButton",
                DefaultWidth = 113, DefaultHeight = 17, HasCaption = true },
            new ControlInfo { ClassName = "TComboBox", DisplayName = "ComboBox",
                DefaultWidth = 145, DefaultHeight = 21 },
            new ControlInfo { ClassName = "TListBox", DisplayName = "ListBox",
                DefaultWidth = 121, DefaultHeight = 97 },
            new ControlInfo { ClassName = "TImage", DisplayName = "Image",
                DefaultWidth = 105, DefaultHeight = 105 },
            new ControlInfo { ClassName = "TShape", DisplayName = "Shape",
                DefaultWidth = 65, DefaultHeight = 65 },
            new ControlInfo { ClassName = "TBevel", DisplayName = "Bevel",
                DefaultWidth = 50, DefaultHeight = 50 },
            new ControlInfo { ClassName = "TStaticText", DisplayName = "StaticText",
                DefaultWidth = 65, DefaultHeight = 17, HasCaption = true },
            new ControlInfo { ClassName = "TProgressBar", DisplayName = "ProgressBar",
                DefaultWidth = 150, DefaultHeight = 16 },
            new ControlInfo { ClassName = "TTrackBar", DisplayName = "TrackBar",
                DefaultWidth = 150, DefaultHeight = 45 },
            new ControlInfo { ClassName = "TUpDown", DisplayName = "UpDown",
                DefaultWidth = 45, DefaultHeight = 21 },
            new ControlInfo { ClassName = "TDateTimePicker", DisplayName = "DateTimePicker",
                DefaultWidth = 186, DefaultHeight = 21 },
            new ControlInfo { ClassName = "TPageControl", DisplayName = "PageControl",
                DefaultWidth = 289, DefaultHeight = 193 },
            new ControlInfo { ClassName = "TTabSheet", DisplayName = "TabSheet",
                DefaultWidth = 281, DefaultHeight = 169, HasCaption = true },
            new ControlInfo { ClassName = "TTimer", DisplayName = "Timer",
                DefaultWidth = 28, DefaultHeight = 28 },
            new ControlInfo { ClassName = "TMainMenu", DisplayName = "MainMenu",
                DefaultWidth = 28, DefaultHeight = 28 },
            new ControlInfo { ClassName = "TMenuItem", DisplayName = "MenuItem",
                DefaultWidth = 75, DefaultHeight = 19, HasCaption = true },
            new ControlInfo { ClassName = "TPopupMenu", DisplayName = "PopupMenu",
                DefaultWidth = 28, DefaultHeight = 28 },
            new ControlInfo { ClassName = "TOpenDialog", DisplayName = "OpenDialog",
                DefaultWidth = 28, DefaultHeight = 28 },
            new ControlInfo { ClassName = "TSaveDialog", DisplayName = "SaveDialog",
                DefaultWidth = 28, DefaultHeight = 28 },
            new ControlInfo { ClassName = "TStringGrid", DisplayName = "StringGrid",
                DefaultWidth = 320, DefaultHeight = 160 },
            new ControlInfo { ClassName = "TDrawGrid", DisplayName = "DrawGrid",
                DefaultWidth = 320, DefaultHeight = 160 },
            new ControlInfo { ClassName = "TDBGrid", DisplayName = "DBGrid",
                DefaultWidth = 320, DefaultHeight = 160 },
            new ControlInfo { ClassName = "TDBEdit", DisplayName = "DBEdit",
                DefaultWidth = 121, DefaultHeight = 21 },
            new ControlInfo { ClassName = "TDBText", DisplayName = "DBText",
                DefaultWidth = 65, DefaultHeight = 17, HasCaption = true },
            new ControlInfo { ClassName = "TDBNavigator", DisplayName = "DBNavigator",
                DefaultWidth = 376, DefaultHeight = 26 },
            new ControlInfo { ClassName = "TTreeView", DisplayName = "TreeView",
                DefaultWidth = 185, DefaultHeight = 169 },
            new ControlInfo { ClassName = "TListView", DisplayName = "ListView",
                DefaultWidth = 250, DefaultHeight = 169 },
        };

        public static ControlInfo Find(string className)
        {
            foreach (ControlInfo info in Controls)
                if (info.ClassName == className) return info;
            return null;
        }
    }
}
