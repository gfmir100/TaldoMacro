using System;
using System.Drawing;
using System.Windows.Forms;

namespace TinyTaskPro
{
    /// <summary>Small numeric prompt (speed / loops / padding).</summary>
    internal sealed class NumberDialog : Form
    {
        private readonly NumericUpDown _num;

        private NumberDialog(string title, string label, decimal min, decimal max, decimal value,
                             int decimals, decimal increment)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(330, 132);
            Font = new Font("Segoe UI", 9F);

            Label lbl = new Label();
            lbl.Text = label;
            lbl.AutoSize = false;
            lbl.SetBounds(14, 14, 300, 34);
            Controls.Add(lbl);

            _num = new NumericUpDown();
            _num.Minimum = min;
            _num.Maximum = max;
            _num.Value = Math.Max(min, Math.Min(max, value));
            _num.DecimalPlaces = decimals;
            _num.Increment = increment;
            _num.SetBounds(14, 50, 120, 24);
            Controls.Add(_num);

            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(174, 94, 68, 26);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(246, 94, 70, 26);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        public static bool Ask(IWin32Window owner, string title, string label, decimal min, decimal max,
                               decimal value, int decimals, decimal increment, out decimal result)
        {
            using (NumberDialog d = new NumberDialog(title, label, min, max, value, decimals, increment))
            {
                bool ok = d.ShowDialog(owner) == DialogResult.OK;
                result = d._num.Value;
                return ok;
            }
        }
    }

    /// <summary>Image-click detection settings.</summary>
    internal sealed class ImageDialog : Form
    {
        private readonly ComboBox _size;
        private readonly NumericUpDown _tol;
        private readonly NumericUpDown _timeout;
        private readonly CheckBox _local;
        private readonly ComboBox _fallback;

        private ImageDialog(int size, int tolerance, int timeout, bool localFirst, int fallback)
        {
            Text = "Detecção de imagem";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(380, 258);
            Font = new Font("Segoe UI", 9F);

            AddLabel("Trecho capturado ao redor do cursor:", 14, 14);
            _size = new ComboBox();
            _size.DropDownStyle = ComboBoxStyle.DropDownList;
            _size.Items.AddRange(new object[] { 24, 32, 40, 48, 64 });
            _size.SetBounds(14, 36, 90, 24);
            _size.SelectedItem = size;
            if (_size.SelectedIndex < 0) _size.SelectedIndex = 1;
            Controls.Add(_size);

            AddLabel("Tolerância (%):", 14, 70);
            _tol = new NumericUpDown();
            _tol.Minimum = 50;
            _tol.Maximum = 99;
            _tol.Value = Math.Max(50, Math.Min(99, tolerance));
            _tol.SetBounds(14, 92, 90, 24);
            Controls.Add(_tol);

            AddLabel("Espera (s):", 14, 126);
            _timeout = new NumericUpDown();
            _timeout.Minimum = 0;
            _timeout.Maximum = 120;
            _timeout.Value = Math.Max(0, Math.Min(120, timeout));
            _timeout.SetBounds(14, 148, 90, 24);
            Controls.Add(_timeout);

            _local = new CheckBox();
            _local.Text = "Procurar primeiro perto do local gravado (mais rápido)";
            _local.Checked = localFirst;
            _local.SetBounds(130, 94, 240, 22);
            Controls.Add(_local);

            AddLabel("Se a imagem não for encontrada:", 130, 126);
            _fallback = new ComboBox();
            _fallback.DropDownStyle = ComboBoxStyle.DropDownList;
            _fallback.Items.AddRange(new object[] {
                "Aguardar imagem (até encontrar)",
                "Pular este clique",
                "Parar a reprodução"
            });
            _fallback.SetBounds(130, 148, 236, 24);
            _fallback.SelectedIndex = Math.Max(0, Math.Min(2, fallback));
            Controls.Add(_fallback);

            Label note = new Label();
            note.Text = "Aguardar = espera até a imagem aparecer. A espera acima vale para Pular/Parar.";
            note.AutoSize = false;
            note.SetBounds(14, 180, 352, 22);
            note.ForeColor = System.Drawing.Color.DimGray;
            Controls.Add(note);

            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(222, 210, 70, 26);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(296, 210, 70, 26);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        private void AddLabel(string text, int x, int y)
        {
            Label l = new Label();
            l.Text = text;
            l.AutoSize = true;
            l.Location = new Point(x, y);
            Controls.Add(l);
        }

        public static bool Ask(IWin32Window owner, ref int size, ref int tolerance, ref int timeout,
                               ref bool localFirst, ref int fallback)
        {
            using (ImageDialog d = new ImageDialog(size, tolerance, timeout, localFirst, fallback))
            {
                if (d.ShowDialog(owner) != DialogResult.OK) return false;
                size = Convert.ToInt32(d._size.SelectedItem);
                tolerance = (int)d._tol.Value;
                timeout = (int)d._timeout.Value;
                localFirst = d._local.Checked;
                fallback = d._fallback.SelectedIndex;
                return true;
            }
        }
    }
}
