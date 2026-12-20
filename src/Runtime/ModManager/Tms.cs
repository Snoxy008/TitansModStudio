using System;
using System.IO;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using BepInEx;

namespace ModManager
{
    /// <summary>Liens avec Titans Mod Studio : version installée, mises à jour, paquets.</summary>
    internal static class Tms
    {
        /// <summary>Dépôt GitHub du projet (releases = versions de Titans Mod Studio).</summary>
        public const string Repo = "Snoxy008/TitansModStudio";

        public static string Root => Path.Combine(Paths.BepInExRootPath, "TMS");
        public static string PackagesRoot => Path.Combine(Root, "mods");
        public static string VersionFile => Path.Combine(Root, "version.txt");

        /// <summary>Version installée (écrite par l'installeur / le Studio). "dev" si inconnue.</summary>
        public static string InstalledVersion
        {
            get
            {
                try { return File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "dev"; }
                catch { return "dev"; }
            }
        }

        public static volatile string LatestVersion;   // null tant que pas vérifié
        public static volatile bool UpdateAvailable;

        /// <summary>Vérifie la dernière version sur GitHub, dans un thread à part (sans toucher à Unity).</summary>
        public static void CheckForUpdatesAsync()
        {
            var t = new Thread(() =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    var req = (HttpWebRequest)WebRequest.Create($"https://api.github.com/repos/{Repo}/releases/latest");
                    req.UserAgent = "TitansModStudio-Game";
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 8000;
                    using (var resp = req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream()))
                    {
                        var m = Regex.Match(sr.ReadToEnd(), "\"tag_name\"\\s*:\\s*\"v?([^\"]+)\"");
                        if (!m.Success) return;
                        LatestVersion = m.Groups[1].Value;
                        UpdateAvailable = IsNewer(LatestVersion, InstalledVersion);
                        if (UpdateAvailable) Plugin.Log.LogInfo($"Titans Mod Studio {LatestVersion} est disponible (installé : {InstalledVersion}).");
                    }
                }
                catch (Exception e) { Plugin.Log.LogDebug("Vérification des mises à jour impossible : " + e.Message); }
            }) { IsBackground = true, Name = "TMS update check" };
            t.Start();
        }

        public static bool IsNewer(string a, string b)
        {
            if (b == "dev") return false; // build de développement : on ne dérange pas
            Version va, vb;
            return Version.TryParse(Clean(a), out va) && Version.TryParse(Clean(b), out vb) && va > vb;
        }

        private static string Clean(string v)
        {
            v = (v ?? "").TrimStart('v');
            int i = v.IndexOfAny(new[] { '-', '+' });
            return i > 0 ? v.Substring(0, i) : v;
        }

        /// <summary>Ouvre Titans Mod Studio s'il est installé (chemin écrit par l'installeur).</summary>
        public static bool OpenStudio()
        {
            try
            {
                var f = Path.Combine(Root, "studio.path");
                if (!File.Exists(f)) return false;
                var exe = File.ReadAllText(f).Trim();
                if (!File.Exists(exe)) return false;
                System.Diagnostics.Process.Start(exe);
                return true;
            }
            catch (Exception e) { Plugin.Log.LogError("Ouverture du Studio : " + e.Message); return false; }
        }

        /// <summary>Lit un champ texte simple d'un mod.json (sans dépendre de Unity).</summary>
        public static string JsonField(string json, string field)
        {
            var m = Regex.Match(json ?? "", "\"" + field + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }
    }
}
