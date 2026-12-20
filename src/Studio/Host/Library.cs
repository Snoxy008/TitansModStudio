using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>
    /// Bibliothèque communautaire : mods vérifiés publiés sur GitHub (dossier library/ du dépôt).
    /// L'index et les paquets sont des fichiers de la release « library ».
    /// </summary>
    public static class Library
    {
        private static JObject cached;
        private static DateTime cachedAt;

        public static async Task<object> Fetch(bool force)
        {
            if (force || cached == null || (DateTime.Now - cachedAt).TotalMinutes > 10)
            {
                var json = await Util.Http.GetStringAsync(Settings.Current.LibraryUrl + "?t=" + DateTime.UtcNow.Ticks);
                cached = JObject.Parse(json);
                cachedAt = DateTime.Now;
                try { File.WriteAllText(Path.Combine(Util.DataRoot, "library-cache.json"), json); } catch { }
            }
            return Annotated(cached);
        }

        /// <summary>Hors ligne : dernière liste connue.</summary>
        public static object Offline()
        {
            var f = Path.Combine(Util.DataRoot, "library-cache.json");
            return File.Exists(f) ? Annotated(JObject.Parse(File.ReadAllText(f))) : null;
        }

        private static object Annotated(JObject index)
        {
            var mods = (JArray)index["mods"] ?? new JArray();
            foreach (JObject m in mods)
            {
                string id = (string)m["id"], installed = null;
                try
                {
                    var mf = Path.Combine(Game.PackagesRoot, id ?? "_", "mod.json");
                    if (Game.Found && File.Exists(mf)) installed = (string)JObject.Parse(File.ReadAllText(mf))["version"];
                }
                catch { }
                m["installedVersion"] = installed;
                m["updateAvailable"] = installed != null && Util.IsNewer((string)m["version"], installed);
            }
            return new { generated = (string)index["generated"], mods };
        }

        public static async Task<Compiler.Result> Install(string id, Action<string> progress)
        {
            if (Game.IsRunning) throw new TmsException("Ferme le jeu avant d'installer un mod.");
            if (cached == null) await Fetch(false);
            var m = ((JArray)cached["mods"]).OfType<JObject>().FirstOrDefault(x => (string)x["id"] == id) ?? throw new TmsException("Mod introuvable dans la bibliothèque.");
            var url = (string)m["download"];
            if (string.IsNullOrEmpty(url) || !url.StartsWith("https://github.com/" + Settings.Repo + "/", StringComparison.OrdinalIgnoreCase))
                throw new TmsException("Adresse de téléchargement refusée (seule la bibliothèque officielle est acceptée).");
            progress?.Invoke("Téléchargement…");
            var tmp = Path.Combine(Path.GetTempPath(), $"tms-{id}-{(string)m["version"]}.zip");
            File.WriteAllBytes(tmp, await Util.Http.GetByteArrayAsync(url));
            try
            {
                var sha = (string)m["sha256"];
                if (!string.IsNullOrEmpty(sha) && !Util.Sha256(tmp).Equals(sha, StringComparison.OrdinalIgnoreCase))
                    throw new TmsException("Fichier corrompu (empreinte SHA-256 différente). Réessaie plus tard.");
                progress?.Invoke("Installation…");
                return Packages.InstallZip(tmp, "bibliotheque");
            }
            finally { try { File.Delete(tmp); } catch { } }
        }

        public static void OpenSubmission(string id, string name, string version, string zip)
        {
            var title = Uri.EscapeDataString($"[Mod] {name} {version}");
            var url = $"https://github.com/{Settings.Repo}/issues/new?template=soumettre-un-mod.yml&title={title}&mod-id={Uri.EscapeDataString(id)}";
            Process.Start(url);
            if (zip != null) Process.Start("explorer.exe", "/select,\"" + zip + "\"");
        }
    }
}
