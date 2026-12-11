using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TaldoMacro
{
    internal enum LicenseState
    {
        Valid,
        Missing,
        Invalid,
        Expired,
        Revoked,
        Tampered
    }

    internal sealed class LicenseInfo
    {
        public string Id;
        public string Name;
        public string Token;
        public DateTime IssuedUtc;
        public DateTime ExpiresUtc;
        public bool Dev;

        public int DaysLeft
        {
            get
            {
                double d = (ExpiresUtc - DateTime.UtcNow).TotalDays;
                return d <= 0 ? 0 : (int)Math.Ceiling(d);
            }
        }
    }

    internal sealed class LicenseStatus
    {
        public LicenseState State;
        public LicenseInfo Info;
        public string Message;
    }

    internal static class LicenseManager
    {
        // Public key generated for Taldo Macro. Keep the private key outside the repo.
        private const string PublicKeyXml =
            @"<RSAKeyValue><Modulus>/MkEer/ujKJ0YjRlmNODCLgGC3x7CY1RnLVxddw2hzhxiitVJmfxKtYXVH9W13GirpHiG3xUEsJsOec76EQC1HJb375xbfzSn825GVNHmHKj/O2Thbgz9Y+3f966F4pGEvYnb18QaQDNDs7xRsqBU23e7VMF3nZTOhUjvaX6NFBLkXvQ6kGEfDVc5eu995YtO/XsJKOUzA5nbCV9aOjI9GDfrsXT89kqplYB1Kv2hhYI4WNi8Jt+R+MxfTTpKq0Ni4PIH1hypRIBxv6GtnFpvCOAkcaBlUQC53nL+ygIHCNMmvxy/2eQt0n1p3xzNDuraVHvypQHuUsY2reIY/x7hQ==</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";

        private const string ProductName = "TaldoMacro";
        private const string RevokedRawUrl = "https://raw.githubusercontent.com/gfmir100/TaldoMacro/main/licenses/revoked.json";
        private const string RevokedApiUrl = "https://api.github.com/repos/gfmir100/TaldoMacro/contents/licenses/revoked.json?ref=main";

        public const string StoreUrl = "https://github.com/gfmir100/TaldoMacro";
        public const string ReleasesUrl = "https://github.com/gfmir100/TaldoMacro/releases";

        public static LicenseInfo Current;

        public static string AppDataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "TaldoMacro");
            }
        }

        public static string LicensePath { get { return Path.Combine(AppDataDir, "license.key"); } }
        public static string RevokedCachePath { get { return Path.Combine(AppDataDir, "revoked.json"); } }
        public static string TamperFlagPath { get { return Path.Combine(AppDataDir, "tamper.flag"); } }

        public static string CurrentVersionText
        {
            get { return UpdateChecker.CurrentVersionText; }
        }

        public static LicenseStatus Load()
        {
            try
            {
                string flag = ReadTamperFlag();
                if (!string.IsNullOrEmpty(flag))
                {
                    LicenseStatus tampered = new LicenseStatus();
                    tampered.State = LicenseState.Tampered;
                    tampered.Message = "Licença revogada localmente por violação de integridade.\r\n\r\n" + flag;
                    return tampered;
                }

                string path = FindLicenseFile();
                if (path == null)
                {
                    LicenseStatus missing = new LicenseStatus();
                    missing.State = LicenseState.Missing;
                    missing.Message = "Nenhuma licença ativada.";
                    return missing;
                }

                string token = File.ReadAllText(path, Encoding.UTF8).Trim();
                LicenseInfo info;
                string error;
                if (!ValidateToken(token, out info, out error))
                {
                    LicenseStatus invalid = new LicenseStatus();
                    invalid.State = LicenseState.Invalid;
                    invalid.Message = error;
                    return invalid;
                }

                Current = info;

                if (info.ExpiresUtc <= DateTime.UtcNow)
                {
                    LicenseStatus expired = new LicenseStatus();
                    expired.State = LicenseState.Expired;
                    expired.Info = info;
                    expired.Message = "Licença expirada em " +
                        info.ExpiresUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture) + ".";
                    return expired;
                }

                if (IsRevoked(info.Id))
                {
                    LicenseStatus revoked = new LicenseStatus();
                    revoked.State = LicenseState.Revoked;
                    revoked.Info = info;
                    revoked.Message = "Licença revogada pelo fornecedor.";
                    return revoked;
                }

                LicenseStatus valid = new LicenseStatus();
                valid.State = LicenseState.Valid;
                valid.Info = info;
                valid.Message = "Licença válida.";
                return valid;
            }
            catch (Exception ex)
            {
                LicenseStatus error = new LicenseStatus();
                error.State = LicenseState.Invalid;
                error.Message = "Erro ao ler a licença: " + ex.Message;
                return error;
            }
        }

        public static bool ValidateToken(string token, out LicenseInfo info, out string error)
        {
            info = null;
            error = null;
            token = (token ?? "").Trim();
            if (token.Length == 0)
            {
                error = "Licença vazia.";
                return false;
            }

            string[] parts = token.Split('.');
            if (parts.Length != 3 || parts[0] != "TM1")
            {
                error = "Formato de licença inválido (esperado TM1....).";
                return false;
            }

            byte[] payloadBytes;
            byte[] signature;
            try
            {
                payloadBytes = FromBase64Url(parts[1]);
                signature = FromBase64Url(parts[2]);
            }
            catch
            {
                error = "Licença com codificação inválida.";
                return false;
            }

            try
            {
                using (RSA rsa = RSA.Create())
                {
                    rsa.FromXmlString(PublicKeyXml);
                    if (!rsa.VerifyData(payloadBytes, signature,
                        HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    {
                        error = "Assinatura da licença inválida.";
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                error = "Falha ao verificar a assinatura: " + ex.Message;
                return false;
            }

            LicensePayload p;
            try
            {
                JavaScriptSerializer js = new JavaScriptSerializer();
                p = js.Deserialize<LicensePayload>(Encoding.UTF8.GetString(payloadBytes));
            }
            catch (Exception ex)
            {
                error = "Conteúdo da licença inválido: " + ex.Message;
                return false;
            }

            if (p == null || p.product != ProductName)
            {
                error = "Esta licença não é do Taldo Macro.";
                return false;
            }

            DateTime issued;
            DateTime expires;
            if (!DateTime.TryParse(p.issued, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out issued) ||
                !DateTime.TryParse(p.expires, CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind, out expires))
            {
                error = "Datas da licença inválidas.";
                return false;
            }

            LicenseInfo li = new LicenseInfo();
            li.Id = p.id;
            li.Name = p.name;
            li.IssuedUtc = issued.ToUniversalTime();
            li.ExpiresUtc = expires.ToUniversalTime();
            li.Dev = p.dev;
            li.Token = token;
            info = li;
            return true;
        }

        public static bool Activate(string token, out string error)
        {
            error = null;
            if (File.Exists(TamperFlagPath))
            {
                error = "Este computador está bloqueado por violação de integridade.\r\n" +
                        "Remova o arquivo de bloqueio local somente se for o proprietário.";
                return false;
            }

            LicenseInfo info;
            if (!ValidateToken(token, out info, out error)) return false;
            if (info.ExpiresUtc <= DateTime.UtcNow)
            {
                error = "Esta licença está expirada.";
                return false;
            }

            if (IsRevoked(info.Id))
            {
                error = "Esta licença foi revogada.";
                return false;
            }

            try
            {
                Directory.CreateDirectory(AppDataDir);
                File.WriteAllText(LicensePath, info.Token, new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                error = "Não foi possível salvar a licença: " + ex.Message;
                return false;
            }

            Current = info;
            return true;
        }

        public static bool RefreshRevocation(int timeoutMs, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                string json = null;

                // The contents API is fresh; raw.githubusercontent.com can serve
                // a cached copy for a few minutes.
                try
                {
                    HttpWebRequest api = (HttpWebRequest)WebRequest.Create(RevokedApiUrl);
                    api.UserAgent = "TaldoMacro/" + CurrentVersionText;
                    api.Accept = "application/vnd.github+json";
                    api.Timeout = timeoutMs;
                    api.ReadWriteTimeout = timeoutMs;

                    using (HttpWebResponse resp = (HttpWebResponse)api.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        string body = sr.ReadToEnd();
                        JavaScriptSerializer js = new JavaScriptSerializer();
                        GhContent file = js.Deserialize<GhContent>(body);
                        if (file != null && !string.IsNullOrEmpty(file.content))
                        {
                            string b64 = file.content.Replace("\n", "").Replace("\r", "");
                            json = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
                        }
                    }
                }
                catch { }

                if (json == null)
                {
                    string url = RevokedRawUrl + "?t=" + DateTime.UtcNow.Ticks.ToString(CultureInfo.InvariantCulture);
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "TaldoMacro/" + CurrentVersionText;
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;

                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                    {
                        json = sr.ReadToEnd();
                    }
                }

                if (string.IsNullOrEmpty(json)) throw new InvalidDataException("Lista de revogação vazia.");

                JavaScriptSerializer parser = new JavaScriptSerializer();
                RevokedPayload data = parser.Deserialize<RevokedPayload>(json);
                if (data == null) throw new InvalidDataException("Lista de revogação inválida.");

                Directory.CreateDirectory(AppDataDir);
                File.WriteAllText(RevokedCachePath, json, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool IsRevoked(string licenseId)
        {
            if (string.IsNullOrEmpty(licenseId)) return false;
            HashSet<string> ids = LoadRevokedCache();
            return ids.Contains(licenseId);
        }

        public static void MarkTampered(string reason)
        {
            try
            {
                Directory.CreateDirectory(AppDataDir);
                string id = Current == null ? "" : Current.Id;
                string text = "Licença: " + id + "\r\n" +
                              "Motivo: " + reason + "\r\n" +
                              "Data: " + DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) + "\r\n";
                File.WriteAllText(TamperFlagPath, text, new UTF8Encoding(false));
            }
            catch { }
        }

        public static string ReadTamperFlag()
        {
            try
            {
                if (!File.Exists(TamperFlagPath)) return null;
                return File.ReadAllText(TamperFlagPath, Encoding.UTF8).Trim();
            }
            catch { return null; }
        }

        private static HashSet<string> LoadRevokedCache()
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(RevokedCachePath)) return ids;
                string json = File.ReadAllText(RevokedCachePath, Encoding.UTF8);
                JavaScriptSerializer js = new JavaScriptSerializer();
                RevokedPayload data = js.Deserialize<RevokedPayload>(json);
                if (data != null && data.revoked != null)
                {
                    for (int i = 0; i < data.revoked.Length; i++)
                        if (!string.IsNullOrEmpty(data.revoked[i])) ids.Add(data.revoked[i]);
                }
            }
            catch { }
            return ids;
        }

        private static string FindLicenseFile()
        {
            try
            {
                string local = Path.Combine(Application.StartupPath, "license.key");
                if (File.Exists(local)) return local;
            }
            catch { }

            if (File.Exists(LicensePath)) return LicensePath;
            return null;
        }

        private static byte[] FromBase64Url(string value)
        {
            string s = value.Replace('-', '+').Replace('_', '/');
            switch (s.Length % 4)
            {
                case 2: s += "=="; break;
                case 3: s += "="; break;
            }
            return Convert.FromBase64String(s);
        }

        [Serializable]
#pragma warning disable 0649
        public sealed class GhContent
        {
            public string content;
            public string encoding;
            public string sha;
        }
#pragma warning restore 0649

        [Serializable]
#pragma warning disable 0649
        public sealed class LicensePayload
        {
            public int v;
            public string product;
            public string id;
            public string name;
            public string issued;
            public string expires;
            public bool dev;
        }

        [Serializable]
        public sealed class RevokedPayload
        {
            public string[] revoked;
            public string updated;
        }
#pragma warning restore 0649
    }
}
