using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>
    /// Toutes les fonctions appelables depuis l'interface (web/js/api.js) : call("game.status", {...}).
    /// "ui" = s'exécute sur le thread de la fenêtre (boîtes de dialogue).
    /// </summary>
    public class Api
    {
        private readonly MainForm form;
        private readonly Dictionary<string, (bool ui, Func<JObject, Task<object>> fn)> methods = new Dictionary<string, (bool, Func<JObject, Task<object>>)>();

        public Api(MainForm form)
        {
            this.form = form;

            // ---- application
            Sync("app.info", p => new
            {
                version = Util.AppVersion, repo = Settings.Repo, settings = Settings.Current, dataDir = Util.DataRoot,
                projectsDir = Projects.Root, exportsDir = Projects.ExportsDir,
            });
            Sync("settings.set", p =>
            {
                var s = Settings.Current;
                if (p["author"] != null) s.Author = (string)p["author"];
                if (p["checkUpdates"] != null) s.CheckUpdates = (bool)p["checkUpdates"];
                if (p["reduceMotion"] != null) s.ReduceMotion = (bool)p["reduceMotion"];
                if (p["accent"] != null) s.Accent = (string)p["accent"];
                if (p["lastProject"] != null) s.LastProject = (string)p["lastProject"];
                if (p["projectsPath"] != null) { s.ProjectsPath = (string)p["projectsPath"]; form.MapFolders(); }
                s.Save();
                return s;
            });
            Ui("settings.pickProjects", p =>
            {
                using (var dlg = new FolderBrowserDialog { Description = "Dossier des projets", SelectedPath = Projects.Root })
                    return dlg.ShowDialog(form) == DialogResult.OK ? dlg.SelectedPath : null;
            });

            // ---- jeu
            Sync("game.status", p => Game.Status());
            Ui("game.pick", p =>
            {
                using (var dlg = new OpenFileDialog { Title = "Où est Titans Tamer.exe ?", Filter = "Titans Tamer|Titans Tamer.exe|Programmes|*.exe" })
                {
                    if (dlg.ShowDialog(form) != DialogResult.OK) return null;
                    var dir = Path.GetDirectoryName(dlg.FileName);
                    if (!Game.IsGameDir(dir)) throw new TmsException("Ce n'est pas le dossier de Titans Tamer.");
                    Settings.Current.GamePath = dir;
                    Settings.Current.Save();
                    form.MapFolders();
                    return Game.Status();
                }
            });
            Sync("game.launch", p => { Game.Launch(); return true; });
            Async("game.export", async p => await Game.ExportModels(m => form.Emit("progress", new { task = "export", message = m })));
            Async("game.repair", async p => { await Game.Repair(m => form.Emit("progress", new { task = "repair", message = m })); return Game.Status(); });
            Sync("game.openLog", p => { var f = Path.Combine(Game.BepInEx, "LogOutput.log"); if (File.Exists(f)) Process.Start("notepad.exe", "\"" + f + "\""); return true; });
            Sync("game.openFolder", p => { Process.Start("explorer.exe", "\"" + Game.Dir + "\""); return true; });

            // ---- mods installés
            Sync("mods.list", p => Packages.List());
            Sync("mods.toggle", p => { Packages.SetEnabled((string)p["id"], (bool)p["enabled"]); return true; });
            Sync("mods.togglePlugin", p => { Packages.SetPluginEnabled((string)p["file"], (bool)p["enabled"]); return true; });
            Sync("mods.uninstall", p => { Packages.Uninstall((string)p["id"]); return true; });
            Sync("mods.openFolder", p => { Process.Start("explorer.exe", "\"" + Packages.PackageDir((string)p["id"]) + "\""); return true; });
            Ui("mods.importZip", p =>
            {
                using (var dlg = new OpenFileDialog { Title = "Installer un mod (.zip)", Filter = "Mod Titans Mod Studio|*.zip" })
                    return dlg.ShowDialog(form) == DialogResult.OK ? Packages.InstallZip(dlg.FileName, "fichier") : null;
            });

            // ---- bibliothèque
            Async("library.fetch", async p =>
            {
                try { return await Library.Fetch(p["force"] != null && (bool)p["force"]); }
                catch (Exception e)
                {
                    var off = Library.Offline();
                    if (off == null) throw new TmsException("Bibliothèque injoignable (" + e.Message + ").");
                    return off;
                }
            });
            Async("library.install", async p => await Library.Install((string)p["id"], m => form.Emit("progress", new { task = "install", id = (string)p["id"], message = m })));

            // ---- projets
            Sync("projects.list", p => Projects.List());
            Sync("projects.openRoot", p => { System.Diagnostics.Process.Start("explorer.exe", "\"" + Projects.Root + "\""); return true; });
            Sync("projects.create", p => Projects.Create((string)p["name"], (string)p["author"], (string)p["template"]));
            Sync("projects.get", p => Projects.Get((string)p["id"]));
            Sync("projects.addItem", p => Projects.AddItem((string)p["id"], (string)p["kind"], (string)p["name"], (string)p["base"]));
            Sync("projects.readText", p => Projects.ReadText((string)p["id"], (string)p["path"]));
            Sync("projects.writeText", p => { Projects.WriteText((string)p["id"], (string)p["path"], (string)p["text"]); return true; });
            Sync("projects.writeImage", p => Projects.WriteImage((string)p["id"], (string)p["path"], (string)p["data"]));
            Sync("projects.delete", p => { Projects.Delete((string)p["id"], (string)p["path"]); return true; });
            Sync("projects.deleteProject", p => { Projects.DeleteProject((string)p["id"]); return true; });
            Sync("projects.openFolder", p => { Projects.OpenFolder((string)p["id"], (string)p["path"]); return true; });
            Sync("projects.compile", p => Projects.Compile((string)p["id"]));
            Sync("projects.test", p => Projects.Test((string)p["id"], p["launch"] != null && (bool)p["launch"]));
            Sync("projects.validate", p => Validator.Check(Projects.Dir((string)p["id"])));
            Sync("projects.export", p => { var z = Projects.Export((string)p["id"]); Process.Start("explorer.exe", "/select,\"" + z + "\""); return z; });
            Sync("projects.publish", p =>
            {
                var id = (string)p["id"];
                var z = Projects.Export(id);
                var m = JObject.Parse(File.ReadAllText(Path.Combine(Projects.Dir(id), "mod.json")));
                Library.OpenSubmission(id, (string)m["name"], (string)m["version"], z);
                return z;
            });
            Ui("files.pickImage", p =>
            {
                using (var dlg = new OpenFileDialog { Title = (string)p["title"] ?? "Choisir une image", Filter = "Images|*.png;*.jpg;*.jpeg;*.webp;*.bmp;*.gif" })
                {
                    if (dlg.ShowDialog(form) != DialogResult.OK) return null;
                    var ext = Path.GetExtension(dlg.FileName).ToLowerInvariant().TrimStart('.');
                    var mime = ext == "jpg" ? "jpeg" : ext;
                    return new { name = Path.GetFileName(dlg.FileName), data = $"data:image/{mime};base64," + Convert.ToBase64String(File.ReadAllBytes(dlg.FileName)) };
                }
            });

            // ---- code
            Async("code.symbols", async p => await Task.Run(() => (object)Compiler.Symbols()));

            // ---- mises à jour
            Async("update.check", async p => await Updater.Check());
            Async("update.install", async p => { await Updater.Install(m => form.Emit("progress", new { task = "update", message = m })); return true; });

            // ---- divers
            Sync("shell.open", p =>
            {
                var url = (string)p["url"] ?? "";
                if (!url.StartsWith("https://")) throw new TmsException("Lien refusé.");
                Process.Start(url);
                return true;
            });
        }

        private void Sync(string name, Func<JObject, object> fn) => methods[name] = (false, p => Task.Run(() => fn(p)));
        private void Ui(string name, Func<JObject, object> fn) => methods[name] = (true, p => Task.FromResult(fn(p)));
        private void Async(string name, Func<JObject, Task<object>> fn) => methods[name] = (false, fn);

        public async Task<object> Invoke(string method, JObject p)
        {
            if (!methods.TryGetValue(method, out var m)) throw new TmsException("Fonction inconnue : " + method);
            if (m.ui)
            {
                var tcs = new TaskCompletionSource<object>();
                form.BeginInvoke((Action)(async () =>
                {
                    try { tcs.SetResult(await m.fn(p ?? new JObject())); }
                    catch (Exception e) { tcs.SetException(e); }
                }));
                return await tcs.Task;
            }
            return await m.fn(p ?? new JObject());
        }
    }
}
