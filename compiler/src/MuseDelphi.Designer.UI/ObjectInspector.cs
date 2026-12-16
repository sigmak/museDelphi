using System;
using System.Windows.Forms;
using MuseDelphi.Compiler.Core;

namespace MuseDelphi.Designer.UI
{
    /// <summary>
    /// Minimal Object Inspector: property name/value grid over a DFM
    /// node. Editing a value writes back into the model.
    /// </summary>
    public class ObjectInspector : UserControl
    {
        private readonly DataGridView _grid = new DataGridView();
        private DfmNode _node;

        public event EventHandler PropertyChanged;

        public ObjectInspector()
        {
            _grid.Dock = DockStyle.Fill;
            _grid.AllowUserToAddRows = false;
            _grid.RowHeadersVisible = false;
            _grid.Columns.Add("Name", "Property");
            _grid.Columns.Add("Value", "Value");
            _grid.Columns[0].ReadOnly = true;
            _grid.CellEndEdit += OnCellEndEdit;
            Controls.Add(_grid);
        }

        public void ShowNode(DfmNode node)
        {
            _node = node;
            _grid.Rows.Clear();
            if (node == null) return;
            _grid.Rows.Add("(Name)", node.Name);
            _grid.Rows.Add("(Class)", node.ClassName);
            foreach (DfmProperty prop in node.Properties)
                _grid.Rows.Add(prop.Name, prop.Value);
        }

        private void OnCellEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (_node == null || e.RowIndex < 2) return;
            string name = Convert.ToString(_grid.Rows[e.RowIndex].Cells[0].Value);
            string value = Convert.ToString(_grid.Rows[e.RowIndex].Cells[1].Value);
            _node.SetProperty(name, value);
            if (PropertyChanged != null) PropertyChanged(this, EventArgs.Empty);
        }
    }
}
