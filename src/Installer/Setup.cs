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

        public static string DefaultInstallDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "TitansModStudio");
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

        /// <summary>Installe (ou met à jour) depuis le paquet de release.</summary>
        public static void InstallPackage(string zip, string installDir, string game, string version, Action<string> log)
        {
            log("Installation de Titans Mod Studio…");
            Directory.CreateDirectory(installDir);
            Extract(zip, "studio", installDir);
            Extract(zip, "runtime", Path.Combine(installDir, "runtime")); // gardé pour « Réparer »

            if (IsGameDir(game))
            {
                if (GameRunning) log("⚠ Le jeu est lancé : ses plugins seront mis à jour au prochain démarrage du Studio (Paramètres › Réparer).");
                else
                {
                    log("Mise à jour des plugins dans le jeu…");
                    Extract(zip, "runtime", Path.Combine(game, "BepInEx"));
                    var tms = Path.Combine(game, "BepInEx", "TMS");
                    Directory.CreateDirectory(Path.Combine(tms, "mods"));
                    File.WriteAllText(Path.Combine(tms, "version.txt"), version);
                    File.WriteAllText(Path.Combine(tms, "studio.path"), Path.Combine(installDir, "TitansModStudio.exe"));
                }
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(Path.Combine(DataDir, "game.path"), game);
            }

            // l'installeur reste à côté du Studio : il sert aux mises à jour et à la désinstallation
            var self = Process.GetCurrentProcess().MainModule.FileName;
            var copy = Path.Combine(installDir, "TitansModStudio-Setup.exe");
            if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(copy), StringComparison.OrdinalIgnoreCase))
                try { File.Copy(self, copy, true); } catch { }
        }

        public static void CreateShortcuts(string installDir, bool desktop)
        {
            var exe = Path.Combine(installDir, "TitansModStudio.exe");
            var menu = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Titans Mod Studio.lnk");
            Shortcut(menu, exe, installDir);
            if (desktop) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Titans Mod Studio.lnk"), exe, installDir);
        }

        private static void Shortcut(string lnk, string target, string workDir)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            dynamic shell = Activator.CreateInstance(t);
            var s = shell.CreateShortcut(lnk);
            s.TargetPath = target;
            s.WorkingDirectory = workDir;
            s.IconLocation = target + ",0";
            s.Description = "Créer et installer des mods pour Titans Tamer";
            s.Save();
        }

        public static void RegisterUninstall(string installDir, string version)
        {
            using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
            {
                k.SetValue("DisplayName", "Titans Mod Studio");
                k.SetValue("DisplayVersion", version);
                k.SetValue("Publisher", "Titans Mod Studio (open source)");
                k.SetValue("DisplayIcon", Path.Combine(installDir, "TitansModStudio.exe"));
                k.SetValue("InstallLocation", installDir);
                k.SetValue("UninstallString", "\"" + Path.Combine(installDir, "TitansModStudio-Setup.exe") + "\" --uninstall");
                k.SetValue("URLInfoAbout", "https://github.com/" + Repo);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                try { k.SetValue("EstimatedSize", (int)(Directory.GetFiles(installDir, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length) / 1024), RegistryValueKind.DWord); } catch { }
            }
        }

        /// <summary>Retire le Studio, ses raccourcis et ses plugins du jeu. Les mods installés et BepInEx restent.</summary>
        public static void Uninstall(string installDir, string game, Action<string> log)
        {
            foreach (var p in Process.GetProcessesByName("TitansModStudio")) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
            foreach (var lnk in new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Titans Mod Studio.lnk"), Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Titans Mod Studio.lnk") })
                try { if (File.Exists(lnk)) File.Delete(lnk); } catch { }
            if (IsGameDir(game) && !GameRunning)
            {
                log("Retrait des plugins Titans Mod Studio du jeu…");
                foreach (var f in new[] { @"BepInEx\plugins\ModManager.dll", @"BepInEx\plugins\CustomContent.dll", @"BepInEx\patchers\ModManager.Patcher.dll", @"BepInEx\TMS\version.txt", @"BepInEx\TMS\studio.path" })
                    try { var p = Path.Combine(game, f); if (File.Exists(p)) File.Delete(p); } catch { }
            }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            // le dossier contient l'exe en cours : suppression différée
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping -n 3 127.0.0.1 >nul & rmdir /s /q \"{installDir}\"") { CreateNoWindow = true, UseShellExecute = false });
        }

        public static void WaitForExit(int pid)
        {
            try { var p = Process.GetProcessById(pid); p.WaitForExit(30000); } catch { }
            System.Threading.Thread.Sleep(400);
        }
    }
}
