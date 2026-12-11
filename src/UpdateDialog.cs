using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace TinyTaskPro
{
    /// <summary>Dialog shown when a newer GitHub release is available.</summary>
    internal sealed class UpdateDialog : Form
    {
        private readonly UpdateInfo _info;

        private UpdateDialog(UpdateInfo info, string current)
        {
            _info = info;
            Text = "Atualização disponível";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(560, 430);
            Font = new Font("Segoe UI", 9F);

            Label title = new Label();
            title.Text = "Nova versão disponível: " + info.Tag;
            title.Font = new Font("Segoe UI", 13F, FontStyle.Bold);
            title.SetBounds(16, 14, 528, 30);
            Controls.Add(title);

            Label versions = new Label();
            versions.Text = "Versão atual: " + current + "    →    nova: " + info.Version;
            versions.SetBounds(16, 46, 528, 20);
            Controls.Add(versions);

            TextBox notes = new TextBox();
            notes.Multiline = true;
            notes.ReadOnly = true;
            notes.ScrollBars = ScrollBars.Vertical;
            notes.BackColor = Color.White;
            notes.SetBounds(16, 76, 528, 250);
            notes.Text = string.IsNullOrEmpty(info.Notes) ? "Sem notas de versão." : info.Notes;
            Controls.Add(notes);

            Label hint = new Label();
            hint.Text = "O download abre no navegador. Feche o app e substitua o TinyTaskPro.exe pela nova versão.";
            hint.ForeColor = Color.DimGray;
            hint.SetBounds(16, 334, 528, 34);
            Controls.Add(hint);

            int x = 16;
            if (!string.IsNullOrEmpty(info.AssetUrl))
            {
                Button download = new Button();
                download.Text = "Baixar atualização";
                download.SetBounds(x, 386, 140, 30);
                download.Click += delegate { OpenUrl(info.AssetUrl); };
                Controls.Add(download);
                x += 148;
            }

            Button page = new Button();
            page.Text = "Página da release";
            page.SetBounds(x, 386, 140, 30);
            page.Click += delegate { OpenUrl(info.ReleaseUrl); };
            Controls.Add(page);
            x += 148;

            Button close = new Button();
            close.Text = "Fechar";
            close.DialogResult = DialogResult.Cancel;
            close.SetBounds(464, 386, 80, 30);
            Controls.Add(close);

            CancelButton = close;
        }

        private void OpenUrl(string url)
        {
            if (string.IsNullOrEmpty(url)) return;
            try { Process.Start(url); }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível abrir o navegador:\r\n" + ex.Message,
                    "TinyTask Pro", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void ShowUpdate(IWin32Window owner, UpdateInfo info, string current)
        {
            using (UpdateDialog d = new UpdateDialog(info, current))
            {
                d.ShowDialog(owner);
            }
        }
    }

    /// <summary>Small text prompt (repository configuration).</summary>
    internal sealed class TextPromptDialog : Form
    {
        private readonly TextBox _text;

        private TextPromptDialog(string title, string label, string initial)
        {
            Text = title;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(430, 150);
            Font = new Font("Segoe UI", 9F);

            Label lbl = new Label();
            lbl.Text = label;
            lbl.AutoSize = false;
            lbl.SetBounds(14, 14, 400, 40);
            Controls.Add(lbl);

            _text = new TextBox();
            _text.SetBounds(14, 58, 400, 24);
            _text.Text = initial ?? "";
            Controls.Add(_text);

            Button ok = new Button();
            ok.Text = "OK";
            ok.DialogResult = DialogResult.OK;
            ok.SetBounds(266, 108, 70, 26);
            Controls.Add(ok);

            Button cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.SetBounds(342, 108, 74, 26);
            Controls.Add(cancel);

            AcceptButton = ok;
            CancelButton = cancel;
        }

        public static bool Ask(IWin32Window owner, string title, string label, string initial, out string result)
        {
            using (TextPromptDialog d = new TextPromptDialog(title, label, initial))
            {
                bool ok = d.ShowDialog(owner) == DialogResult.OK;
                result = d._text.Text.Trim();
                return ok;
            }
        }
    }
}
