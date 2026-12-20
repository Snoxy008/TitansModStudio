using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading;
using BepInEx;
using UnityEngine;

namespace ModManager
{
    internal class LibMod
    {
        public string Id, Name, Version, Author, Description, Download, Preview, Sha256, Source;
        public string[] Tags = new string[0];
        public bool HasCode;
        public int Characters, Skins, Accessories;
        public long Size;
        public string InstalledVersion;

        public volatile string Busy;      // texte de progression pendant l'installation
        public byte[] ThumbBytes;         // téléchargé en arrière-plan
        public Texture2D Thumb;           // créé sur le thread principal

        public bool UpdateAvailable => InstalledVersion != null && Tms.IsNewer(Version, InstalledVersion);
    }

    /// <summary>
    /// Bibliothèque de mods vérifiés (GitHub, release « library ») : liste, aperçus, installation.
    /// Les téléchargements se font dans des threads à part ; Unity n'est touché que sur le thread principal.
    /// </summary>
    internal static class Library
    {
        public static string IndexUrl => $"https://github.com/{Tms.Repo}/releases/download/library/index.json";

        public static volatile string State = "idle";   // idle | loading | ready | error
        public static volatile string Error;
        public static List<LibMod> Mods = new List<LibMod>();
        public static volatile bool NeedsRestart;

        private static readonly object gate = new object();

        public static void FetchAsync(bool force = false)
        {
            if (State == "loading" || State == "ready" && !force) return;
            State = "loading";
            Error = null;
            new Thread(() =>
            {
                try
                {
                    var json = Tms.DownloadString(IndexUrl + "?t=" + DateTime.UtcNow.Ticks);
                    var root = (Dictionary<string, object>)MiniJson.Parse(json);
                    var list = new List<LibMod>();
                    foreach (Dictionary<string, object> m in (List<object>)root["mods"])
                    {
                        var mod = new LibMod
                        {
                            Id = m.Str("id"), Name = m.Str("name"), Version = m.Str("version"), Author = m.Str("author"),
                            Description = m.Str("description") ?? "", Download = m.Str("download"), Preview = m.Str("preview"),
                            Sha256 = m.Str("sha256"), Source = m.Str("source"), HasCode = m.Bool("hasCode"),
                            Characters = (int)m.Long("characters"), Skins = (int)m.Long("skins"), Accessories = (int)m.Long("accessories"),
                            Size = m.Long("size"),
                            Tags = m.TryGetValue("tags", out var t) && t is List<object> tl ? tl.Select(x => Convert.ToString(x)).ToArray() : new string[0],
                        };
                        mod.InstalledVersion = InstalledVersion(mod.Id);
                        list.Add(mod);
                    }
                    lock (gate) Mods = list.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                    State = "ready";
                    foreach (var mod in list.Where(x => !string.IsNullOrEmpty(x.Preview)))
                        try { mod.ThumbBytes = Tms.DownloadBytes(mod.Preview); } catch { }
                }
                catch (Exception e)
                {
                    Error = e.Message;
                    State = "error";
                    Plugin.Log.LogWarning("Bibliothèque : " + e.Message);
                }
            }) { IsBackground = true, Name = "TMS library" }.Start();
        }

        /// <summary>À appeler sur le thread principal : transforme les aperçus téléchargés en textures.</summary>
        public static void MainThreadTick()
        {
            List<LibMod> list;
            lock (gate) list = Mods;
            foreach (var m in list)
            {
                if (m.Thumb != null || m.ThumbBytes == null) continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave };
                if (ImageConversion.LoadImage(tex, m.ThumbBytes)) m.Thumb = tex;
                m.ThumbBytes = null;
            }
        }

        public static string InstalledVersion(string id)
        {
            try
            {
                var f = Path.Combine(Tms.PackagesRoot, id, "mod.json");
                return File.Exists(f) ? Tms.JsonField(File.ReadAllText(f), "version") : null;
            }
            catch { return null; }
        }

        public static void InstallAsync(LibMod m)
        {
            if (m.Busy != null) return;
            m.Busy = "Téléchargement…";
            new Thread(() =>
            {
                string tmp = Path.Combine(Path.GetTempPath(), "tms-" + Guid.NewGuid().ToString("N"));
                try
                {
                    if (string.IsNullOrEmpty(m.Download) || !m.Download.StartsWith($"https://github.com/{Tms.Repo}/", StringComparison.OrdinalIgnoreCase))
                        throw new Exception("adresse de téléchargement refusée");
                    var bytes = Tms.DownloadBytes(m.Download);
                    if (!string.IsNullOrEmpty(m.Sha256))
                        using (var sha = SHA256.Create())
                            if (!string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2"))).Equals(m.Sha256, StringComparison.OrdinalIgnoreCase))
                                throw new Exception("fichier corrompu (empreinte différente)");
                    m.Busy = "Installation…";
                    Directory.CreateDirectory(tmp);
                    var zip = Path.Combine(tmp, "mod.zip");
                    File.WriteAllBytes(zip, bytes);
                    var src = Path.Combine(tmp, "x");
                    SafeExtract(zip, src);
                    var json = File.ReadAllText(Path.Combine(src, "mod.json"));
                    if (Tms.JsonField(json, "id") != m.Id) throw new Exception("le paquet ne correspond pas au mod");
                    InstallFolder(src, m.Id);
                    m.InstalledVersion = m.Version;
                    NeedsRestart = true;
                    m.Busy = null;
                    Plugin.Log.LogInfo($"Bibliothèque : {m.Name} {m.Version} installé.");
                }
                catch (Exception e)
                {
                    m.Busy = "Erreur : " + e.Message;
                    Plugin.Log.LogError($"Installation de {m.Name} : {e}");
                }
                finally { try { Directory.Delete(tmp, true); } catch { } }
            }) { IsBackground = true, Name = "TMS install" }.Start();
        }

        /// <summary>Copie un mod dans BepInEx\TMS\mods\&lt;id&gt; ; son code compilé (bin\&lt;id&gt;.dll) va dans plugins\TMS.</summary>
        public static void InstallFolder(string src, string id)
        {
            var dst = Path.Combine(Tms.PackagesRoot, id);
            bool disabled = File.Exists(Path.Combine(dst, ".disabled"));
            if (Directory.Exists(dst)) Directory.Delete(dst, true);
            foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
            {
                var rel = f.Substring(src.Length).TrimStart('\\', '/');
                if (rel.StartsWith("bin")) continue;
                var t = Path.Combine(dst, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(t));
                File.Copy(f, t, true);
            }
            if (disabled) File.WriteAllText(Path.Combine(dst, ".disabled"), "Désactivé.");
            var dll = Path.Combine(src, "bin", id + ".dll");
            var target = Path.Combine(Paths.PluginPath, "TMS", id + ".dll");
            if (File.Exists(dll))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                // un plugin déjà chargé ne peut pas être remplacé : on le met de côté, BepInEx prendra le nouveau au prochain lancement
                if (File.Exists(target)) { var old = target + ".old"; try { if (File.Exists(old)) File.Delete(old); File.Move(target, old); } catch { } }
                File.Copy(dll, target, true);
            }
        }

        public static void Uninstall(string id)
        {
            var dir = Path.Combine(Tms.PackagesRoot, id);
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
            var dll = Path.Combine(Paths.PluginPath, "TMS", id + ".dll");
            if (File.Exists(dll)) { try { File.Move(dll, dll + ".old"); } catch { } }
        }

        public static void SafeExtract(string zip, string dest)
        {
            var root = Path.GetFullPath(dest).TrimEnd('\\') + "\\";
            using (var z = ZipFile.OpenRead(zip))
                foreach (var e in z.Entries)
                {
                    if (string.IsNullOrEmpty(e.Name)) continue;
                    var t = Path.GetFullPath(Path.Combine(dest, e.FullName));
                    if (!t.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("chemin interdit dans le paquet");
                    Directory.CreateDirectory(Path.GetDirectoryName(t));
                    e.ExtractToFile(t, true);
                }
        }
    }
}
