using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualBasic.FileIO;

namespace TMS.Studio
{
    public class TmsException : Exception
    {
        public TmsException(string message) : base(message) { }
    }

    public static class Util
    {
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static string AppVersion
        {
            get
            {
                var v = typeof(Util).Assembly.GetName().Version;
                return $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }

        private static HttpClient http;
        public static HttpClient Http
        {
            get
            {
                if (http != null) return http;
                System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                http = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("TitansModStudio/" + AppVersion);
                return http;
            }
        }

        /// <summary>Chemin relatif (Path.GetRelativePath n'existe pas en .NET Framework).</summary>
        public static string Relative(string root, string path)
        {
            root = Path.GetFullPath(root).TrimEnd('\\', '/') + "\\";
            path = Path.GetFullPath(path);
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? path.Substring(root.Length) : path;
        }

        /// <summary>Résout un chemin relatif en refusant de sortir du dossier racine.</summary>
        public static string Inside(string root, string rel)
        {
            if (string.IsNullOrWhiteSpace(rel)) throw new TmsException("Chemin vide.");
            rel = rel.Replace('/', '\\').TrimStart('\\');
            var full = Path.GetFullPath(Path.Combine(root, rel));
            var r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            if (!full.StartsWith(r, StringComparison.OrdinalIgnoreCase)) throw new TmsException("Chemin interdit : " + rel);
            return full;
        }

        public static void WriteAllText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text, Utf8);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static void WriteAllBytes(string path, byte[] bytes)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var tmp = path + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }

        public static void MoveFile(string src, string dst)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dst));
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(src, dst);
        }

        public static void CopyDirectory(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src, "*", System.IO.SearchOption.AllDirectories))
            {
                var target = Path.Combine(dst, Relative(src, f));
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.Copy(f, target, true);
            }
        }

        /// <summary>Supprime en passant par la corbeille (récupérable).</summary>
        public static void Recycle(string path)
        {
            if (Directory.Exists(path)) FileSystem.DeleteDirectory(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
            else if (File.Exists(path)) FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
        }

        /// <summary>Identifiant de mod : minuscules, chiffres, points, tirets (ex: "pseudo.mon-mod").</summary>
        public static readonly Regex IdRegex = new Regex(@"^[a-z0-9][a-z0-9._-]{2,63}$");

        public static string MakeId(string author, string name)
        {
            string Slug(string s)
            {
                var norm = (s ?? "").Normalize(NormalizationForm.FormD);
                var sb = new StringBuilder();
                foreach (var c in norm)
                {
                    if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                    var ch = char.ToLowerInvariant(c);
                    if (ch >= 'a' && ch <= 'z' || ch >= '0' && ch <= '9') sb.Append(ch);
                    else if (sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
                }
                return sb.ToString().Trim('-');
            }
            var a = Slug(author); var n = Slug(name);
            var id = (a.Length > 0 ? a + "." : "") + (n.Length > 0 ? n : "mod");
            return id.Length > 64 ? id.Substring(0, 64).TrimEnd('-', '.') : id;
        }

        /// <summary>Nom de dossier lisible sans accents (ex: "Chapeau de fête" -> "ChapeauDeFete").</summary>
        public static string FolderName(string name)
        {
            var norm = (name ?? "").Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder();
            bool up = true;
            foreach (var ch in norm)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (char.IsLetterOrDigit(ch) && ch < 128) { sb.Append(up ? char.ToUpperInvariant(ch) : ch); up = false; }
                else up = true;
            }
            return sb.Length == 0 ? "Element" : sb.ToString();
        }

        public static bool IsNewer(string a, string b)
        {
            Version va, vb;
            return Version.TryParse(CleanVersion(a), out va) && Version.TryParse(CleanVersion(b), out vb) && va > vb;
        }

        public static string CleanVersion(string v)
        {
            v = (v ?? "").Trim().TrimStart('v', 'V');
            int i = v.IndexOfAny(new[] { '-', '+', ' ' });
            if (i > 0) v = v.Substring(0, i);
            if (v.Count(c => c == '.') == 0) v += ".0";
            return v;
        }

        public static string Sha256(string file)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var s = File.OpenRead(file))
                return string.Concat(sha.ComputeHash(s).Select(b => b.ToString("x2")));
        }

        public static string DataRoot
        {
            get
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TitansModStudio");
                Directory.CreateDirectory(d);
                return d;
            }
        }
    }
}
