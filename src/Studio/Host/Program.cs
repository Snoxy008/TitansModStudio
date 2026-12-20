using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TMS.Studio
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => MainForm.Log("Plantage : " + e.ExceptionObject);
            Application.ThreadException += (s, e) => MainForm.Log("Erreur : " + e.Exception);

            int ci = Array.IndexOf(args, "--capture");
            if (ci >= 0 && ci + 1 < args.Length) { Capture(args[ci + 1], args.Skip(ci + 2).ToArray()); return; }

            // Une seule fenêtre à la fois
            using (var mutex = new Mutex(true, "TitansModStudio.SingleInstance", out bool first))
            {
                if (!first) { BringExistingToFront(); return; }
                Application.Run(new MainForm(args));
            }
        }

        private static void BringExistingToFront()
        {
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("TitansModStudio"))
                if (p.Id != System.Diagnostics.Process.GetCurrentProcess().Id && p.MainWindowHandle != IntPtr.Zero)
                {
                    ShowWindow(p.MainWindowHandle, 9);
                    SetForegroundWindow(p.MainWindowHandle);
                }
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);

        /// <summary>
        /// Mode test (sans fenêtre visible) : TitansModStudio.exe --capture &lt;dossier&gt; route[:js] ...
        /// Capture chaque page de l'interface dans un PNG.
        /// </summary>
        private static void Capture(string dir, string[] routes)
        {
            Directory.CreateDirectory(dir);
            MainForm.CaptureMode = true;
            var f = new MainForm(new string[0]) { StartPosition = FormStartPosition.Manual, Location = new Point(-30000, -30000), ShowInTaskbar = false, Size = new Size(1500, 920) };
            f.Shown += async (s, e) =>
            {
                try
                {
                    for (int i = 0; i < 100; i++) { await Task.Delay(200); try { if ((await f.Eval("window.__ready === true")) == "true") break; } catch { } }
                    int n = 0;
                    foreach (var r in routes)
                    {
                        var parts = r.Split(new[] { "::" }, 2, StringSplitOptions.None);
                        await f.Eval($"location.hash = {Newtonsoft.Json.JsonConvert.SerializeObject(parts[0])}");
                        await Task.Delay(2500);
                        if (parts.Length > 1) { await f.Eval(parts[1]); await Task.Delay(2500); }
                        await f.CapturePng(Path.Combine(dir, $"{n++:00}-{new string(parts[0].Where(char.IsLetterOrDigit).ToArray())}.png"));
                    }
                    File.WriteAllText(Path.Combine(dir, "console.txt"), await f.Eval("JSON.stringify(window.__errors || [])"));
                }
                catch (Exception ex) { File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString()); }
                f.Close();
            };
            Application.Run(f);
        }
    }
}
