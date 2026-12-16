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
        };

        public static ControlInfo Find(string className)
        {
            foreach (ControlInfo info in Controls)
                if (info.ClassName == className) return info;
            return null;
        }
    }
}
