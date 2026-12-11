using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace TaldoMacro
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
            {
                SelfTest.Run();
                return;
            }

            if (args.Length >= 2 && string.Equals(args[0], "--updatecheck", StringComparison.OrdinalIgnoreCase))
            {
                string error;
                UpdateInfo info = UpdateChecker.Check(args[1], 15000, out error);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("current=" + UpdateChecker.CurrentVersionText);
                if (info != null)
                {
                    sb.AppendLine("tag=" + info.Tag);
                    sb.AppendLine("version=" + info.Version);
                    sb.AppendLine("name=" + info.Name);
                    sb.AppendLine("asset=" + info.AssetName);
                    sb.AppendLine("assetUrl=" + info.AssetUrl);
                    sb.AppendLine("releaseUrl=" + info.ReleaseUrl);
                    sb.AppendLine("newer=" + UpdateChecker.IsNewer(info));
                }
                else
                {
                    sb.AppendLine("error=" + error);
                }
                try
                {
                    File.WriteAllText(Path.Combine(Application.StartupPath, "updatecheck.txt"), sb.ToString());
                }
                catch { }
                return;
            }

            if (args.Length >= 2 && string.Equals(args[0], "--licensecheck", StringComparison.OrdinalIgnoreCase))
            {                string token;
                try
                {
                    token = File.Exists(args[1])
                        ? File.ReadAllText(args[1], Encoding.UTF8).Trim()
                        : args[1];
                }
                catch (Exception ex)
                {
                    try
                    {
                        File.WriteAllText(Path.Combine(Application.StartupPath, "licensecheck.txt"),
                            "valid=False\r\nerror=" + ex.Message);
                    }
                    catch { }
                    return;
                }

                LicenseInfo info;
                string error;
                bool ok = LicenseManager.ValidateToken(token, out info, out error);
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("valid=" + ok);
                if (ok)
                {
                    sb.AppendLine("id=" + info.Id);
                    sb.AppendLine("name=" + info.Name);
                    sb.AppendLine("issued=" + info.IssuedUtc.ToString("o"));
                    sb.AppendLine("expires=" + info.ExpiresUtc.ToString("o"));
                    sb.AppendLine("daysLeft=" + info.DaysLeft);
                    sb.AppendLine("expired=" + (info.ExpiresUtc <= DateTime.UtcNow));
                    sb.AppendLine("revoked=" + LicenseManager.IsRevoked(info.Id));
                    sb.AppendLine("dev=" + info.Dev);
                }
                else
                {
                    sb.AppendLine("error=" + error);
                }
                try
                {
                    File.WriteAllText(Path.Combine(Application.StartupPath, "licensecheck.txt"), sb.ToString());
                }
                catch { }
                return;
            }

            if (args.Length >= 1 && string.Equals(args[0], "--tampercheck", StringComparison.OrdinalIgnoreCase))
            {
                string reason;
                bool tampered = Protection.IsTampered(out reason);
                try
                {
                    File.WriteAllText(Path.Combine(Application.StartupPath, "tampercheck.txt"),
                        "tampered=" + tampered + "\r\nreason=" + reason);
                }
                catch { }
                return;
            }

            bool compiled = false;
            try { compiled = Payload.TryReadFile(Application.ExecutablePath) != null; }
            catch { compiled = false; }

            if (compiled)
            {
                // A compiled macro is an independent player; allow it to run
                // alongside the main Taldo Macro window.
                RunApp();
                return;
            }

            bool created;
            using (Mutex single = new Mutex(true, "TaldoMacro_SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Taldo Macro já está em execução.", "Taldo Macro",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                RunApp();
            }
        }

        private static void RunApp()
        {
            Native.SetProcessDPIAware();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(e.Exception.Message, "Taldo Macro",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            if (!EnsureLicense()) return;

            Application.Run(new MainForm());
        }

        private static bool EnsureLicense()
        {
            LicenseStatus status = LicenseManager.Load();

            if (status.State == LicenseState.Tampered || status.State == LicenseState.Revoked)
            {
                MessageBox.Show(status.Message, "Taldo Macro — Licença",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            if (status.State == LicenseState.Valid)
                return ValidateActiveLicense(status);

            using (LicenseForm form = new LicenseForm(status))
            {
                if (form.ShowDialog() != DialogResult.OK) return false;
            }

            LicenseStatus after = LicenseManager.Load();
            if (after.State != LicenseState.Valid)
            {
                MessageBox.Show(after.Message, "Taldo Macro — Licença",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            return ValidateActiveLicense(after);
        }

        private static bool ValidateActiveLicense(LicenseStatus status)
        {
            if (status == null || status.Info == null) return false;

            if (!status.Info.Dev)
            {
                string reason;
                if (Protection.IsTampered(out reason))
                {
                    LicenseManager.MarkTampered(reason);
                    MessageBox.Show(
                        "Licença revogada por violação de integridade.\r\n\r\n" +
                        reason + "\r\n\r\nLicença: " + status.Info.Id,
                        "Taldo Macro — Licença",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
            }

            // Best-effort online revocation; offline still uses the cached list.
            string error;
            LicenseManager.RefreshRevocation(3000, out error);
            if (LicenseManager.IsRevoked(status.Info.Id))
            {
                MessageBox.Show("Licença revogada pelo fornecedor.", "Taldo Macro — Licença",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            return true;
        }
    }

    /// <summary>Offscreen verification of the image matcher (no UI, no input hooks).</summary>
    internal static class SelfTest
    {
        public static void Run()
        {
            StringBuilder log = new StringBuilder();
            try
            {
                using (Bitmap screen = new Bitmap(900, 700, PixelFormat.Format32bppArgb))
                {
                    DrawScene(screen, 500, 260);
                    using (Bitmap tpl = screen.Clone(new Rectangle(500, 260, 48, 48), PixelFormat.Format32bppArgb))
                    {
                        double score;
                        Point? p = ImageMatch.Find(screen, tpl, 0.8, out score);
                        log.AppendLine("T1 exata: esperado 500,260 obtido " + Desc(p) +
                                       " score=" + score.ToString("0.000"));
                    }
                }

                using (Bitmap screen = new Bitmap(900, 700, PixelFormat.Format32bppArgb))
                {
                    DrawScene(screen, 700, 450);
                    using (Bitmap tpl = MakePattern(48))
                    {
                        double score;
                        Point? p = ImageMatch.Find(screen, tpl, 0.8, out score);
                        log.AppendLine("T2 deslocada: esperado 700,450 obtido " + Desc(p) +
                                       " score=" + score.ToString("0.000"));
                    }
                }

                using (Bitmap screen = new Bitmap(900, 700, PixelFormat.Format32bppArgb))
                using (Graphics g = Graphics.FromImage(screen))
                {
                    g.Clear(Color.FromArgb(40, 40, 40));
                    using (Bitmap flat = new Bitmap(32, 32))
                    {
                        using (Graphics fg = Graphics.FromImage(flat)) fg.Clear(Color.FromArgb(128, 128, 128));
                        double score;
                        Point? p = ImageMatch.Find(screen, flat, 0.8, out score);
                        log.AppendLine("T3 lisa: esperado null obtido " + Desc(p) +
                                       " score=" + score.ToString("0.000"));
                    }
                }

                byte[] img;
                using (Bitmap tpl = MakePattern(24))
                using (MemoryStream ms = new MemoryStream())
                {
                    tpl.Save(ms, ImageFormat.Png);
                    img = ms.ToArray();
                }

                Recording rec = new Recording();
                rec.Steps.Add(new Step { Time = 0, Type = StepType.Move, X = 10, Y = 20 });
                rec.Steps.Add(new Step
                {
                    Time = 400,
                    Type = StepType.Down,
                    X = 30,
                    Y = 40,
                    Data = 0,
                    ImgOffX = 12,
                    ImgOffY = 12,
                    Image = img
                });
                rec.Steps.Add(new Step { Time = 460, Type = StepType.Up, X = 30, Y = 40, Data = 0 });

                byte[] blob = rec.Serialize();
                Recording back = Recording.Deserialize(blob);
                bool okRec = back.Steps.Count == 3 &&
                             back.Steps[1].Image != null &&
                             back.Steps[1].Image.Length == img.Length &&
                             back.Steps[2].Time == 460;
                log.AppendLine("T4 formato .mtrec: " + (okRec ? "OK" : "FALHOU") +
                               " (" + blob.Length + " bytes)");

                Payload pl = new Payload();
                pl.Rec = rec;
                pl.Speed = 1.5;
                pl.Loops = 2;
                Payload pb = Payload.Parse(pl.Serialize());
                bool okPayload = Math.Abs(pb.Speed - 1.5) < 0.0001 && pb.Loops == 2 &&
                                 pb.Rec.Steps.Count == 3;
                log.AppendLine("T5 payload: " + (okPayload ? "OK" : "FALHOU"));

                string tmp = Path.Combine(Path.GetTempPath(), "ttpro_" + Guid.NewGuid().ToString("N") + ".exe");
                try
                {
                    Payload.Append(Application.ExecutablePath, tmp, pl);
                    Payload fromExe = Payload.TryReadFile(tmp);
                    bool okExe = fromExe != null && fromExe.Loops == 2 &&
                                 fromExe.Rec.Steps.Count == 3;
                    log.AppendLine("T6 EXE exportado: " + (okExe ? "OK" : "FALHOU") +
                                   " (" + new FileInfo(tmp).Length + " bytes)");
                }
                finally
                {
                    try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                }
            }
            catch (Exception ex)
            {
                log.AppendLine("ERROR: " + ex);
            }

            try
            {
                File.WriteAllText(Path.Combine(Application.StartupPath, "selftest.txt"), log.ToString());
            }
            catch { }
        }

        private static string Desc(Point? p)
        {
            return p.HasValue ? (p.Value.X + "," + p.Value.Y) : "null";
        }

        private static void DrawScene(Bitmap bmp, int patternX, int patternY)
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.FromArgb(26, 26, 32));
                Random rnd = new Random(20240707);
                for (int i = 0; i < 70; i++)
                {
                    using (SolidBrush b = new SolidBrush(Color.FromArgb(
                        rnd.Next(10, 240), rnd.Next(10, 240), rnd.Next(10, 240))))
                    {
                        int w = rnd.Next(12, 110);
                        int h = rnd.Next(12, 110);
                        g.FillRectangle(b, rnd.Next(0, bmp.Width - w), rnd.Next(0, bmp.Height - h), w, h);
                    }
                }
            }
            DrawPattern(bmp, patternX, patternY);
        }

        private static Bitmap MakePattern(int size)
        {
            Bitmap bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            DrawPattern(bmp, 0, 0);
            return bmp;
        }

        private static void DrawPattern(Bitmap bmp, int ox, int oy)
        {
            int w = Math.Min(48, bmp.Width - ox);
            int h = Math.Min(48, bmp.Height - oy);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int r = (x * 13 + y * 31 + 17) % 256;
                    int g = (x * 53 + y * 11 + 91) % 256;
                    int b = (x * 7 + y * 97 + 43) % 256;
                    bmp.SetPixel(ox + x, oy + y, Color.FromArgb(r, g, b));
                }
            }
        }
    }
}
