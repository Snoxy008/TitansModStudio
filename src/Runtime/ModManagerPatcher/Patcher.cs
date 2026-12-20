using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Logging;
using Mono.Cecil;

namespace ModManagerPatcher
{
    /// <summary>
    /// Patcher BepInEx : s'exécute au démarrage du jeu, AVANT le chargement des mods.
    /// Il range les mods selon la liste BepInEx\config\ModManager.disabled.txt :
    ///   - mod désactivé  -> déplacé dans BepInEx\disabled-plugins (donc pas chargé)
    ///   - mod réactivé   -> remis dans BepInEx\plugins
    /// La liste est écrite par le gestionnaire de mods (bouton MODS en jeu).
    /// </summary>
    public static class Patcher
    {
        // Ce patcher ne modifie aucune DLL du jeu.
        public static IEnumerable<string> TargetDLLs { get; } = new string[0];

        public static void Patch(AssemblyDefinition assembly) { }

        public static void Initialize()
        {
            var log = Logger.CreateLogSource("ModManager.Patcher");
            try
            {
                string plugins = Paths.PluginPath;
                string disabledDir = Path.Combine(Paths.BepInExRootPath, "disabled-plugins");
                string listFile = Path.Combine(Paths.ConfigPath, "ModManager.disabled.txt");

                var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (File.Exists(listFile))
                {
                    foreach (var line in File.ReadAllLines(listFile))
                    {
                        var rel = line.Trim();
                        if (rel.Length > 0 && !rel.StartsWith("#")) disabled.Add(Normalize(rel));
                    }
                }

                // Paquets Titans Mod Studio désactivés (fichier .disabled) : leur code compilé
                // (plugins\TMS\<id>.dll) est rangé comme un mod désactivé.
                string pkgRoot = Path.Combine(Paths.BepInExRootPath, "TMS", "mods");
                if (Directory.Exists(pkgRoot))
                    foreach (var dir in Directory.GetDirectories(pkgRoot))
                        if (File.Exists(Path.Combine(dir, ".disabled")))
                            disabled.Add(Normalize("TMS\\" + Path.GetFileName(dir) + ".dll"));

                int moved = 0;

                // Désactiver : plugins -> disabled-plugins
                foreach (var rel in disabled)
                {
                    string src = Path.Combine(plugins, rel);
                    if (File.Exists(src) && Move(src, Path.Combine(disabledDir, rel), log)) moved++;
                }

                // Réactiver : disabled-plugins -> plugins
                if (Directory.Exists(disabledDir))
                {
                    foreach (var file in Directory.GetFiles(disabledDir, "*.dll", SearchOption.AllDirectories))
                    {
                        string rel = Normalize(file.Substring(disabledDir.Length).TrimStart('\\', '/'));
                        if (!disabled.Contains(rel) && Move(file, Path.Combine(plugins, rel), log)) moved++;
                    }
                }

                log.LogInfo(moved == 0
                    ? $"Aucun changement ({disabled.Count} mod(s) désactivé(s))."
                    : $"{moved} mod(s) rangé(s). {disabled.Count} mod(s) désactivé(s).");
            }
            catch (Exception e)
            {
                log.LogError("Erreur du gestionnaire de mods : " + e);
            }
        }

        private static string Normalize(string rel) => rel.Replace('/', '\\');

        private static bool Move(string src, string dest, ManualLogSource log)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(src, dest);
                log.LogInfo($"{Path.GetFileName(src)} -> {Path.GetDirectoryName(dest)}");
                return true;
            }
            catch (Exception e)
            {
                log.LogWarning($"Impossible de déplacer {src} : {e.Message}");
                return false;
            }
        }
    }
}
