using System.Drawing;
using System.Windows.Forms;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Flat light theme shared by the designer surface: pale gray
    /// backdrop, white panels, hairline borders, one blue accent,
    /// Segoe UI text. Everything in the designer shell, palette,
    /// inspector, and canvas reads colors and fonts from here so
    /// the look stays consistent (and a dark variant later only
    /// has to change this file).
    /// </summary>
    public static class Theme
    {
        public static readonly Color Backdrop =
            Color.FromArgb(0xE8, 0xEA, 0xED);
        public static readonly Color PanelBack =
            Color.FromArgb(0xF3, 0xF4, 0xF6);
        public static readonly Color Surface = Color.White;
        public static readonly Color Border =
            Color.FromArgb(0xD9, 0xDC, 0xE1);
        public static readonly Color Text =
            Color.FromArgb(0x1F, 0x23, 0x28);
        public static readonly Color MutedText =
            Color.FromArgb(0x6B, 0x72, 0x80);
        public static readonly Color Accent =
            Color.FromArgb(0x25, 0x63, 0xEB);
        public static readonly Color AccentSoft =
            Color.FromArgb(0xDB, 0xE7, 0xFD);
        public static readonly Color HoverBack =
            Color.FromArgb(0xE9, 0xEC, 0xF1);
        public static readonly Color GridDot =
            Color.FromArgb(0xC9, 0xCE, 0xD6);
        public static readonly Color Shadow =
            Color.FromArgb(0xC3, 0xC8, 0xD0);
        public static readonly Color TitleBarBack =
            Color.FromArgb(0x2B, 0x31, 0x3A);
        public static readonly Color TitleBarText = Color.White;
        public static readonly Color NamePlateBack =
            Color.FromArgb(0xEE, 0xF2, 0xF7);
        public static readonly Color Locked =
            Color.FromArgb(0x9C, 0xA3, 0xAF);

        public static readonly Font UiFont =
            new Font("Segoe UI", 9f);
        public static readonly Font UiFontSmall =
            new Font("Segoe UI", 8.5f);
        public static readonly Font HeaderFont =
            new Font("Segoe UI", 9f, FontStyle.Bold);
        public static readonly Font CategoryFont =
            new Font("Segoe UI", 8f, FontStyle.Bold);

        /// <summary>Panel section header ("Toolbox", ...).</summary>
        public static Label PanelHeader(string text)
        {
            var label = new Label();
            label.Dock = DockStyle.Top;
            label.Height = 30;
            label.Text = "  " + text;
            label.Font = HeaderFont;
            label.ForeColor = Text;
            label.BackColor = PanelBack;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 0, label.Height - 1,
                        label.Width, label.Height - 1);
            };
            return label;
        }

        /// <summary>Flat renderer for tool/status/context strips.</summary>
        public static ToolStripRenderer StripRenderer()
        {
            return new FlatStripRenderer();
        }

        private class FlatStripRenderer :
            ToolStripProfessionalRenderer
        {
            public FlatStripRenderer()
                : base(new FlatColorTable())
            {
                RoundedEdges = false;
            }

            protected override void OnRenderToolStripBorder(
                ToolStripRenderEventArgs e)
            {
                using (var pen = new Pen(Border))
                    e.Graphics.DrawLine(pen, 0,
                        e.ToolStrip.Height - 1,
                        e.ToolStrip.Width,
                        e.ToolStrip.Height - 1);
            }
        }

        private class FlatColorTable : ProfessionalColorTable
        {
            public override Color ToolStripGradientBegin
            { get { return PanelBack; } }
            public override Color ToolStripGradientMiddle
            { get { return PanelBack; } }
            public override Color ToolStripGradientEnd
            { get { return PanelBack; } }
            public override Color MenuStripGradientBegin
            { get { return PanelBack; } }
            public override Color MenuStripGradientEnd
            { get { return PanelBack; } }
            public override Color StatusStripGradientBegin
            { get { return PanelBack; } }
            public override Color StatusStripGradientEnd
            { get { return PanelBack; } }
            public override Color ToolStripBorder
            { get { return Border; } }
            public override Color SeparatorDark
            { get { return Border; } }
            public override Color SeparatorLight
            { get { return PanelBack; } }
            public override Color ButtonSelectedHighlight
            { get { return HoverBack; } }
            public override Color ButtonSelectedBorder
            { get { return Border; } }
            public override Color ButtonPressedHighlight
            { get { return AccentSoft; } }
            public override Color ButtonPressedBorder
            { get { return Accent; } }
            public override Color ButtonCheckedHighlight
            { get { return AccentSoft; } }
            public override Color ButtonCheckedHighlightBorder
            { get { return Accent; } }
            public override Color ButtonCheckedGradientBegin
            { get { return AccentSoft; } }
            public override Color ButtonCheckedGradientMiddle
            { get { return AccentSoft; } }
            public override Color ButtonCheckedGradientEnd
            { get { return AccentSoft; } }
            public override Color MenuItemSelected
            { get { return HoverBack; } }
            public override Color MenuItemBorder
            { get { return Border; } }
            public override Color MenuItemPressedGradientBegin
            { get { return PanelBack; } }
            public override Color MenuItemPressedGradientMiddle
            { get { return PanelBack; } }
            public override Color MenuItemPressedGradientEnd
            { get { return PanelBack; } }
            public override Color ToolStripDropDownBackground
            { get { return Surface; } }
            public override Color ImageMarginGradientBegin
            { get { return Surface; } }
            public override Color ImageMarginGradientMiddle
            { get { return Surface; } }
            public override Color ImageMarginGradientEnd
            { get { return Surface; } }
        }
    }
}
