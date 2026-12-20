using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>
    /// Règles de vérification d'un mod. Ce sont les mêmes que celles de la bibliothèque GitHub
    /// (tools/validate.py) : un mod qui passe ici passe la vérification automatique.
    /// </summary>
    public static class Validator
    {
        public static readonly string[] AllowedExtensions = { ".json", ".png", ".jpg", ".jpeg", ".cs", ".md", ".txt" };
        public const long MaxFileBytes = 8L * 1024 * 1024;
        public const long MaxTotalBytes = 40L * 1024 * 1024;

        // API qu'un mod n'a normalement pas besoin d'utiliser : signalées pour la relecture humaine.
        private static readonly (string pattern, string why)[] Suspicious =
        {
            (@"\bSystem\.Diagnostics\.Process\b|\bProcess\.Start\b", "lance des programmes"),
            (@"\bSystem\.Net\b|\bHttpClient\b|\bWebClient\b|\bUnityWebRequest\b|\bSocket\b", "accède à Internet"),
            (@"\bMicrosoft\.Win32\b|\bRegistry\b", "touche au registre Windows"),
            (@"\bFile\.Delete\b|\bDirectory\.Delete\b", "supprime des fichiers"),
            (@"\bAssembly\.Load|\bActivator\.CreateInstance\b|\bDllImport\b|\bMarshal\.", "charge du code externe"),
            (@"\bEnvironment\.GetFolderPath\b|\bAppData\b", "lit des dossiers personnels"),
            (@"\bPlayerPrefs\.DeleteAll\b", "efface les sauvegardes"),
        };

        public class Issue
        {
            public string level;   // error | warning | info
            public string file;
            public string message;
        }

        public class Report
        {
            public List<Issue> issues = new List<Issue>();
            public JObject manifest;
            public bool ok => !issues.Any(i => i.level == "error");
            public int files;
            public long bytes;
            public bool hasCode;
            public List<string> characters = new List<string>(), skins = new List<string>(), accessories = new List<string>();
            public void Error(string f, string m) => issues.Add(new Issue { level = "error", file = f, message = m });
            public void Warn(string f, string m) => issues.Add(new Issue { level = "warning", file = f, message = m });
            public void Info(string f, string m) => issues.Add(new Issue { level = "info", file = f, message = m });
        }

        /// <summary>Vérifie un dossier de mod (projet ou paquet décompressé).</summary>
        public static Report Check(string dir)
        {
            var r = new Report();
            var mf = Path.Combine(dir, "mod.json");
            if (!File.Exists(mf)) { r.Error("mod.json", "Fichier mod.json absent."); return r; }
            try { r.manifest = JObject.Parse(File.ReadAllText(mf)); }
            catch (Exception e) { r.Error("mod.json", "JSON invalide : " + e.Message); return r; }

            string id = (string)r.manifest["id"] ?? "";
            if (!Util.IdRegex.IsMatch(id)) r.Error("mod.json", "\"id\" invalide : 3 à 64 caractères, minuscules, chiffres, « . », « - » ou « _ » (ex: pseudo.mon-mod).");
            if (string.IsNullOrWhiteSpace((string)r.manifest["name"])) r.Error("mod.json", "\"name\" est obligatoire.");
            if (!Regex.IsMatch((string)r.manifest["version"] ?? "", @"^\d+\.\d+\.\d+$")) r.Error("mod.json", "\"version\" doit être de la forme 1.0.0.");
            if (string.IsNullOrWhiteSpace((string)r.manifest["author"])) r.Error("mod.json", "\"author\" est obligatoire (ton pseudo).");
            if (string.IsNullOrWhiteSpace((string)r.manifest["description"])) r.Warn("mod.json", "Ajoute une description : elle s'affiche dans la bibliothèque.");

            foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
            {
                var rel = Util.Relative(dir, f).Replace('\\', '/');
                if (rel.StartsWith("build/") || rel == ".disabled" || rel.StartsWith(".")) continue;
                r.files++;
                var len = new FileInfo(f).Length;
                r.bytes += len;
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (!AllowedExtensions.Contains(ext)) { r.Error(rel, $"Type de fichier interdit ({ext}). Autorisés : {string.Join(" ", AllowedExtensions)}. Pas de .dll : le code est envoyé en source et compilé chez le joueur."); continue; }
                if (len > MaxFileBytes) r.Error(rel, $"Fichier trop gros ({len / 1024 / 1024} Mo, max {MaxFileBytes / 1024 / 1024} Mo).");
                if (ext == ".json") { try { JToken.Parse(File.ReadAllText(f)); } catch (Exception e) { r.Error(rel, "JSON invalide : " + e.Message); } }
                if (ext == ".cs")
                {
                    r.hasCode = true;
                    var code = File.ReadAllText(f);
                    foreach (var (p, why) in Suspicious)
                        if (Regex.IsMatch(code, p)) r.Warn(rel, $"Le code {why} : à relire avant publication.");
                }
            }
            if (r.bytes > MaxTotalBytes) r.Error("", $"Mod trop lourd ({r.bytes / 1024 / 1024} Mo, max {MaxTotalBytes / 1024 / 1024} Mo).");

            // Contenu
            var content = Path.Combine(dir, "content");
            foreach (var c in Sub(content, "Characters"))
            {
                var rel = "content/Characters/" + Path.GetFileName(c) + "/character.json";
                var j = ReadObj(Path.Combine(c, "character.json"), r, rel);
                if (j == null) continue;
                var name = (string)j["name"] ?? Path.GetFileName(c);
                r.characters.Add(name);
                var digits = new string(((string)j["age"] ?? "").Where(char.IsDigit).ToArray());
                if (!int.TryParse(digits, out var age) || age < 18) r.Error(rel, $"Personnage « {name} » : l'âge doit être un nombre de 18 ou plus.");
                if (Game.BaseCharacters.Contains((string)j["base"] ?? "Jinx") == false) r.Error(rel, $"Personnage « {name} » : \"base\" doit être Jinx, Raven ou Starfire.");
                if (Game.BaseCharacters.Any(b => b.Equals(name, StringComparison.OrdinalIgnoreCase))) r.Error(rel, $"« {name} » est déjà le nom d'un perso du jeu.");
            }
            foreach (var s in Sub(content, "Skins"))
            {
                var j = ReadObj(Path.Combine(s, "skin.json"), r, "content/Skins/" + Path.GetFileName(s) + "/skin.json");
                r.skins.Add((string)j?["name"] ?? Path.GetFileName(s));
                if (!Directory.GetFiles(s, "*.png", SearchOption.AllDirectories).Any()) r.Warn("content/Skins/" + Path.GetFileName(s), "Ce skin ne remplace aucun sprite.");
            }
            foreach (var a in Sub(content, "Accessories"))
            {
                var rel = "content/Accessories/" + Path.GetFileName(a) + "/accessory.json";
                var j = ReadObj(Path.Combine(a, "accessory.json"), r, rel);
                if (j == null) continue;
                r.accessories.Add((string)j["name"] ?? Path.GetFileName(a));
                var img = (string)j["image"] ?? "image.png";
                if (!File.Exists(Path.Combine(a, img))) r.Error(rel, $"Image « {img} » introuvable.");
            }
            if (r.characters.Count + r.skins.Count + r.accessories.Count == 0 && !r.hasCode)
                r.Error("", "Le mod est vide : ajoute un personnage, un skin, un accessoire ou du code.");
            if (r.hasCode) r.Info("src/", "Ce mod contient du code : il sera relu par un humain avant d'entrer dans la bibliothèque.");
            return r;
        }

        private static IEnumerable<string> Sub(string content, string kind)
        {
            var d = Path.Combine(content, kind);
            return Directory.Exists(d) ? Directory.GetDirectories(d) : Enumerable.Empty<string>();
        }

        private static JObject ReadObj(string file, Report r, string rel)
        {
            if (!File.Exists(file)) { r.Error(rel, "Fichier absent."); return null; }
            try { return JObject.Parse(File.ReadAllText(file)); }
            catch (Exception e) { r.Error(rel, "JSON invalide : " + e.Message); return null; }
        }
    }
}
