using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace TMS.Studio
{
    /// <summary>Le jeu installé : détection, état de BepInEx et du runtime, lancement, export des modèles.</summary>
    public static class Game
    {
        public const string ExeName = "Titans Tamer.exe";
        public static readonly string[] BaseCharacters = { "Jinx", "Raven", "Starfire" };

        public static string Dir => Settings.Current.GamePath;
        public static string BepInEx => Path.Combine(Dir, "BepInEx");
        public static string TmsRoot => Path.Combine(BepInEx, "TMS");
        public static string PackagesRoot => Path.Combine(TmsRoot, "mods");
        public static string ExportRoot => Path.Combine(TmsRoot, "export");
        public static string PluginsDir => Path.Combine(BepInEx, "plugins");
        public static string CompiledDir => Path.Combine(PluginsDir, "TMS");
        public static string ManagedDir => Path.Combine(Dir, "Titans Tamer_Data", "Managed");

        public static bool IsGameDir(string dir) => !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, ExeName));
        public static bool Found => IsGameDir(Dir);

        /// <summary>Cherche le jeu : fichier laissé par l'installeur, Steam, dossiers courants.</summary>
        public static string Detect()
        {
            var candidates = new List<string>();
            try
            {
                var hint = Path.Combine(Util.DataRoot, "game.path");
                if (File.Exists(hint)) candidates.Add(File.ReadAllText(hint).Trim());
            }
            catch { }
            // dossier du Studio en mode développement (dépôt cloné dans le dossier du jeu)
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
            for (int i = 0; i < 7 && d != null; i++, d = d.Parent) candidates.Add(d.FullName);
            // Steam
            try
            {
                var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (steam != null)
                {
                    candidates.Add(Path.Combine(steam, "steamapps", "common", "Titans Tamer"));
                    var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
                    if (File.Exists(vdf))
                        foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\""))
                            candidates.Add(Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps", "common", "Titans Tamer"));
                }
            }
            catch { }
            foreach (var root in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + "\\Games", "C:\\Games", "D:\\Games" })
                candidates.Add(Path.Combine(root, "Titans Tamer"));
            return candidates.FirstOrDefault(IsGameDir);
        }

        public static bool IsRunning => Process.GetProcessesByName("Titans Tamer").Length > 0;

        private static string FileVer(string path)
        {
            try { return File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).FileVersion : null; } catch { return null; }
        }

        public static object Status()
        {
            if (!Found) return new { found = false };
            var exports = BaseCharacters.ToDictionary(c => c, c => File.Exists(Path.Combine(ExportRoot, "Titans" + c, "meta.json")));
            string tmsVersion = null;
            try { tmsVersion = File.Exists(Path.Combine(TmsRoot, "version.txt")) ? File.ReadAllText(Path.Combine(TmsRoot, "version.txt")).Trim() : null; } catch { }
            return new
            {
                found = true,
                path = Dir,
                running = IsRunning,
                bepinex = FileVer(Path.Combine(BepInEx, "core", "BepInEx.dll")),
                bepinexLoader = File.Exists(Path.Combine(Dir, "winhttp.dll")),
                runtime = new
                {
                    modManager = File.Exists(Path.Combine(PluginsDir, "ModManager.dll")),
                    content = File.Exists(Path.Combine(PluginsDir, "CustomContent.dll")),
                    patcher = File.Exists(Path.Combine(BepInEx, "patchers", "ModManager.Patcher.dll")),
                },
                tmsVersion,
                exports,
                exportReady = exports.Values.All(v => v),
                logFile = File.Exists(Path.Combine(BepInEx, "LogOutput.log")) ? Path.Combine(BepInEx, "LogOutput.log") : null,
            };
        }

        public static void Launch()
        {
            if (!Found) throw new TmsException("Jeu introuvable : choisis son dossier dans Paramètres.");
            Process.Start(new ProcessStartInfo(Path.Combine(Dir, ExeName)) { WorkingDirectory = Dir, UseShellExecute = true });
        }

        /// <summary>Exporte les sprites et positions des persos (le jeu tourne en arrière-plan, sans fenêtre ni son).</summary>
        public static async Task<object> ExportModels(Action<string> progress)
        {
            if (!Found) throw new TmsException("Jeu introuvable.");
            if (IsRunning) throw new TmsException("Ferme le jeu avant de préparer les modèles.");
            if (!File.Exists(Path.Combine(PluginsDir, "CustomContent.dll")) && !File.Exists(Path.Combine(BepInEx, "disabled-plugins", "CustomContent.dll")))
                throw new TmsException("Le runtime Titans Mod Studio n'est pas installé dans le jeu (Paramètres › Réparer l'installation).");
            progress?.Invoke("Le jeu démarre en arrière-plan…");
            var psi = new ProcessStartInfo(Path.Combine(Dir, ExeName), "-batchmode --cc-export-all") { WorkingDirectory = Dir, UseShellExecute = false, CreateNoWindow = true };
            var started = DateTime.Now;
            using (var p = Process.Start(psi))
            {
                while (!p.HasExited)
                {
                    await Task.Delay(1000);
                    int n = Directory.Exists(ExportRoot) ? Directory.GetDirectories(ExportRoot).Count(x => File.GetLastWriteTime(Path.Combine(x, "meta.json")) > started) : 0;
                    progress?.Invoke($"Export en cours… {n} scène(s) sur 4 ({(int)(DateTime.Now - started).TotalSeconds} s)");
                    if ((DateTime.Now - started).TotalMinutes > 4) { try { p.Kill(); } catch { } throw new TmsException("L'export a pris trop de temps. Regarde BepInEx\\LogOutput.log."); }
                }
            }
            return Status();
        }

        /// <summary>Installe / répare BepInEx et les plugins de Titans Mod Studio dans le jeu.</summary>
        public static async Task Repair(Action<string> progress)
        {
            if (!Found) throw new TmsException("Jeu introuvable.");
            if (IsRunning) throw new TmsException("Ferme le jeu d'abord.");
            if (!File.Exists(Path.Combine(BepInEx, "core", "BepInEx.dll")) || !File.Exists(Path.Combine(Dir, "winhttp.dll")))
            {
                progress?.Invoke("Téléchargement de BepInEx…");
                var zip = Path.Combine(Path.GetTempPath(), "BepInEx_win_x64.zip");
                var bytes = await Util.Http.GetByteArrayAsync(BepInExUrl);
                File.WriteAllBytes(zip, bytes);
                progress?.Invoke("Installation de BepInEx…");
                ExtractOver(zip, Dir);
                File.Delete(zip);
            }
            var runtime = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
            if (!Directory.Exists(runtime)) throw new TmsException("Fichiers du runtime absents du Studio : réinstalle Titans Mod Studio.");
            progress?.Invoke("Copie des plugins…");
            Util.CopyDirectory(runtime, BepInEx);
            Directory.CreateDirectory(PackagesRoot);
            Util.WriteAllText(Path.Combine(TmsRoot, "version.txt"), Util.AppVersion);
            Util.WriteAllText(Path.Combine(TmsRoot, "studio.path"), System.Reflection.Assembly.GetExecutingAssembly().Location);
        }

        public const string BepInExUrl = "https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip";

        public static void ExtractOver(string zip, string dest)
        {
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    var target = Util.Inside(dest, e.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    e.ExtractToFile(target, true);
                }
        }

        /// <summary>Sprites, positions et onglets d'un perso de base (lus dans l'export).</summary>
        public static bool HasExport(string baseChar) => File.Exists(Path.Combine(ExportRoot, "Titans" + baseChar, "meta.json"));
    }
}
