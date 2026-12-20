using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>Mises à jour de Titans Mod Studio depuis les releases GitHub (vérifiées à chaque lancement).</summary>
    public static class Updater
    {
        public const string StudioAsset = "TitansModStudio.zip";
        public const string SetupAsset = "TitansModStudio-Setup.exe";

        private static JObject latest;

        public static async Task<object> Check()
        {
            var json = await Util.Http.GetStringAsync($"https://api.github.com/repos/{Settings.Repo}/releases/latest");
            latest = JObject.Parse(json);
            var tag = (string)latest["tag_name"] ?? "";
            var v = Util.CleanVersion(tag);
            return new
            {
                current = Util.AppVersion,
                latest = v,
                available = Util.IsNewer(v, Util.AppVersion),
                notes = (string)latest["body"] ?? "",
                published = (string)latest["published_at"],
                url = (string)latest["html_url"],
            };
        }

        private static string AssetUrl(string name) =>
            ((JArray)latest?["assets"])?.OfType<JObject>().FirstOrDefault(a => (string)a["name"] == name)?["browser_download_url"]?.ToString();

        /// <summary>Télécharge la nouvelle version et passe la main à l'installeur (qui remplace les fichiers et relance le Studio).</summary>
        public static async Task Install(Action<string> progress)
        {
            if (latest == null) await Check();
            var zipUrl = AssetUrl(StudioAsset) ?? throw new TmsException("La release ne contient pas " + StudioAsset + ".");
            var dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            progress?.Invoke("Téléchargement de la mise à jour…");
            var zip = Path.Combine(Path.GetTempPath(), "TitansModStudio-update.zip");
            File.WriteAllBytes(zip, await Util.Http.GetByteArrayAsync(zipUrl));

            // L'installeur sert aussi de programme de mise à jour (il ne peut pas remplacer un exe qui tourne).
            var setup = Path.Combine(Path.GetTempPath(), SetupAsset);
            var setupUrl = AssetUrl(SetupAsset);
            if (setupUrl != null) File.WriteAllBytes(setup, await Util.Http.GetByteArrayAsync(setupUrl));
            else if (File.Exists(Path.Combine(dir, SetupAsset))) File.Copy(Path.Combine(dir, SetupAsset), setup, true);
            else throw new TmsException("Programme de mise à jour introuvable.");

            progress?.Invoke("Redémarrage…");
            var args = $"--update \"{zip}\" --dir \"{dir}\" --game \"{Settings.Current.GamePath}\" --pid {Process.GetCurrentProcess().Id} --relaunch";
            Process.Start(new ProcessStartInfo(setup, args) { UseShellExecute = true });
            System.Windows.Forms.Application.Exit();
        }
    }
}
