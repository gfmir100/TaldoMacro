using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace TaldoMacro
{
    internal sealed class LicenseForm : Form
    {
        private readonly TextBox _token;
        private readonly Label _status;
        private readonly LicenseStatus _initial;

        public LicenseForm(LicenseStatus status)
        {
            _initial = status;

            Text = "Taldo Macro — Licença";
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            TopMost = true;
            ClientSize = new Size(620, 440);
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.FromArgb(24, 24, 30);

            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch { }

            Label title = new Label();
            title.Text = "Taldo Macro";
            title.Font = new Font("Segoe UI", 20F, FontStyle.Bold);
            title.ForeColor = Color.White;
            title.SetBounds(22, 18, 400, 36);
            Controls.Add(title);

            Label version = new Label();
            version.Text = "Versão " + LicenseManager.CurrentVersionText + " — licença de 30 dias";
            version.ForeColor = Color.FromArgb(180, 180, 195);
            version.SetBounds(24, 56, 500, 20);
            Controls.Add(version);

            _status = new Label();
            _status.SetBounds(24, 86, 572, 44);
            _status.ForeColor = Color.FromArgb(210, 210, 220);
            _status.Text = BuildStatusText(status);
            Controls.Add(_status);

            Label prompt = new Label();
            prompt.Text = "Cole sua licença abaixo (começa com TM1.):";
            prompt.ForeColor = Color.FromArgb(210, 210, 220);
            prompt.SetBounds(24, 138, 500, 20);
            Controls.Add(prompt);

            _token = new TextBox();
            _token.Multiline = true;
            _token.ScrollBars = ScrollBars.Vertical;
            _token.WordWrap = true;
            _token.BackColor = Color.FromArgb(245, 245, 250);
            _token.SetBounds(24, 162, 572, 140);
            Controls.Add(_token);

            Button activate = new Button();
            activate.Text = "Ativar licença";
            activate.SetBounds(24, 322, 150, 32);
            activate.Click += delegate { TryActivate(); };
            Controls.Add(activate);

            Button paste = new Button();
            paste.Text = "Colar";
            paste.SetBounds(182, 322, 90, 32);
            paste.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText()) _token.Text = Clipboard.GetText().Trim();
                }
                catch { }
            };
            Controls.Add(paste);

            Button get = new Button();
            get.Text = "Obter licença";
            get.SetBounds(280, 322, 130, 32);
            get.Click += delegate
            {
                try { Process.Start(LicenseManager.StoreUrl); }
                catch { }
            };
            Controls.Add(get);

            Button exit = new Button();
            exit.Text = "Sair";
            exit.SetBounds(500, 322, 96, 32);
            exit.Click += delegate { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(exit);

            Label footer = new Label();
            footer.Text = "Licenças de 30 dias. Renovação e revogação são gerenciadas pelo fornecedor.";
            footer.ForeColor = Color.FromArgb(140, 140, 155);
            footer.SetBounds(24, 372, 572, 40);
            Controls.Add(footer);

            AcceptButton = activate;
            CancelButton = exit;

            if (status != null && status.State == LicenseState.Valid && status.Info != null)
            {
                _token.Text = status.Info.Token;
                _status.ForeColor = Color.FromArgb(130, 225, 150);
            }
            else if (status != null && (status.State == LicenseState.Expired || status.State == LicenseState.Invalid))
            {
                _status.ForeColor = Color.FromArgb(255, 170, 110);
            }
        }

        private static string BuildStatusText(LicenseStatus status)
        {
            if (status == null) return "Nenhuma licença ativada.";
            if (status.Info != null)
            {
                LicenseInfo li = status.Info;
                string state = status.State == LicenseState.Expired ? "EXPIRADA" :
                               status.State == LicenseState.Valid ? "ATIVA" : "LICENÇA";
                return state + " — " + li.Name +
                       "\r\nID: " + ShortId(li.Id) +
                       "  •  expira em " + li.ExpiresUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm") +
                       " (" + li.DaysLeft + " dias)";
            }
            return status.Message;
        }

        private static string ShortId(string id)
        {
            if (string.IsNullOrEmpty(id)) return "-";
            return id.Length <= 12 ? id : id.Substring(0, 8) + "…";
        }

        private void TryActivate()
        {
            string token = (_token.Text ?? "").Trim();
            if (token.Length == 0)
            {
                MessageBox.Show(this, "Cole a licença antes de ativar.", "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string error;
            if (!LicenseManager.Activate(token, out error))
            {
                MessageBox.Show(this, error, "Licença inválida",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Online revocation is best-effort; offline activation still works.
            string netError;
            LicenseManager.RefreshRevocation(4000, out netError);
            if (LicenseManager.IsRevoked(LicenseManager.Current.Id))
            {
                MessageBox.Show(this, "Esta licença foi revogada pelo fornecedor.", "Licença revogada",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
