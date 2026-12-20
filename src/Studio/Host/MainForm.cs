using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace TMS.Studio
{
    /// <summary>Fenêtre : un WebView2 qui affiche web\index.html et relaie les appels vers Api.</summary>
    public class MainForm : Form
    {
        private readonly WebView2 web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.FromArgb(15, 13, 20) };
        private Api api;
        private readonly string[] args;
        public static bool CaptureMode;

        public MainForm(string[] args)
        {
            this.args = args;
            Text = "Titans Mod Studio";
            BackColor = Color.FromArgb(15, 13, 20);
            MinimumSize = new Size(1100, 700);
            Size = new Size(1500, 920);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            Controls.Add(web);
            Load += async (s, e) => await Init();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Barre de titre sombre et teintée (Windows 11)
            try
            {
                int dark = 1;
                DwmSetWindowAttribute(Handle, 20, ref dark, 4);
                int caption = ColorTranslator.ToWin32(Color.FromArgb(15, 13, 20));
                DwmSetWindowAttribute(Handle, 35, ref caption, 4);
                int text = ColorTranslator.ToWin32(Color.FromArgb(225, 220, 235));
                DwmSetWindowAttribute(Handle, 36, ref text, 4);
            }
            catch { }
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

        private async Task Init()
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Util.DataRoot, "WebView2"));
                await web.EnsureCoreWebView2Async(env);
            }
            catch (WebView2RuntimeNotFoundException)
            {
                MessageBox.Show(this, "Le composant Microsoft Edge WebView2 est nécessaire.\nIl va s'ouvrir dans ton navigateur : installe-le puis relance Titans Mod Studio.", "Titans Mod Studio", MessageBoxButtons.OK, MessageBoxIcon.Information);
                System.Diagnostics.Process.Start("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
                Close();
                return;
            }

            var core = web.CoreWebView2;
            var s = core.Settings;
            s.AreDevToolsEnabled = Array.IndexOf(args, "--devtools") >= 0;
            s.AreDefaultContextMenusEnabled = s.AreDevToolsEnabled;
            s.IsStatusBarEnabled = false;
            s.IsZoomControlEnabled = false;
            s.AreBrowserAcceleratorKeysEnabled = s.AreDevToolsEnabled;

            var webDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "web");
            core.SetVirtualHostNameToFolderMapping("app.tms", webDir, CoreWebView2HostResourceAccessKind.Allow);
            MapFolders();

            // Liens externes : navigateur par défaut
            core.NewWindowRequested += (o, e) => { e.Handled = true; if (e.Uri.StartsWith("https://")) System.Diagnostics.Process.Start(e.Uri); };
            core.NavigationStarting += (o, e) =>
            {
                if (!e.Uri.StartsWith("https://app.tms/")) { e.Cancel = true; if (e.Uri.StartsWith("https://")) System.Diagnostics.Process.Start(e.Uri); }
            };

            api = new Api(this);
            core.WebMessageReceived += OnMessage;
            core.Navigate("https://app.tms/index.html" + (Array.IndexOf(args, "--updated") >= 0 ? "?updated=1" : "") + (CaptureMode ? "#capture" : ""));
        }

        /// <summary>Dossiers du jeu et des projets servis à l'interface (images, export).</summary>
        public void MapFolders()
        {
            if (InvokeRequired) { BeginInvoke((Action)MapFolders); return; }
            var core = web.CoreWebView2;
            if (core == null) return;
            try { core.ClearVirtualHostNameToFolderMapping("game.tms"); } catch { }
            try { core.ClearVirtualHostNameToFolderMapping("proj.tms"); } catch { }
            if (Game.Found)
            {
                Directory.CreateDirectory(Game.TmsRoot);
                core.SetVirtualHostNameToFolderMapping("game.tms", Game.TmsRoot, CoreWebView2HostResourceAccessKind.Allow);
            }
            core.SetVirtualHostNameToFolderMapping("proj.tms", Projects.Root, CoreWebView2HostResourceAccessKind.Allow);
        }

        private async void OnMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            JObject msg;
            try { msg = JObject.Parse(e.WebMessageAsJson); } catch { return; }
            var id = msg["id"];
            string method = (string)msg["method"];
            object result = null;
            string error = null;
            try { result = await api.Invoke(method, msg["params"] as JObject); }
            catch (Exception ex)
            {
                var inner = ex is AggregateException ae && ae.InnerException != null ? ae.InnerException : ex;
                error = inner is TmsException ? inner.Message : inner.GetType().Name + " : " + inner.Message;
                if (!(inner is TmsException)) Log("Erreur " + method + " : " + inner);
            }
            Post(new { id, result, error });
        }

        /// <summary>Événement envoyé à l'interface (progression d'une tâche, etc.).</summary>
        public void Emit(string name, object data) => Post(new { @event = name, data });

        private void Post(object o)
        {
            var json = JsonConvert.SerializeObject(o);
            if (InvokeRequired) BeginInvoke((Action)(() => web.CoreWebView2?.PostWebMessageAsJson(json)));
            else web.CoreWebView2?.PostWebMessageAsJson(json);
        }

        public static void Log(string text)
        {
            try { File.AppendAllText(Path.Combine(Util.DataRoot, "studio.log"), $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {text}\r\n"); } catch { }
        }

        /// <summary>Mode test : capture l'interface dans un PNG (sans montrer la fenêtre).</summary>
        public async Task<bool> CapturePng(string path)
        {
            using (var fs = File.Create(path))
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            return true;
        }

        public Task<string> Eval(string js) => web.CoreWebView2.ExecuteScriptAsync(js);
    }
}
