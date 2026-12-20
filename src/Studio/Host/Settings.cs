using System;
using System.IO;
using Newtonsoft.Json;

namespace TMS.Studio
{
    /// <summary>Réglages du Studio (%APPDATA%\TitansModStudio\settings.json).</summary>
    public class Settings
    {
        public const string Repo = "Snoxy008/TitansModStudio";

        public string GamePath = "";          // dossier contenant "Titans Tamer.exe"
        public string ProjectsPath = "";      // dossier des projets
        public string Author = "";            // pseudo par défaut des nouveaux mods
        public string LibraryUrl = $"https://github.com/{Repo}/releases/download/library/index.json";
        public bool CheckUpdates = true;
        public bool ReduceMotion = false;
        public string Accent = "#e05ad6";
        public string LastProject = "";

        private static string FilePath => Path.Combine(Util.DataRoot, "settings.json");
        private static Settings current;

        public static Settings Current
        {
            get
            {
                if (current != null) return current;
                try { current = File.Exists(FilePath) ? JsonConvert.DeserializeObject<Settings>(File.ReadAllText(FilePath)) : null; }
                catch { current = null; }
                current = current ?? new Settings();
                if (string.IsNullOrEmpty(current.ProjectsPath))
                    current.ProjectsPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Titans Mod Studio", "Projets");
                if (string.IsNullOrEmpty(current.GamePath) || !Game.IsGameDir(current.GamePath))
                    current.GamePath = Game.Detect() ?? "";
                return current;
            }
        }

        public void Save() => Util.WriteAllText(FilePath, JsonConvert.SerializeObject(this, Formatting.Indented));
    }
}
