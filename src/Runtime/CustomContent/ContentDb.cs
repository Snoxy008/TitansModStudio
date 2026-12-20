using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace CustomContent
{
    /// <summary>Un ensemble de remplacements de sprites (un skin ou un perso custom).</summary>
    public class OverrideSet
    {
        public string Folder;
        // nom de texture (minuscules) -> PNG de l'atlas complet
        public readonly Dictionary<string, string> AtlasFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        // "texture/sprite" (minuscules) -> PNG d'un seul sprite
        public readonly Dictionary<string, string> SpriteFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public bool IsEmpty => AtlasFiles.Count == 0 && SpriteFiles.Count == 0;

        public static OverrideSet FromFolder(string folder)
        {
            var set = new OverrideSet { Folder = folder };
            foreach (var png in Directory.GetFiles(folder, "*.png", SearchOption.TopDirectoryOnly))
            {
                var n = Path.GetFileNameWithoutExtension(png);
                if (n.Equals("portrait", StringComparison.OrdinalIgnoreCase) || n.Equals("preview", StringComparison.OrdinalIgnoreCase)) continue;
                set.AtlasFiles[n] = png;
            }
            foreach (var dir in Directory.GetDirectories(folder))
            {
                var tex = Path.GetFileName(dir);
                foreach (var png in Directory.GetFiles(dir, "*.png", SearchOption.TopDirectoryOnly))
                    set.SpriteFiles[tex + "/" + Path.GetFileNameWithoutExtension(png)] = png;
            }
            return set;
        }
    }

    public class CharacterPack
    {
        public CharacterDef Def;
        public OverrideSet Overrides;
        public ConfigEntry<bool> Enabled;
        public string SafeName;
    }

    public class SkinPack
    {
        public SkinDef Def;
        public OverrideSet Overrides;
        public ConfigEntry<bool> Enabled;
    }

    public class AccessoryPack
    {
        public AccessoryDef Def;
        public string Folder;
        public ConfigEntry<bool> Enabled;
    }

    /// <summary>Lit le dossier BepInEx\CustomContent.</summary>
    public static class ContentDb
    {
        /// <summary>Contenu « en vrac » (ancien format, toujours lu).</summary>
        public static string Root => Path.Combine(Paths.BepInExRootPath, "CustomContent");
        /// <summary>Dossier de Titans Mod Studio : paquets installés, modèles exportés.</summary>
        public static string TmsRoot => Path.Combine(Paths.BepInExRootPath, "TMS");
        public static string PackagesRoot => Path.Combine(TmsRoot, "mods");
        public static string ExportRoot => Path.Combine(TmsRoot, "export");

        /// <summary>Dossiers qui contiennent Characters / Skins / Accessories.</summary>
        public static IEnumerable<string> ContentRoots()
        {
            yield return Root;
            if (!Directory.Exists(PackagesRoot)) yield break;
            foreach (var pkg in Directory.GetDirectories(PackagesRoot).OrderBy(d => d))
            {
                if (File.Exists(Path.Combine(pkg, ".disabled"))) continue;
                var content = Path.Combine(pkg, "content");
                if (Directory.Exists(content)) yield return content;
            }
        }

        private static IEnumerable<string> Dirs(string kind) =>
            ContentRoots().Select(r => Path.Combine(r, kind)).Where(Directory.Exists).SelectMany(Directory.GetDirectories);

        public static readonly List<CharacterPack> Characters = new List<CharacterPack>();
        public static readonly List<SkinPack> Skins = new List<SkinPack>();
        public static readonly List<AccessoryPack> Accessories = new List<AccessoryPack>();

        private static bool loaded;

        /// <summary>Charge le contenu au premier besoin (pas dans Awake : JsonUtility a besoin du moteur).</summary>
        public static void EnsureLoaded()
        {
            if (loaded) return;
            loaded = true;
            try { Load(); }
            catch (Exception e) { Plugin.Log.LogError("Chargement du contenu : " + e); }
        }

        private static void Load()
        {
            Directory.CreateDirectory(PackagesRoot);

            var cfg = Plugin.Instance.Config;

            // --- Personnages
            foreach (var dir in Dirs("Characters"))
            {
                var def = ReadJson<CharacterDef>(Path.Combine(dir, "character.json"));
                if (def == null) continue;
                if (string.IsNullOrWhiteSpace(def.name)) def.name = Path.GetFileName(dir);

                if (!int.TryParse(new string((def.age ?? "").Where(char.IsDigit).ToArray()), out int age) || age < 18)
                {
                    Plugin.Log.LogError($"Personnage '{def.name}' ignoré : \"age\" doit être un nombre de 18 ou plus (reçu \"{def.age}\").");
                    continue;
                }
                if (Characters.Any(c => c.Def.name.Equals(def.name, StringComparison.OrdinalIgnoreCase)))
                {
                    Plugin.Log.LogWarning($"Personnage '{def.name}' en double, ignoré ({dir}).");
                    continue;
                }
                var pack = new CharacterPack { Def = def, Overrides = OverrideSet.FromFolder(dir), SafeName = Safe(def.name) };
                pack.Enabled = cfg.Bind("Personnages", Safe(def.name), true, $"Afficher '{def.name}' (basé sur {def.@base}) dans la sélection des personnages.");
                Characters.Add(pack);
                Plugin.Log.LogInfo($"Personnage : {def.name} (base {def.@base}, {pack.Overrides.AtlasFiles.Count} atlas, {pack.Overrides.SpriteFiles.Count} sprites)");
            }

            // --- Skins
            foreach (var dir in Dirs("Skins"))
            {
                var def = ReadJson<SkinDef>(Path.Combine(dir, "skin.json")) ?? new SkinDef();
                if (string.IsNullOrWhiteSpace(def.name)) def.name = Path.GetFileName(dir);
                var pack = new SkinPack { Def = def, Overrides = OverrideSet.FromFolder(dir) };
                if (pack.Overrides.IsEmpty) { Plugin.Log.LogWarning($"Skin '{def.name}' : aucun PNG trouvé."); continue; }
                pack.Enabled = cfg.Bind("Skins", Safe(def.name), def.enabled,
                    string.IsNullOrEmpty(def.description) ? $"Activer le skin '{def.name}'." : def.description);
                pack.Enabled.SettingChanged += (s, e) => SpriteSwap.RebuildActive();
                Skins.Add(pack);
                Plugin.Log.LogInfo($"Skin : {def.name} ({pack.Overrides.AtlasFiles.Count} atlas, {pack.Overrides.SpriteFiles.Count} sprites)");
            }

            // --- Accessoires
            foreach (var dir in Dirs("Accessories"))
            {
                var def = ReadJson<AccessoryDef>(Path.Combine(dir, "accessory.json"));
                if (def == null) continue;
                if (string.IsNullOrWhiteSpace(def.name)) def.name = Path.GetFileName(dir);
                if (!File.Exists(Path.Combine(dir, def.image)))
                {
                    Plugin.Log.LogError($"Accessoire '{def.name}' : image '{def.image}' introuvable.");
                    continue;
                }
                var pack = new AccessoryPack { Def = def, Folder = dir };
                pack.Enabled = cfg.Bind("Accessoires", Safe(def.name), true, $"Ajouter '{def.name}' ({def.tab}, perso : {def.character}). Pris en compte au prochain chargement de partie.");
                Accessories.Add(pack);
                Plugin.Log.LogInfo($"Accessoire : {def.name} ({def.tab}, {def.character})");
            }
        }

        private static T ReadJson<T>(string file) where T : class
        {
            if (!File.Exists(file)) return null;
            try { return JsonUtility.FromJson<T>(File.ReadAllText(file)); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"JSON invalide dans {file} : {e.Message}");
                return null;
            }
        }

        public static string Safe(string s)
        {
            var chars = (s ?? "").Select(c => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '_').ToArray();
            var r = new string(chars).Trim();
            return r.Length == 0 ? "sans_nom" : r;
        }

        // ------------------------------------------------------------- textures

        private static readonly Dictionary<string, Texture2D> texCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        public static Texture2D LoadTexture(string path)
        {
            if (texCache.TryGetValue(path, out var t) && t != null) return t;
            try
            {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = Path.GetFileNameWithoutExtension(path), filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                if (!ImageConversion.LoadImage(tex, File.ReadAllBytes(path), true))
                {
                    Plugin.Log.LogError("PNG illisible : " + path);
                    return null;
                }
                UnityEngine.Object.DontDestroyOnLoad(tex);
                texCache[path] = tex;
                return tex;
            }
            catch (Exception e)
            {
                Plugin.Log.LogError("Chargement de " + path + " : " + e.Message);
                return null;
            }
        }
    }
}
