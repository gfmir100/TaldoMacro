using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Web.Script.Serialization;

namespace TinyTaskPro
{
    internal sealed class UpdateInfo
    {
        public Version Version;
        public string Tag;
        public string Name;
        public string Notes;
        public string ReleaseUrl;
        public string AssetUrl;
        public string AssetName;
    }

    /// <summary>Checks the latest GitHub release and compares it with this build.</summary>
    internal static class UpdateChecker
    {
        public static Version CurrentVersion
        {
            get { return Assembly.GetExecutingAssembly().GetName().Version; }
        }

        public static string CurrentVersionText
        {
            get
            {
                Version v = CurrentVersion;
                return v.Major + "." + v.Minor + "." + Math.Max(0, v.Build);
            }
        }

        public static UpdateInfo Check(string repo, int timeoutMs, out string error)
        {
            error = null;
            repo = (repo ?? "").Trim().Trim('/');
            if (repo.Length == 0 || repo.IndexOf('/') <= 0)
            {
                error = "Repositório não configurado (use usuario/repositorio).";
                return null;
            }

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                string url = "https://api.github.com/repos/" + repo + "/releases/latest";
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "TinyTaskPro/" + CurrentVersionText;
                req.Accept = "application/vnd.github+json";
                req.Timeout = timeoutMs;
                req.ReadWriteTimeout = timeoutMs;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    JavaScriptSerializer js = new JavaScriptSerializer();
                    GhRelease rel = js.Deserialize<GhRelease>(json);
                    if (rel == null || string.IsNullOrEmpty(rel.tag_name))
                    {
                        error = "Resposta inválida do GitHub.";
                        return null;
                    }

                    Version v;
                    if (!TryParseVersion(rel.tag_name, out v))
                    {
                        error = "Tag de versão inválida: " + rel.tag_name;
                        return null;
                    }

                    UpdateInfo info = new UpdateInfo();
                    info.Version = v;
                    info.Tag = rel.tag_name;
                    info.Name = rel.name;
                    info.Notes = rel.body == null ? "" : rel.body;
                    info.ReleaseUrl = rel.html_url;

                    if (rel.assets != null)
                    {
                        GhAsset best = null;
                        for (int i = 0; i < rel.assets.Length; i++)
                        {
                            GhAsset a = rel.assets[i];
                            if (a == null || string.IsNullOrEmpty(a.browser_download_url)) continue;
                            string name = (a.name ?? "").ToLowerInvariant();
                            if (name.EndsWith(".exe") && name.Contains("tinytaskpro")) { best = a; break; }
                            if (best == null && name.EndsWith(".exe")) best = a;
                        }
                        if (best == null && rel.assets != null)
                        {
                            for (int i = 0; i < rel.assets.Length; i++)
                            {
                                GhAsset a = rel.assets[i];
                                if (a == null || string.IsNullOrEmpty(a.browser_download_url)) continue;
                                if ((a.name ?? "").ToLowerInvariant().EndsWith(".zip")) { best = a; break; }
                            }
                        }
                        if (best != null)
                        {
                            info.AssetUrl = best.browser_download_url;
                            info.AssetName = best.name;
                        }
                    }

                    return info;
                }
            }
            catch (WebException ex)
            {
                HttpWebResponse r = ex.Response as HttpWebResponse;
                if (r != null && r.StatusCode == HttpStatusCode.NotFound)
                    error = "Nenhuma release encontrada. Verifique o repositório (e se ele é público).";
                else if (r != null && (int)r.StatusCode == 403)
                    error = "Limite de consultas do GitHub atingido. Tente novamente mais tarde.";
                else
                    error = ex.Message;
                return null;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }

        public static bool IsNewer(UpdateInfo info)
        {
            return info != null && info.Version > CurrentVersion;
        }

        private static bool TryParseVersion(string tag, out Version version)
        {
            version = null;
            if (string.IsNullOrEmpty(tag)) return false;
            string s = tag.Trim();
            if (s.StartsWith("v") || s.StartsWith("V")) s = s.Substring(1);
            int cut = s.IndexOfAny(new char[] { '-', '+' });
            if (cut > 0) s = s.Substring(0, cut);

            Version parsed;
            if (!Version.TryParse(s, out parsed)) return false;

            version = new Version(
                parsed.Major,
                parsed.Minor,
                Math.Max(0, parsed.Build),
                Math.Max(0, parsed.Revision));
            return true;
        }

        [Serializable]
#pragma warning disable 0649
        public sealed class GhRelease
        {
            public string tag_name;
            public string name;
            public string body;
            public string html_url;
            public GhAsset[] assets;
        }

        [Serializable]
        public sealed class GhAsset
        {
            public string name;
            public string browser_download_url;
        }
#pragma warning restore 0649
    }
}
