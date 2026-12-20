using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TMS.Setup
{
    internal static class Program
    {
        // TitansModStudio-Setup.exe                         installation (fenêtre)
        // TitansModStudio-Setup.exe --update <zip> --dir <dossier> --game <jeu> --pid <pid> --relaunch
        // TitansModStudio-Setup.exe --uninstall
        // Options de test : --zip <paquet local> --install-dir <dossier> --game <jeu> --silent --no-shortcuts --no-registry
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            string Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            bool Has(string name) => args.Contains(name);

            if (Has("--uninstall")) { RunUninstall(); return 0; }
            if (Arg("--update") != null) { Application.Run(new SetupForm(SetupForm.Mode.Update, Arg("--update"), Arg("--dir"), Arg("--game"), Has("--relaunch"), int.TryParse(Arg("--pid"), out var pid) ? pid : 0)); return 0; }

            var form = new SetupForm(SetupForm.Mode.Install, Arg("--zip"), Arg("--install-dir"), Arg("--game"), true, 0)
            { Silent = Has("--silent"), NoShortcuts = Has("--no-shortcuts"), NoRegistry = Has("--no-registry") };
            Application.Run(form);
            return form.ExitCode;
        }

        private static void RunUninstall()
        {
            if (MessageBox.Show("Désinstaller Titans Mod Studio ?\n\nLes mods installés dans le jeu et tes projets sont conservés.", "Titans Mod Studio", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
            var dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            string game = null;
            try { var f = Path.Combine(Setup.DataDir, "game.path"); if (File.Exists(f)) game = File.ReadAllText(f).Trim(); } catch { }
            try { Setup.Uninstall(dir, game, s => { }); MessageBox.Show("Titans Mod Studio est désinstallé.", "Titans Mod Studio", MessageBoxButtons.OK, MessageBoxIcon.Information); }
            catch (Exception e) { MessageBox.Show("Erreur : " + e.Message, "Titans Mod Studio", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    /// <summary>Fenêtre d'installation et de mise à jour (thème sombre).</summary>
    public class SetupForm : Form
    {
        public enum Mode { Install, Update }

        private static readonly Color Bg = Color.FromArgb(18, 15, 24), Panel = Color.FromArgb(30, 26, 38), Line = Color.FromArgb(58, 52, 72), Txt = Color.FromArgb(236, 232, 244), Dim = Color.FromArgb(160, 152, 178), Accent = Color.FromArgb(224, 90, 214), Accent2 = Color.FromArgb(139, 92, 246);

        private readonly Mode mode;
        private readonly string zipArg, dirArg, gameArg;
        private readonly bool relaunch;
        private readonly int pid;
        public bool Silent, NoShortcuts, NoRegistry;
        public int ExitCode;

        private readonly TextBox gameBox = new TextBox();
        private readonly CheckBox desktop = new CheckBox { Text = "Créer un raccourci sur le Bureau", Checked = true, AutoSize = true };
        private readonly Label status = new Label { AutoSize = false };
        private readonly ProgressBarX bar = new ProgressBarX();
        private readonly Button main = new Button(), browse = new Button();
        private readonly Panel body = new Panel();
        private string installedDir;

        public SetupForm(Mode mode, string zip, string dir, string game, bool relaunch, int pid)
        {
            this.mode = mode; zipArg = zip; dirArg = dir; gameArg = game; this.relaunch = relaunch; this.pid = pid;
            Text = mode == Mode.Install ? "Installer Titans Mod Studio" : "Mise à jour de Titans Mod Studio";
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            ClientSize = new Size(620, mode == Mode.Install ? 420 : 230);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Bg; ForeColor = Txt; Font = new Font("Segoe UI", 10f);
            try { using (var s = typeof(SetupForm).Assembly.GetManifestResourceStream("app.ico")) Icon = new Icon(s); } catch { }
            DoubleBuffered = true;
            Build();
            Shown += async (s, e) => { if (mode == Mode.Update || Silent) await Run(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4); int c = ColorTranslator.ToWin32(Bg); DwmSetWindowAttribute(Handle, 35, ref c, 4); } catch { }
        }
        [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var br = new LinearGradientBrush(new Rectangle(0, 0, ClientSize.Width, 110), Color.FromArgb(70, Accent2), Color.FromArgb(0, Bg), 0f)) g.FillRectangle(br, 0, 0, ClientSize.Width, 110);
            // logo
            var r = new Rectangle(28, 26, 56, 56);
            using (var path = Round(r, 16)) using (var br = new LinearGradientBrush(r, Accent2, Accent, 45f)) g.FillPath(br, path);
            using (var w = new SolidBrush(Color.White)) { g.FillRectangle(w, 42, 40, 28, 7); g.FillRectangle(w, 52, 40, 8, 30); }
            TextRenderer.DrawText(g, "Titans Mod Studio", new Font("Segoe UI Semibold", 18f), new Point(98, 28), Txt);
            TextRenderer.DrawText(g, mode == Mode.Install ? "Créer, installer et partager des mods pour Titans Tamer" : "Installation de la nouvelle version…", Font, new Point(100, 62), Dim);
        }

        private static GraphicsPath Round(Rectangle r, int rad)
        {
            var p = new GraphicsPath(); int d = rad * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }

        private void Style(Button b, bool accent)
        {
            b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderColor = accent ? Accent : Line; b.FlatAppearance.BorderSize = accent ? 0 : 1;
            b.BackColor = accent ? Accent : Panel; b.ForeColor = Color.White; b.Cursor = Cursors.Hand;
            b.Font = new Font("Segoe UI Semibold", 10f);
        }

        private void Build()
        {
            body.SetBounds(28, 116, ClientSize.Width - 56, ClientSize.Height - 140);
            body.BackColor = Bg;
            Controls.Add(body);
            int y = 0;
            if (mode == Mode.Install)
            {
                var lbl = new Label { Text = "Dossier du jeu (là où se trouve « Titans Tamer.exe »)", AutoSize = true, ForeColor = Dim, Location = new Point(0, y) };
                body.Controls.Add(lbl); y += 26;
                gameBox.SetBounds(0, y, body.Width - 120, 30); gameBox.BackColor = Panel; gameBox.ForeColor = Txt; gameBox.BorderStyle = BorderStyle.FixedSingle;
                gameBox.Text = gameArg ?? Setup.DetectGame() ?? "";
                body.Controls.Add(gameBox);
                browse.Text = "Parcourir…"; browse.SetBounds(body.Width - 110, y - 1, 110, 32); Style(browse, false);
                browse.Click += (s, e) =>
                {
                    using (var d = new OpenFileDialog { Title = "Où est Titans Tamer.exe ?", Filter = "Titans Tamer|Titans Tamer.exe" })
                        if (d.ShowDialog(this) == DialogResult.OK) gameBox.Text = Path.GetDirectoryName(d.FileName);
                };
                body.Controls.Add(browse); y += 46;
                desktop.ForeColor = Txt; desktop.Location = new Point(0, y); body.Controls.Add(desktop); y += 34;
                var info = new Label { AutoSize = false, Size = new Size(body.Width, 44), Location = new Point(0, y), ForeColor = Dim,
                    Text = "Télécharge toujours la dernière version publiée sur GitHub. Installe aussi BepInEx dans le jeu s'il manque. Aucun droit administrateur nécessaire." };
                body.Controls.Add(info); y += 54;
            }
            status.SetBounds(0, y, body.Width, 24); status.ForeColor = Dim; status.Text = mode == Mode.Install ? "Prêt." : "Préparation…";
            body.Controls.Add(status); y += 30;
            bar.SetBounds(0, y, body.Width, 8); body.Controls.Add(bar); y += 26;
            if (mode == Mode.Install)
            {
                main.Text = "Installer"; main.SetBounds(body.Width - 160, y, 160, 40); Style(main, true);
                main.Click += async (s, e) => { if (installedDir != null) { Launch(); Close(); } else await Run(); };
                body.Controls.Add(main);
            }
        }

        public static readonly string LogFile = Path.Combine(Path.GetTempPath(), "TitansModStudio-setup.log");

        private void Log(string text)
        {
            if (InvokeRequired) { BeginInvoke((Action)(() => Log(text))); return; }
            try { File.AppendAllText(LogFile, $"[{DateTime.Now:HH:mm:ss}] {text}\r\n"); } catch { }
            status.Text = text;
        }

        private async Task Run()
        {
            main.Enabled = browse.Enabled = gameBox.Enabled = desktop.Enabled = false;
            try
            {
                string game = mode == Mode.Install ? gameBox.Text.Trim().Trim('"') : gameArg;
                if (mode == Mode.Install && !Setup.IsGameDir(game)) throw new Exception("Ce dossier ne contient pas « Titans Tamer.exe ». Choisis le dossier du jeu.");
                string dir = dirArg ?? Setup.DefaultInstallDir;

                if (mode == Mode.Update)
                {
                    Log("Fermeture de Titans Mod Studio…");
                    bar.Indeterminate = true;
                    await Task.Run(() => Setup.WaitForExit(pid));
                    var upVersion = ReadVersion(zipArg);
                    await Task.Run(() => Setup.InstallPackage(zipArg, dir, game, upVersion, Log));
                    try { File.Delete(zipArg); } catch { }
                    if (!NoRegistry) try { Setup.RegisterUninstall(dir, upVersion); } catch { }
                    Log("Mise à jour terminée !");
                    bar.Indeterminate = false; bar.Value = 100;
                    if (relaunch) Process.Start(Path.Combine(dir, "TitansModStudio.exe"), "--updated");
                    await Task.Delay(600);
                    Close();
                    return;
                }

                string zip = zipArg, version;
                if (zip == null)
                {
                    Log("Recherche de la dernière version sur GitHub…");
                    bar.Indeterminate = true;
                    var rel = await Setup.Latest();
                    version = rel.Version;
                    zip = Path.Combine(Path.GetTempPath(), "TitansModStudio-" + version + ".zip");
                    bar.Indeterminate = false;
                    await Setup.Download(rel.ZipUrl, zip, p => { Log($"Téléchargement de la version {version}… {p} %"); bar.Value = p; });
                }
                else version = ReadVersion(zip);

                bar.Indeterminate = true;
                await Setup.EnsureBepInEx(game, Log);
                await Task.Run(() => Setup.InstallPackage(zip, dir, game, version, Log));
                if (!NoShortcuts) { Log("Création des raccourcis…"); Setup.CreateShortcuts(dir, desktop.Checked); }
                if (!NoRegistry) Setup.RegisterUninstall(dir, version);
                if (zipArg == null) try { File.Delete(zip); } catch { }

                bar.Indeterminate = false; bar.Value = 100;
                installedDir = dir;
                Log($"✓ Titans Mod Studio {version} est installé. Il se mettra à jour tout seul.");
                main.Text = "Lancer le Studio"; main.Enabled = true;
                if (Silent) { ExitCode = 0; Close(); }
            }
            catch (Exception e)
            {
                bar.Indeterminate = false; bar.Value = 0;
                var msg = e is System.Net.Http.HttpRequestException ? "Connexion à GitHub impossible : vérifie ta connexion Internet. (" + e.Message + ")" : e.Message;
                Log("Erreur : " + msg);
                try { File.AppendAllText(LogFile, e + "\r\n"); } catch { }
                ExitCode = 1;
                if (Silent) { Console.Error.WriteLine(msg); Close(); return; }
                MessageBox.Show(this, msg, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                main.Enabled = browse.Enabled = gameBox.Enabled = desktop.Enabled = true;
                if (mode == Mode.Update) Close();
            }
        }

        private static string ReadVersion(string zip)
        {
            try
            {
                using (var z = System.IO.Compression.ZipFile.OpenRead(zip))
                {
                    var e = z.GetEntry("version.txt");
                    if (e != null) using (var r = new StreamReader(e.Open())) return r.ReadToEnd().Trim();
                }
            }
            catch { }
            return "0.0.0";
        }

        private void Launch()
        {
            try { Process.Start(Path.Combine(installedDir, "TitansModStudio.exe")); } catch { }
        }
    }

    /// <summary>Barre de progression plate (avec mode « en cours »).</summary>
    public class ProgressBarX : Control
    {
        private int value; private bool indet; private float phase;
        private readonly Timer timer = new Timer { Interval = 16 };
        public ProgressBarX() { DoubleBuffered = true; timer.Tick += (s, e) => { phase = (phase + 0.012f) % 1.4f; Invalidate(); }; }
        public int Value { get => value; set { this.value = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        public bool Indeterminate { get => indet; set { if (InvokeRequired) { BeginInvoke((Action)(() => Indeterminate = value)); return; } indet = value; timer.Enabled = value; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            using (var b = new SolidBrush(Color.FromArgb(40, 255, 255, 255))) g.FillRectangle(b, ClientRectangle);
            Rectangle r = indet ? new Rectangle((int)((phase - 0.4f) * Width), 0, (int)(Width * 0.4f), Height) : new Rectangle(0, 0, Width * value / 100, Height);
            if (r.Width <= 0) return;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(1, Width), Height), Color.FromArgb(139, 92, 246), Color.FromArgb(224, 90, 214), 0f)) g.FillRectangle(b, r);
        }
    }
}
