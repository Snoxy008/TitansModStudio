using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>Mods installés dans le jeu : paquets Titans Mod Studio (BepInEx\TMS\mods) et plugins BepInEx classiques.</summary>
    public static class Packages
    {
        public static object List()
        {
            if (!Game.Found) return new { packages = new object[0], plugins = new object[0] };
            var packages = new List<object>();
            if (Directory.Exists(Game.PackagesRoot))
                foreach (var dir in Directory.GetDirectories(Game.PackagesRoot).OrderBy(d => d))
                {
                    var id = Path.GetFileName(dir);
                    JObject m = null;
                    try { m = JObject.Parse(File.ReadAllText(Path.Combine(dir, "mod.json"))); } catch { }
                    var content = Path.Combine(dir, "content");
                    int Count(string k) => Directory.Exists(Path.Combine(content, k)) ? Directory.GetDirectories(Path.Combine(content, k)).Length : 0;
                    var dll = CompiledDll(id);
                    packages.Add(new
                    {
                        id,
                        name = (string)m?["name"] ?? id,
                        version = (string)m?["version"] ?? "?",
                        author = (string)m?["author"] ?? "",
                        description = (string)m?["description"] ?? "",
                        tags = m?["tags"]?.ToObject<string[]>() ?? new string[0],
                        enabled = !File.Exists(Path.Combine(dir, ".disabled")),
                        preview = File.Exists(Path.Combine(dir, "preview.png")) ? $"https://game.tms/mods/{Uri.EscapeDataString(id)}/preview.png?v={File.GetLastWriteTimeUtc(Path.Combine(dir, "preview.png")).Ticks}" : null,
                        characters = Count("Characters"), skins = Count("Skins"), accessories = Count("Accessories"),
                        hasCode = Directory.Exists(Path.Combine(dir, "src")),
                        compiled = dll != null,
                        source = (string)m?["_source"] ?? "local",
                        installed = Directory.GetCreationTime(dir),
                    });
                }

            var plugins = new List<object>();
            void Scan(string root, bool enabled)
            {
                if (!Directory.Exists(root)) return;
                foreach (var f in Directory.GetFiles(root, "*.dll", SearchOption.AllDirectories))
                {
                    var rel = Util.Relative(root, f);
                    if (rel.StartsWith("TMS\\", StringComparison.OrdinalIgnoreCase)) continue; // code des paquets
                    if (!ReadPluginAttribute(f, out var guid, out var name, out var version)) continue;
                    plugins.Add(new { file = rel, guid, name, version, enabled, core = guid == "snoxy.titanstamer.modmanager" || guid == "snoxy.titanstamer.customcontent" });
                }
            }
            Scan(Game.PluginsDir, true);
            Scan(Path.Combine(Game.BepInEx, "disabled-plugins"), false);
            return new { packages, plugins };
        }

        public static string CompiledDll(string id)
        {
            foreach (var d in new[] { Game.CompiledDir, Path.Combine(Game.BepInEx, "disabled-plugins", "TMS") })
            {
                var f = Path.Combine(d, id + ".dll");
                if (File.Exists(f)) return f;
            }
            return null;
        }

        /// <summary>Lit [BepInPlugin(guid, name, version)] dans une DLL sans la charger.</summary>
        public static bool ReadPluginAttribute(string file, out string guid, out string name, out string version)
        {
            guid = name = version = null;
            try
            {
                using (var s = File.OpenRead(file))
                using (var pe = new PEReader(s))
                {
                    if (!pe.HasMetadata) return false;
                    var md = pe.GetMetadataReader();
                    foreach (var h in md.CustomAttributes)
                    {
                        var a = md.GetCustomAttribute(h);
                        string typeName = null;
                        if (a.Constructor.Kind == HandleKind.MemberReference)
                        {
                            var mr = md.GetMemberReference((MemberReferenceHandle)a.Constructor);
                            if (mr.Parent.Kind == HandleKind.TypeReference) typeName = md.GetString(md.GetTypeReference((TypeReferenceHandle)mr.Parent).Name);
                        }
                        else if (a.Constructor.Kind == HandleKind.MethodDefinition)
                        {
                            var mdef = md.GetMethodDefinition((MethodDefinitionHandle)a.Constructor);
                            typeName = md.GetString(md.GetTypeDefinition(mdef.GetDeclaringType()).Name);
                        }
                        if (typeName != "BepInPlugin") continue;
                        var br = md.GetBlobReader(a.Value);
                        if (br.ReadUInt16() != 1) continue;
                        guid = br.ReadSerializedString(); name = br.ReadSerializedString(); version = br.ReadSerializedString();
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void SetEnabled(string id, bool enabled)
        {
            var dir = PackageDir(id);
            var flag = Path.Combine(dir, ".disabled");
            if (enabled) { if (File.Exists(flag)) File.Delete(flag); }
            else File.WriteAllText(flag, "Désactivé depuis Titans Mod Studio.");
        }

        public static void SetPluginEnabled(string file, bool enabled)
        {
            // même liste que le gestionnaire en jeu : le patcher range les DLL au prochain lancement
            var list = Path.Combine(Game.BepInEx, "config", "ModManager.disabled.txt");
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (File.Exists(list)) foreach (var l in File.ReadAllLines(list)) if (l.Trim().Length > 0 && !l.StartsWith("#")) set.Add(l.Trim());
            if (enabled) set.Remove(file); else set.Add(file);
            var lines = new List<string> { "# Mods désactivés (géré par le bouton MODS et Titans Mod Studio). Un chemin par ligne, relatif à BepInEx\\plugins." };
            lines.AddRange(set.OrderBy(x => x));
            Util.WriteAllText(list, string.Join("\r\n", lines) + "\r\n");
        }

        public static string PackageDir(string id)
        {
            if (!Util.IdRegex.IsMatch(id ?? "")) throw new TmsException("Identifiant de mod invalide.");
            var d = Path.Combine(Game.PackagesRoot, id);
            if (!Directory.Exists(d)) throw new TmsException("Mod introuvable : " + id);
            return d;
        }

        public static void Uninstall(string id)
        {
            if (Game.IsRunning) throw new TmsException("Ferme le jeu d'abord.");
            Util.Recycle(PackageDir(id));
            var dll = CompiledDll(id);
            if (dll != null) Util.Recycle(dll);
        }

        /// <summary>Installe un dossier de mod (projet ou paquet décompressé) dans le jeu, et compile son code.</summary>
        public static Compiler.Result InstallFromFolder(string src, string source)
        {
            if (!Game.Found) throw new TmsException("Jeu introuvable.");
            var report = Validator.Check(src);
            if (!report.ok) throw new TmsException("Mod invalide : " + string.Join(" · ", report.issues.Where(i => i.level == "error").Select(i => (i.file.Length > 0 ? i.file + " : " : "") + i.message)));
            var id = (string)report.manifest["id"];

            Compiler.Result compiled = null;
            if (report.hasCode)
            {
                compiled = Compiler.Compile(src, id, Path.Combine(Game.CompiledDir, id + ".dll"));
                if (!compiled.ok) return compiled; // on n'installe pas un mod qui ne compile pas
            }
            else
            {
                var old = CompiledDll(id);
                if (old != null) File.Delete(old);
            }

            var dst = Path.Combine(Game.PackagesRoot, id);
            bool wasDisabled = File.Exists(Path.Combine(dst, ".disabled"));
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                var rel = Util.Relative(src, f);
                if (rel.StartsWith("build\\") || rel.StartsWith(".")) continue;
                var t = Path.Combine(dst, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(t));
                File.Copy(f, t, true);
            }
            if (wasDisabled) File.WriteAllText(Path.Combine(dst, ".disabled"), "Désactivé.");
            var m = JObject.Parse(File.ReadAllText(Path.Combine(dst, "mod.json")));
            m["_source"] = source;
            File.WriteAllText(Path.Combine(dst, "mod.json"), m.ToString(), Util.Utf8);
            return compiled ?? new Compiler.Result { ok = true };
        }

        /// <summary>Installe un paquet .zip (bibliothèque ou fichier reçu).</summary>
        public static Compiler.Result InstallZip(string zip, string source)
        {
            var tmp = Path.Combine(Path.GetTempPath(), "tms-install-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(tmp);
                Game.ExtractOver(zip, tmp);
                // le zip peut contenir un dossier racine
                var root = File.Exists(Path.Combine(tmp, "mod.json")) ? tmp : Directory.GetDirectories(tmp).FirstOrDefault(d => File.Exists(Path.Combine(d, "mod.json")));
                if (root == null) throw new TmsException("Ce fichier n'est pas un mod Titans Mod Studio (mod.json absent).");
                return InstallFromFolder(root, source);
            }
            finally { try { Directory.Delete(tmp, true); } catch { } }
        }

        /// <summary>Crée le paquet .zip d'un dossier de mod.</summary>
        public static string Pack(string src, string zipPath)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(zipPath));
            if (File.Exists(zipPath)) File.Delete(zipPath);
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create, Encoding.UTF8))
                foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories).OrderBy(x => x))
                {
                    var rel = Util.Relative(src, f).Replace('\\', '/');
                    if (rel.StartsWith("build/") || rel.StartsWith(".")) continue;
                    z.CreateEntryFromFile(f, rel, CompressionLevel.Optimal);
                }
            return zipPath;
        }
    }
}
