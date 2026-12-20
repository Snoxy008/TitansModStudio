using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using BepInEx;

namespace ModManager
{
    /// <summary>Version installée, téléchargements GitHub, mise à jour du gestionnaire de mods.</summary>
    internal static class Tms
    {
        /// <summary>Dépôt GitHub du projet (releases = versions, release « library » = bibliothèque).</summary>
        public const string Repo = "Snoxy008/TitansModStudio";
        public const string ReleaseAsset = "TitansModStudio.zip";

        public static string Root => Path.Combine(Paths.BepInExRootPath, "TMS");
        public static string PackagesRoot => Path.Combine(Root, "mods");
        public static string VersionFile => Path.Combine(Root, "version.txt");

        /// <summary>Version installée (écrite par l'installeur). "dev" si inconnue.</summary>
        public static string InstalledVersion
        {
            get
            {
                try { return File.Exists(VersionFile) ? File.ReadAllText(VersionFile).Trim() : "dev"; }
                catch { return "dev"; }
            }
        }

        public static volatile string LatestVersion;
        public static volatile bool UpdateAvailable;
        public static volatile string UpdateState;   // null | texte de progression | "Erreur : …"
        private static string latestZipUrl;

        // ------------------------------------------------------------------ réseau

        private static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "TitansModStudio-Game";
            req.Timeout = 20000;
            req.ReadWriteTimeout = 60000;
            req.AllowAutoRedirect = true;
            return req;
        }

        public static string DownloadString(string url)
        {
            using (var resp = Request(url).GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                return sr.ReadToEnd();
        }

        public static byte[] DownloadBytes(string url)
        {
            using (var resp = Request(url).GetResponse())
            using (var s = resp.GetResponseStream())
            using (var ms = new MemoryStream())
            {
                s.CopyTo(ms);
                return ms.ToArray();
            }
        }

        // ------------------------------------------------------------------ mises à jour

        /// <summary>Vérifie la dernière version sur GitHub, dans un thread à part (sans toucher à Unity).</summary>
        public static void CheckForUpdatesAsync()
        {
            new Thread(() =>
            {
                try
                {
                    var json = DownloadString($"https://api.github.com/repos/{Repo}/releases/latest");
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([^\"]+)\"");
                    if (!m.Success) return;
                    LatestVersion = m.Groups[1].Value;
                    var asset = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+/" + Regex.Escape(ReleaseAsset) + ")\"");
                    latestZipUrl = asset.Success ? asset.Groups[1].Value : null;
                    UpdateAvailable = latestZipUrl != null && IsNewer(LatestVersion, InstalledVersion);
                    if (UpdateAvailable) Plugin.Log.LogInfo($"Mise à jour disponible : {LatestVersion} (installé : {InstalledVersion}).");
                }
                catch (Exception e) { Plugin.Log.LogDebug("Vérification des mises à jour impossible : " + e.Message); }
            }) { IsBackground = true, Name = "TMS update check" }.Start();
        }

        /// <summary>
        /// Télécharge la nouvelle version, puis redémarre le jeu : un petit script remplace les fichiers
        /// une fois le jeu fermé (un plugin chargé ne peut pas se remplacer lui-même).
        /// </summary>
        public static void InstallUpdateAsync()
        {
            if (UpdateState != null && !UpdateState.StartsWith("Erreur")) return;
            UpdateState = "Téléchargement de la version " + LatestVersion + "…";
            new Thread(() =>
            {
                try
                {
                    var bytes = DownloadBytes(latestZipUrl);
                    UpdateState = "Préparation…";
                    var stage = Path.Combine(Root, "update");
                    if (Directory.Exists(stage)) Directory.Delete(stage, true);
                    Directory.CreateDirectory(stage);
                    var zip = Path.Combine(stage, "update.zip");
                    File.WriteAllBytes(zip, bytes);
                    Library.SafeExtract(zip, Path.Combine(stage, "x"));
                    File.Delete(zip);
                    if (!Directory.Exists(Path.Combine(stage, "x", "runtime"))) throw new Exception("paquet de mise à jour invalide");
                    UpdateState = "Redémarrage du jeu…";
                    RestartReady = true;
                }
                catch (Exception e)
                {
                    UpdateState = "Erreur : " + e.Message;
                    Plugin.Log.LogError("Mise à jour : " + e);
                }
            }) { IsBackground = true, Name = "TMS update" }.Start();
        }

        public static volatile bool RestartReady;

        /// <summary>Sur le thread principal : lance le script de remplacement et quitte le jeu.</summary>
        public static void ApplyUpdateAndRestart()
        {
            RestartReady = false;
            var bat = WriteApplyScript();
            if (Environment.GetEnvironmentVariable("TMS_NO_RESTART") == "1") { Plugin.Log.LogInfo("Mise à jour prête (test, pas de redémarrage) : " + bat); return; }
            Process.Start(CleanStart("cmd.exe", "/c \"" + bat + "\""));
            UnityEngine.Application.Quit();
        }

        /// <summary>
        /// Lance un programme sans les variables DOORSTOP_* héritées du jeu. Sinon le jeu relancé
        /// croit BepInEx déjà chargé et démarre SANS mods (ni bouton MODS).
        /// </summary>
        public static ProcessStartInfo CleanStart(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args) { WorkingDirectory = Paths.GameRootPath, CreateNoWindow = true, UseShellExecute = false };
            foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("DOORSTOP", StringComparison.OrdinalIgnoreCase)).ToList())
                psi.EnvironmentVariables.Remove(k);
            return psi;
        }

        /// <summary>Écrit le script qui remplace les fichiers une fois le jeu fermé, puis relance le jeu.</summary>
        public static string WriteApplyScript()
        {
            var x = Path.Combine(Root, "update", "x");
            var bat = Path.Combine(Root, "update", "appliquer.cmd");
            var exe = Paths.ExecutablePath;
            File.WriteAllText(bat,
                "@echo off\r\n" +
                "ping -n 4 127.0.0.1 >nul\r\n" +
                $"xcopy /e /y /q \"{Path.Combine(x, "runtime")}\\*\" \"{Paths.BepInExRootPath}\\\" >nul\r\n" +
                $"if exist \"{Path.Combine(x, "version.txt")}\" copy /y \"{Path.Combine(x, "version.txt")}\" \"{VersionFile}\" >nul\r\n" +
                $"if exist \"{Path.Combine(x, "TitansModStudio-Setup.exe")}\" copy /y \"{Path.Combine(x, "TitansModStudio-Setup.exe")}\" \"{Path.Combine(Root, "TitansModStudio-Setup.exe")}\" >nul\r\n" +
                $"start \"\" \"{exe}\"\r\n" +
                $"rmdir /s /q \"{x}\"\r\n", Encoding.Default);
            return bat;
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

        /// <summary>Lit un champ texte simple d'un mod.json (sans dépendre de Unity).</summary>
        public static string JsonField(string json, string field)
        {
            var m = Regex.Match(json ?? "", "\"" + field + "\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            return m.Success ? Regex.Unescape(m.Groups[1].Value) : null;
        }
    }
}
