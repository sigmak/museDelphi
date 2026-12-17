using System;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Component palette: pick a class, then click the canvas to
    /// place it. Picking raises ClassPicked; the shell arms the
    /// canvas placement mode with it.
    /// </summary>
    public class ComponentPalette : UserControl
    {
        private readonly ListBox _list = new ListBox();

        public event EventHandler<string> ClassPicked;

        public ComponentPalette()
        {
            var header = new Label();
            header.Dock = DockStyle.Top;
            header.Text = "Palette: pick, then click canvas";
            header.AutoSize = false;
            header.Height = 20;

            _list.Dock = DockStyle.Fill;
            foreach (ControlInfo info in ControlCatalog.Controls)
                _list.Items.Add(info.DisplayName + " (" + info.ClassName + ")");
            _list.SelectedIndexChanged += delegate
            {
                int index = _list.SelectedIndex;
                if (index >= 0 && ClassPicked != null)
                    ClassPicked(this, ControlCatalog.Controls[index].ClassName);
            };
            Controls.Add(_list);
            Controls.Add(header);
        }

        /// <summary>Clear the pick after a placement completes.</summary>
        public void ClearPick()
        {
            _list.SelectedIndex = -1;
        }
    }
}
