using System;
using System.Windows.Forms;
using MuseDelphi.Designer.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>Minimal component palette: a list of control classes.</summary>
    public class ComponentPalette : UserControl
    {
        private readonly ListBox _list = new ListBox();

        public event EventHandler<string> ControlChosen;

        public ComponentPalette()
        {
            _list.Dock = DockStyle.Fill;
            foreach (ControlInfo info in ControlCatalog.Controls)
                _list.Items.Add(info.DisplayName + " (" + info.ClassName + ")");
            _list.DoubleClick += delegate
            {
                int index = _list.SelectedIndex;
                if (index >= 0 && ControlChosen != null)
                    ControlChosen(this, ControlCatalog.Controls[index].ClassName);
            };
            Controls.Add(_list);
        }
    }
}
