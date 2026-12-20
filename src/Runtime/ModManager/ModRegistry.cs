using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using Mono.Cecil;

namespace ModManager
{
    internal enum ModState
    {
        Active,          // chargé et actif
        DisabledNow,     // chargé, mais coupé pendant cette session (complètement retiré au prochain lancement)
        Disabled,        // pas chargé, désactivé
        PendingEnable,   // activé, sera chargé au prochain lancement
    }

    internal class ModEntry
    {
        public string RelPath;            // chemin relatif au dossier plugins, ex: "TitansTweaks.dll"
        public string Name = "?";
        public string Version = "?";
        public string Guid = "";
        public readonly List<PluginInfo> Loaded = new List<PluginInfo>();
        public bool IsSelf;
        public bool WantEnabled = true;
        public bool LiveDisabled;

        // Paquet Titans Mod Studio (BepInEx\TMS\mods\<id>) : contenu + code compilé
        public bool IsPackage;
        public string PackageDir;
        public bool PackageStartEnabled;
        public string Author = "";
        public string Description = "";

        public bool IsLoaded => Loaded.Count > 0;

        public ModState State
        {
            get
            {
                if (IsPackage)
                    return WantEnabled ? (PackageStartEnabled ? ModState.Active : ModState.PendingEnable)
                                       : (PackageStartEnabled ? ModState.DisabledNow : ModState.Disabled);
                if (IsLoaded) return WantEnabled && !LiveDisabled ? ModState.Active : ModState.DisabledNow;
                return WantEnabled ? ModState.PendingEnable : ModState.Disabled;
            }
        }

        public Assembly Assembly => Loaded.Count > 0 && Loaded[0].Instance != null ? Loaded[0].Instance.GetType().Assembly : null;
    }

    /// <summary>Liste des mods installés + activation/désactivation.</summary>
    internal static class ModRegistry
    {
        public static string PluginsDir => Paths.PluginPath;
        public static string DisabledDir => Path.Combine(Paths.BepInExRootPath, "disabled-plugins");
        public static string ListFile => Path.Combine(Paths.ConfigPath, "ModManager.disabled.txt");

        public static List<ModEntry> Mods = new List<ModEntry>();
        private static HashSet<string> disabledSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static bool NeedsRestart => Mods.Any(m => m.State == ModState.PendingEnable || m.IsPackage && m.State == ModState.DisabledNow);

        // état des paquets au lancement du jeu (le contenu est chargé une seule fois)
        private static Dictionary<string, bool> packageStart;

        public static void Refresh()
        {
            var liveDisabled = new HashSet<string>(Mods.Where(m => m.LiveDisabled).Select(m => m.RelPath), StringComparer.OrdinalIgnoreCase);
            disabledSet = ReadList();
            var byPath = new Dictionary<string, ModEntry>(StringComparer.OrdinalIgnoreCase);

            // 1) Mods chargés par BepInEx
            foreach (var info in Chainloader.PluginInfos.Values)
            {
                if (string.IsNullOrEmpty(info.Location)) continue;
                string rel = Relative(PluginsDir, info.Location);
                if (!byPath.TryGetValue(rel, out var e))
                {
                    e = new ModEntry { RelPath = rel, Name = info.Metadata.Name, Version = info.Metadata.Version.ToString(), Guid = info.Metadata.GUID };
                    byPath[rel] = e;
                }
                e.Loaded.Add(info);
                if (info.Metadata.GUID == Plugin.Guid) e.IsSelf = true;
            }

            // 2) DLL présentes dans plugins mais pas chargées (activées depuis le lancement)
            AddFiles(PluginsDir, byPath);
            // 3) Mods désactivés
            AddFiles(DisabledDir, byPath);

            // Le code compilé des paquets (plugins\TMS\<id>.dll) est montré avec son paquet
            foreach (var k in byPath.Keys.Where(k => k.StartsWith("TMS\\", StringComparison.OrdinalIgnoreCase)).ToList())
                byPath.Remove(k);

            foreach (var e in byPath.Values)
            {
                e.WantEnabled = e.IsSelf || !disabledSet.Contains(e.RelPath);
                e.LiveDisabled = e.IsLoaded && liveDisabled.Contains(e.RelPath);
            }

            // 4) Paquets Titans Mod Studio
            bool first = packageStart == null;
            if (first) packageStart = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
            if (Directory.Exists(Tms.PackagesRoot))
                foreach (var dir in Directory.GetDirectories(Tms.PackagesRoot))
                {
                    string id = Path.GetFileName(dir);
                    string json = File.Exists(Path.Combine(dir, "mod.json")) ? File.ReadAllText(Path.Combine(dir, "mod.json")) : "";
                    bool on = !File.Exists(Path.Combine(dir, ".disabled"));
                    if (!packageStart.ContainsKey(id)) packageStart[id] = first ? on : false;
                    var e = new ModEntry
                    {
                        RelPath = "pkg:" + id, IsPackage = true, PackageDir = dir, Guid = id,
                        Name = Tms.JsonField(json, "name") ?? id, Version = Tms.JsonField(json, "version") ?? "?",
                        Author = Tms.JsonField(json, "author") ?? "", Description = Tms.JsonField(json, "description") ?? "",
                        WantEnabled = on, PackageStartEnabled = packageStart[id],
                    };
                    // le plugin compilé du paquet (pour afficher ses réglages)
                    foreach (var info in Chainloader.PluginInfos.Values)
                        if (!string.IsNullOrEmpty(info.Location) && Path.GetFileNameWithoutExtension(info.Location).Equals(id, StringComparison.OrdinalIgnoreCase))
                            e.Loaded.Add(info);
                    byPath[e.RelPath] = e;
                }

            Mods = byPath.Values
                .OrderByDescending(m => m.IsSelf)
                .ThenBy(m => m.IsPackage)
                .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static void AddFiles(string dir, Dictionary<string, ModEntry> byPath)
        {
            if (!Directory.Exists(dir)) return;
            foreach (var file in Directory.GetFiles(dir, "*.dll", SearchOption.AllDirectories))
            {
                string rel = Relative(dir, file);
                if (byPath.ContainsKey(rel)) continue;
                if (!ReadMetadata(file, out var name, out var version, out var guid)) continue; // pas un mod BepInEx
                byPath[rel] = new ModEntry { RelPath = rel, Name = name, Version = version, Guid = guid };
            }
        }

        /// <summary>Lit [BepInPlugin(...)] dans une DLL sans la charger.</summary>
        private static bool ReadMetadata(string file, out string name, out string version, out string guid)
        {
            name = Path.GetFileNameWithoutExtension(file); version = "?"; guid = "";
            try
            {
                using (var asm = AssemblyDefinition.ReadAssembly(file))
                {
                    foreach (var type in asm.MainModule.Types)
                        foreach (var attr in type.CustomAttributes)
                        {
                            if (attr.AttributeType.FullName != "BepInEx.BepInPlugin" || attr.ConstructorArguments.Count < 3) continue;
                            guid = attr.ConstructorArguments[0].Value as string ?? "";
                            name = attr.ConstructorArguments[1].Value as string ?? name;
                            version = attr.ConstructorArguments[2].Value as string ?? "?";
                            return true;
                        }
                }
            }
            catch (Exception e)
            {
                Plugin.Log.LogDebug("Lecture impossible de " + file + " : " + e.Message);
            }
            return false;
        }

        public static void SetEnabled(ModEntry m, bool enabled)
        {
            if (m.IsSelf) return;
            if (m.IsPackage)
            {
                m.WantEnabled = enabled;
                var flag = Path.Combine(m.PackageDir, ".disabled");
                try { if (enabled) File.Delete(flag); else File.WriteAllText(flag, "Désactivé depuis le jeu (bouton MODS)."); }
                catch (Exception e) { Plugin.Log.LogError("Paquet " + m.Name + " : " + e.Message); }
                if (!enabled && m.IsLoaded) LiveDisable(m);
                if (enabled && m.LiveDisabled) LiveEnable(m);
                Plugin.Log.LogInfo($"Paquet {m.Name} : {(enabled ? "activé" : "désactivé")} (pris en compte au prochain lancement)");
                return;
            }
            m.WantEnabled = enabled;
            if (enabled) disabledSet.Remove(m.RelPath); else disabledSet.Add(m.RelPath);
            WriteList();

            if (m.IsLoaded)
            {
                if (enabled) LiveEnable(m); else LiveDisable(m);
            }
            Plugin.Log.LogInfo($"{m.Name} : {(enabled ? "activé" : "désactivé")}");
        }

        /// <summary>Coupe un mod tout de suite : plus d'Update/OnGUI, et ses patchs Harmony sont retirés.</summary>
        private static void LiveDisable(ModEntry m)
        {
            foreach (var info in m.Loaded)
                if (info.Instance != null) info.Instance.enabled = false;

            var asm = m.Assembly;
            if (asm != null)
            {
                foreach (var method in Harmony.GetAllPatchedMethods().ToList())
                {
                    var patches = Harmony.GetPatchInfo(method);
                    if (patches == null) continue;
                    var all = patches.Prefixes.Concat(patches.Postfixes).Concat(patches.Transpilers).Concat(patches.Finalizers).ToList();
                    foreach (var p in all)
                    {
                        if (p.PatchMethod?.DeclaringType?.Assembly != asm) continue;
                        try { new Harmony(p.owner).Unpatch(method, p.PatchMethod); }
                        catch (Exception e) { Plugin.Log.LogWarning("Unpatch : " + e.Message); }
                    }
                }
            }
            m.LiveDisabled = true;
        }

        /// <summary>Rallume un mod coupé pendant cette session.</summary>
        private static void LiveEnable(ModEntry m)
        {
            if (!m.LiveDisabled) return;
            foreach (var info in m.Loaded)
                if (info.Instance != null) info.Instance.enabled = true;

            var asm = m.Assembly;
            if (asm != null)
            {
                try { new Harmony(m.Guid).PatchAll(asm); }
                catch (Exception e) { Plugin.Log.LogError("Re-patch de " + m.Name + " : " + e); }
            }
            m.LiveDisabled = false;
        }

        private static HashSet<string> ReadList()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(ListFile))
                    foreach (var line in File.ReadAllLines(ListFile))
                    {
                        var rel = line.Trim();
                        if (rel.Length > 0 && !rel.StartsWith("#")) set.Add(rel.Replace('/', '\\'));
                    }
            }
            catch (Exception e) { Plugin.Log.LogError("Lecture de la liste : " + e.Message); }
            return set;
        }

        private static void WriteList()
        {
            try
            {
                var lines = new List<string> { "# Mods désactivés (géré par le bouton MODS). Un chemin par ligne, relatif à BepInEx\\plugins." };
                lines.AddRange(disabledSet.OrderBy(s => s));
                File.WriteAllLines(ListFile, lines);
            }
            catch (Exception e) { Plugin.Log.LogError("Écriture de la liste : " + e.Message); }
        }

        private static string Relative(string root, string path)
        {
            root = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
            path = Path.GetFullPath(path);
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : Path.GetFileName(path);
        }

        public static void OpenModsFolder()
        {
            try { System.Diagnostics.Process.Start("explorer.exe", "\"" + PluginsDir + "\""); }
            catch (Exception e) { Plugin.Log.LogError(e.Message); }
        }

        /// <summary>Relance le jeu (attend 2 s que celui-ci soit fermé).</summary>
        public static void RestartGame()
        {
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe",
                    "/c ping -n 3 127.0.0.1 >nul & start \"\" \"" + Paths.ExecutablePath + "\"")
                {
                    WorkingDirectory = Paths.GameRootPath,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                };
                System.Diagnostics.Process.Start(psi);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Redémarrage impossible : " + e.Message);
                return;
            }
            UnityEngine.Application.Quit();
        }
    }
}
