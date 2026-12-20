using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace TMS.Setup
{
    /// <summary>Les étapes d'installation / mise à jour / désinstallation (sans interface).</summary>
    public static class Setup
    {
        public const string Repo = "Snoxy008/TitansModStudio";
        public const string StudioAsset = "TitansModStudio.zip";
        public const string GameExe = "Titans Tamer.exe";
        public const string BepInExUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TitansModStudio";

        public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TitansModStudio");

        private static HttpClient http;
        private static HttpClient Http
        {
            get
            {
                if (http != null) return http;
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("TitansModStudio-Setup");
                return http;
            }
        }

        public static bool IsGameDir(string d) => !string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, GameExe));

        /// <summary>Cherche le jeu (dernier dossier connu, Steam, dossiers courants, dossier de l'installeur).</summary>
        public static string DetectGame()
        {
            var c = new List<string>();
            try { var f = Path.Combine(DataDir, "game.path"); if (File.Exists(f)) c.Add(File.ReadAllText(f).Trim()); } catch { }
            c.Add(AppDomain.CurrentDomain.BaseDirectory);
            c.Add(Environment.CurrentDirectory);
            try
            {
                var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (steam != null)
                {
                    c.Add(Path.Combine(steam, "steamapps", "common", "Titans Tamer"));
                    var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(vdf))
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                            c.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps", "common", "Titans Tamer"));
                }
            }
            catch { }
            var user = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            foreach (var r in new[] { user + "\\Games", user + "\\Downloads", user + "\\Desktop", user + "\\Videos", "C:\\Games", "D:\\Games", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) })
            {
                c.Add(Path.Combine(r, "Titans Tamer"));
                try { if (Directory.Exists(r)) foreach (var d in Directory.GetDirectories(r)) c.Add(d); } catch { }
            }
            return c.FirstOrDefault(IsGameDir);
        }

        public class Release { public string Version, ZipUrl, Notes; }

        /// <summary>Dernière release publiée sur GitHub.</summary>
        public static async Task<Release> Latest()
        {
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            var tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([^\"]+)\"").Groups[1].Value;
            var url = Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value).FirstOrDefault(u => u.EndsWith("/" + StudioAsset));
            if (url == null) throw new Exception("La dernière release ne contient pas " + StudioAsset + ".");
            return new Release { Version = tag, ZipUrl = url };
        }

        public static async Task Download(string url, string file, Action<int> percent)
        {
            using (var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead))
            {
                resp.EnsureSuccessStatusCode();
                var total = resp.Content.Headers.ContentLength ?? -1;
                using (var src = await resp.Content.ReadAsStreamAsync())
                using (var dst = File.Create(file))
                {
                    var buf = new byte[81920];
                    long done = 0; int n;
                    while ((n = await src.ReadAsync(buf, 0, buf.Length)) > 0)
                    {
                        await dst.WriteAsync(buf, 0, n);
                        done += n;
                        if (total > 0) percent?.Invoke((int)(done * 100 / total));
                    }
                }
            }
        }

        /// <summary>Installe BepInEx dans le jeu s'il manque.</summary>
        public static async Task EnsureBepInEx(string game, Action<string> log)
        {
            if (File.Exists(Path.Combine(game, "BepInEx", "core", "BepInEx.dll")) && File.Exists(Path.Combine(game, "winhttp.dll"))) { log("BepInEx est déjà installé."); return; }
            log("Téléchargement de BepInEx (chargeur de mods)…");
            var zip = Path.Combine(Path.GetTempPath(), "BepInEx_tms.zip");
            await Download(BepInExUrl, zip, null);
            log("Installation de BepInEx…");
            Extract(zip, null, game);
            File.Delete(zip);
        }

        /// <summary>Extrait un zip (ou un sous-dossier du zip) en écrasant.</summary>
        public static void Extract(string zip, string prefix, string dest)
        {
            var root = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
            var self = Path.GetFullPath(Process.GetCurrentProcess().MainModule.FileName);
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries)
                {
                    var name = e.FullName.Replace('\\', '/');
                    if (prefix != null) { if (!name.StartsWith(prefix + "/")) continue; name = name.Substring(prefix.Length + 1); }
                    if (name.Length == 0 || name.EndsWith("/")) continue;
                    var target = Path.GetFullPath(Path.Combine(dest, name));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue; // sécurité
                    if (string.Equals(target, self, StringComparison.OrdinalIgnoreCase)) continue; // on ne s'écrase pas soi-même
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    for (int i = 0; ; i++)
                    {
                        try { e.ExtractToFile(target, true); break; }
                        catch (IOException) when (i < 20) { System.Threading.Thread.Sleep(250); } // fichier encore utilisé
                    }
                }
        }

        public static bool GameRunning => Process.GetProcessesByName("Titans Tamer").Length > 0;

        public static string TmsDir(string game) => Path.Combine(game, "BepInEx", "TMS");
        public static string InstalledSetup(string game) => Path.Combine(TmsDir(game), "TitansModStudio-Setup.exe");

        /// <summary>Installe (ou met à jour) le gestionnaire de mods dans le dossier du jeu.</summary>
        public static void InstallPackage(string zip, string game, string version, Action<string> log)
        {
            if (GameRunning) throw new Exception("Ferme le jeu avant d'installer.");
            log("Installation dans le jeu…");
            Extract(zip, "runtime", Path.Combine(game, "BepInEx"));
            var tms = TmsDir(game);
            Directory.CreateDirectory(Path.Combine(tms, "mods"));
            File.WriteAllText(Path.Combine(tms, "version.txt"), version);
            try { File.Delete(Path.Combine(tms, "studio.path")); } catch { }
            // l'installeur reste dans le jeu : il sert à désinstaller
            var self = Process.GetCurrentProcess().MainModule.FileName;
            var copy = InstalledSetup(game);
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(copy), StringComparison.OrdinalIgnoreCase))
                try { File.Copy(self, copy, true); } catch { }
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(Path.Combine(DataDir, "game.path"), game);
        }

        public static void RegisterUninstall(string game, string version)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Titans Mod Studio (mods pour Titans Tamer)");
                k.SetValue("DisplayVersion", version);
                k.SetValue("Publisher", "Titans Mod Studio (open source)");
                k.SetValue("DisplayIcon", InstalledSetup(game));
                k.SetValue("InstallLocation", game);
                k.SetValue("UninstallString", "\"" + InstalledSetup(game) + "\" --uninstall");
                k.SetValue("URLInfoAbout", "https://github.com/" + Repo);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        /// <summary>Retire les plugins du gestionnaire de mods. BepInEx et les mods installés restent.</summary>
        public static void Uninstall(string game, Action<string> log)
        {
            if (IsGameDir(game))
            {
                if (GameRunning) throw new Exception("Ferme le jeu avant de désinstaller.");
                log("Retrait des plugins du jeu…");
                foreach (var f in new[] { @"BepInEx\plugins\ModManager.dll", @"BepInEx\plugins\CustomContent.dll", @"BepInEx\patchers\ModManager.Patcher.dll", @"BepInEx\TMS\version.txt" })
                    try { var p = Path.Combine(game, f); if (File.Exists(p)) File.Delete(p); } catch { }
            }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            var setup = InstalledSetup(game);
            if (File.Exists(setup))
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 3 127.0.0.1 >nul & del /f /q \"{setup}\"") { CreateNoWindow = true, UseShellExecute = false });
        }

        /// <summary>Lance le jeu sans variables DOORSTOP_* héritées (sinon BepInEx ne se charge pas).</summary>
        public static void LaunchGame(string game)
        {
            var psi = new ProcessStartInfo(Path.Combine(game, GameExe)) { WorkingDirectory = game, UseShellExecute = false };
            foreach (var k in psi.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("DOORSTOP", StringComparison.OrdinalIgnoreCase)).ToList())
                psi.EnvironmentVariables.Remove(k);
            Process.Start(psi);
        }

        /// <summary>Retire l'ancienne application Titans Mod Studio (versions 2.x) : dossier et raccourcis.</summary>
        public static void RemoveOldStudio(string dir, Action<string> log)
        {
            log("Retrait de l'ancienne application Titans Mod Studio…");
            foreach (var p in Process.GetProcessesByName("TitansModStudio")) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
            foreach (var lnk in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Titans Mod Studio.lnk"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Titans Mod Studio.lnk") })
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
            var old = string.IsNullOrEmpty(dir) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TitansModStudio") : dir;
            if (Directory.Exists(old) && File.Exists(Path.Combine(old, "TitansModStudio.exe")))
                try { Directory.Delete(old, true); } catch { /* fichiers encore ouverts : retirés au prochain passage */ }
        }

        public static void WaitForExit(int pid)
        {
            try { var p = Process.GetProcessById(pid); p.WaitForExit(30000); } catch { }
            System.Threading.Thread.Sleep(400);
        }
    }
}
