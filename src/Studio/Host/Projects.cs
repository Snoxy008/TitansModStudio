using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>Projets de mods (Documents\Titans Mod Studio\Projets\&lt;id&gt;) : même structure qu'un paquet.</summary>
    public static class Projects
    {
        public static string Root
        {
            get { var r = Settings.Current.ProjectsPath; Directory.CreateDirectory(r); return r; }
        }

        public static string ExportsDir => Path.Combine(Path.GetDirectoryName(Root.TrimEnd('\\')), "Exports");

        public static string Dir(string id)
        {
            if (!Util.IdRegex.IsMatch(id ?? "")) throw new TmsException("Identifiant de projet invalide.");
            var d = Path.Combine(Root, id);
            if (!Directory.Exists(d)) throw new TmsException("Projet introuvable : " + id);
            return d;
        }

        public static object List()
        {
            var list = new List<(DateTime t, object o)>();
            foreach (var d in Directory.GetDirectories(Root))
            {
                var mf = Path.Combine(d, "mod.json");
                if (!File.Exists(mf)) continue;
                JObject m;
                try { m = JObject.Parse(File.ReadAllText(mf)); } catch { continue; }
                var last = Directory.GetFiles(d, "*", SearchOption.AllDirectories).Select(File.GetLastWriteTime).DefaultIfEmpty(Directory.GetLastWriteTime(d)).Max();
                list.Add((last, new
                {
                    id = Path.GetFileName(d), name = (string)m["name"], version = (string)m["version"], author = (string)m["author"], description = (string)m["description"],
                    preview = File.Exists(Path.Combine(d, "preview.png")) ? Url(Path.GetFileName(d), "preview.png") : null,
                    modified = last,
                }));
            }
            return list.OrderByDescending(x => x.t).Select(x => x.o).ToList();
        }

        public static string Url(string id, string rel) =>
            $"https://proj.tms/{Uri.EscapeDataString(id)}/{string.Join("/", rel.Replace('\\', '/').Split('/').Select(Uri.EscapeDataString))}?v={File.GetLastWriteTimeUtc(Path.Combine(Root, id, rel)).Ticks}";

        public static object Create(string name, string author, string template)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new TmsException("Donne un nom à ton mod.");
            author = string.IsNullOrWhiteSpace(author) ? "anonyme" : author.Trim();
            var id = Util.MakeId(author, name);
            var baseId = id;
            for (int i = 2; Directory.Exists(Path.Combine(Root, id)); i++) id = baseId + "-" + i;
            var d = Path.Combine(Root, id);
            Directory.CreateDirectory(d);
            var m = new JObject
            {
                ["id"] = id, ["name"] = name.Trim(), ["version"] = "1.0.0", ["author"] = author,
                ["description"] = "", ["tags"] = new JArray(), ["game"] = "Titans Tamer", ["studio"] = Util.AppVersion,
            };
            Util.WriteAllText(Path.Combine(d, "mod.json"), m.ToString());
            switch (template)
            {
                case "character": AddItem(id, "Characters", name.Trim(), "Jinx"); m["tags"] = new JArray("personnage"); break;
                case "skin": AddItem(id, "Skins", name.Trim(), null); m["tags"] = new JArray("skin"); break;
                case "accessory": AddItem(id, "Accessories", name.Trim(), null); m["tags"] = new JArray("accessoire"); break;
                case "code": WriteCodeTemplate(d, id, name.Trim(), author); m["tags"] = new JArray("code"); break;
            }
            Util.WriteAllText(Path.Combine(d, "mod.json"), m.ToString());
            if (Settings.Current.Author != author) { Settings.Current.Author = author; Settings.Current.Save(); }
            return Get(id);
        }

        /// <summary>Ajoute un personnage, un skin ou un accessoire au projet.</summary>
        public static object AddItem(string id, string kind, string name, string baseChar)
        {
            var d = Dir(id);
            if (!new[] { "Characters", "Skins", "Accessories" }.Contains(kind)) throw new TmsException("Type inconnu.");
            var root = Path.Combine(d, "content", kind);
            var folder = Util.FolderName(name);
            var target = Path.Combine(root, folder);
            for (int i = 2; Directory.Exists(target); i++) target = Path.Combine(root, folder + i);
            Directory.CreateDirectory(target);
            JObject j;
            if (kind == "Characters")
                j = new JObject { ["name"] = name, ["base"] = baseChar ?? "Jinx", ["age"] = "21", ["breastSize"] = "", ["crime"] = "", ["isNew"] = true, ["renameInTexts"] = true };
            else if (kind == "Skins")
                j = new JObject { ["name"] = name, ["description"] = "", ["enabled"] = true };
            else
                j = new JObject
                {
                    ["name"] = name, ["character"] = "*", ["tab"] = "Hats", ["cost"] = 0, ["image"] = "image.png", ["attachTo"] = "head",
                    ["position"] = new JObject { ["x"] = 0, ["y"] = 6 }, ["scale"] = 1, ["rotation"] = 0, ["pixelsPerUnit"] = 0,
                    ["sortLike"] = "Cat Ears", ["sortingOrderOffset"] = 1, ["lewdness"] = "Generic", ["flipX"] = false,
                };
            var file = kind == "Characters" ? "character.json" : kind == "Skins" ? "skin.json" : "accessory.json";
            Util.WriteAllText(Path.Combine(target, file), j.ToString());
            return new { kind, folder = Path.GetFileName(target), path = Util.Relative(d, target).Replace('\\', '/') };
        }

        /// <summary>Contenu du projet : manifeste, éléments, fichiers.</summary>
        public static object Get(string id)
        {
            var d = Dir(id);
            var items = new List<object>();
            foreach (var kind in new[] { "Characters", "Skins", "Accessories" })
            {
                var root = Path.Combine(d, "content", kind);
                if (!Directory.Exists(root)) continue;
                foreach (var it in Directory.GetDirectories(root).OrderBy(x => x))
                {
                    var file = kind == "Characters" ? "character.json" : kind == "Skins" ? "skin.json" : "accessory.json";
                    JObject j = null;
                    try { j = JObject.Parse(File.ReadAllText(Path.Combine(it, file))); } catch { }
                    var sprites = Directory.GetFiles(it, "*.png", SearchOption.AllDirectories).Select(f => Util.Relative(it, f).Replace('\\', '/')).ToList();
                    items.Add(new { kind, folder = Path.GetFileName(it), path = Util.Relative(d, it).Replace('\\', '/'), file, data = j, sprites });
                }
            }
            var files = Directory.GetFiles(d, "*", SearchOption.AllDirectories)
                .Select(f => Util.Relative(d, f).Replace('\\', '/'))
                .Where(f => !f.StartsWith("build/")).OrderBy(f => f).ToList();
            return new
            {
                id, dir = d, manifest = JObject.Parse(File.ReadAllText(Path.Combine(d, "mod.json"))), items, files,
                preview = File.Exists(Path.Combine(d, "preview.png")) ? Url(id, "preview.png") : null,
                baseUrl = $"https://proj.tms/{Uri.EscapeDataString(id)}/",
            };
        }

        public static string ReadText(string id, string rel)
        {
            var f = Util.Inside(Dir(id), rel);
            return File.Exists(f) ? File.ReadAllText(f) : null;
        }

        public static void WriteText(string id, string rel, string text)
        {
            var d = Dir(id);
            var f = Util.Inside(d, rel);
            if (Path.GetFileName(f) == "mod.json")
            {
                var m = JObject.Parse(text); // refuse un JSON cassé
                if ((string)m["id"] != id) throw new TmsException("L'identifiant (id) d'un projet ne peut pas changer.");
            }
            Util.WriteAllText(f, text);
        }

        public static string WriteImage(string id, string rel, string base64)
        {
            var d = Dir(id);
            var f = Util.Inside(d, rel);
            if (!f.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) throw new TmsException("Seuls les PNG sont acceptés.");
            var comma = base64.IndexOf(',');
            Util.WriteAllBytes(f, Convert.FromBase64String(comma >= 0 ? base64.Substring(comma + 1) : base64));
            return Url(id, Util.Relative(d, f));
        }

        public static void Delete(string id, string rel)
        {
            var f = Util.Inside(Dir(id), rel);
            if (Path.GetFileName(f) == "mod.json") throw new TmsException("mod.json ne peut pas être supprimé.");
            Util.Recycle(f);
        }

        public static void DeleteProject(string id) => Util.Recycle(Dir(id));

        public static void OpenFolder(string id, string rel)
        {
            var d = Dir(id);
            var target = string.IsNullOrEmpty(rel) ? d : Util.Inside(d, rel);
            if (File.Exists(target)) Process.Start("explorer.exe", "/select,\"" + target + "\"");
            else { Directory.CreateDirectory(target); Process.Start("explorer.exe", "\"" + target + "\""); }
        }

        public static Compiler.Result Compile(string id) =>
            Compiler.Compile(Dir(id), id, Path.Combine(Dir(id), "build", id + ".dll"));

        /// <summary>Installe le projet dans le jeu (comme un vrai paquet), puis lance le jeu si demandé.</summary>
        public static Compiler.Result Test(string id, bool launch)
        {
            if (Game.IsRunning) throw new TmsException("Ferme le jeu avant de tester (les mods sont chargés au démarrage).");
            var res = Packages.InstallFromFolder(Dir(id), "projet");
            if (res.ok && launch) Game.Launch();
            return res;
        }

        public static string Export(string id)
        {
            var d = Dir(id);
            var report = Validator.Check(d);
            if (!report.ok) throw new TmsException("Corrige d'abord les erreurs (onglet Publier).");
            var v = (string)report.manifest["version"];
            return Packages.Pack(d, Path.Combine(ExportsDir, $"{id}-{v}.zip"));
        }

        public static void WriteCodeTemplate(string dir, string id, string name, string author)
        {
            var cls = Util.FolderName(name);
            if (char.IsDigit(cls[0])) cls = "Mod" + cls;
            var code = $@"using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using UnityEngine;

namespace {cls}
{{
    /// <summary>{name}, par {author}.</summary>
    [BepInPlugin(""{id}"", ""{name.Replace("\"", "'")}"", ""1.0.0"")]
    public class Plugin : BaseUnityPlugin
    {{
        internal static ConfigEntry<KeyboardShortcut> Touche;

        // IMPORTANT (Unity 6.5) : pas de Start() ni de coroutine dans un plugin.
        // Awake ne fait que la config et Harmony ; le reste va dans Update / OnGUI.
        private void Awake()
        {{
            Touche = Config.Bind(""General"", ""Touche"", new KeyboardShortcut(KeyCode.F8), ""Affiche un message."");
            new Harmony(""{id}"").PatchAll();
            Logger.LogInfo(""{name.Replace("\"", "'")} est chargé !"");
        }}

        private bool afficher;

        private void Update()
        {{
            if (Touche.Value.IsDown()) afficher = !afficher;
        }}

        private void OnGUI()
        {{
            if (!afficher) return;
            GUI.Box(new Rect(20, 20, 360, 60), ""Bonjour depuis {name.Replace("\"", "'")} !\nAppuie sur "" + Touche.Value + "" pour cacher."");
        }}
    }}

    // Exemple de patch Harmony : s'exécute après DayTimer.resetTime() (début de journée)
    [HarmonyPatch(typeof(DayTimer), ""resetTime"")]
    internal static class DebutDeJournee
    {{
        private static void Postfix() => Debug.Log(""[{id}] Nouvelle journée !"");
    }}
}}
";
            Util.WriteAllText(Path.Combine(dir, "src", "Plugin.cs"), code);
        }
    }
}
