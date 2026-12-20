using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Newtonsoft.Json;

namespace TMS.Studio
{
    /// <summary>
    /// Compile le code C# d'un mod (src\*.cs) en plugin BepInEx, avec Roslyn intégré :
    /// pas besoin du SDK .NET ni de Visual Studio chez le joueur.
    /// </summary>
    public static class Compiler
    {
        public class Diag
        {
            public string file, severity, id, message;
            public int line, col, endLine, endCol;
        }

        public class Result
        {
            public bool ok;
            public string output;
            public List<Diag> diagnostics = new List<Diag>();
            public long ms;
        }

        private static List<MetadataReference> refs;
        private static string refsFor;

        /// <summary>DLL du jeu + BepInEx (lues dans le dossier du jeu, jamais distribuées).</summary>
        public static List<MetadataReference> References()
        {
            if (!Game.Found) throw new TmsException("Jeu introuvable : impossible de compiler sans ses DLL.");
            if (refs != null && refsFor == Game.Dir) return refs;
            var list = new List<MetadataReference>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            void Add(string dir, string pattern)
            {
                if (!Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir, pattern))
                {
                    var name = Path.GetFileNameWithoutExtension(f);
                    if (Excluded.Contains(name) || !seen.Add(name) || !IsManaged(f)) continue;
                    list.Add(MetadataReference.CreateFromFile(f));
                }
            }
            Add(Game.ManagedDir, "*.dll");
            Add(Path.Combine(Game.BepInEx, "core"), "*.dll");
            refs = list;
            refsFor = Game.Dir;
            return refs;
        }

        // Copies de compatibilité de BepInEx qui doublonnent Harmony / Cecil
        private static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "0Harmony20", "BepInEx.Harmony", "HarmonyXInterop" };

        private static bool IsManaged(string file)
        {
            try
            {
                using (var s = File.OpenRead(file))
                using (var pe = new PEReader(s))
                    return pe.HasMetadata;
            }
            catch { return false; }
        }

        public static Result Compile(string projectDir, string assemblyName, string outputDll)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var res = new Result();
            var src = Path.Combine(projectDir, "src");
            var files = Directory.Exists(src) ? Directory.GetFiles(src, "*.cs", SearchOption.AllDirectories) : new string[0];
            if (files.Length == 0) { res.ok = true; res.diagnostics.Add(new Diag { severity = "info", message = "Pas de code dans ce mod (dossier src vide)." }); return res; }

            var parse = new CSharpParseOptions(LanguageVersion.CSharp9);
            var trees = files.Select(f => CSharpSyntaxTree.ParseText(Microsoft.CodeAnalysis.Text.SourceText.From(File.ReadAllText(f), System.Text.Encoding.UTF8), parse, path: Util.Relative(projectDir, f).Replace('\\', '/'))).ToList();
            var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, optimizationLevel: OptimizationLevel.Release, allowUnsafe: false,
                specificDiagnosticOptions: new Dictionary<string, ReportDiagnostic>
                {
                    ["CS1701"] = ReportDiagnostic.Suppress, ["CS1702"] = ReportDiagnostic.Suppress, // versions de netstandard
                    ["CS0618"] = ReportDiagnostic.Warn,
                });
            var comp = CSharpCompilation.Create(assemblyName, trees, References(), options);

            Directory.CreateDirectory(Path.GetDirectoryName(outputDll));
            var tmp = outputDll + ".tmp";
            using (var fs = File.Create(tmp))
            {
                var emit = comp.Emit(fs, options: new Microsoft.CodeAnalysis.Emit.EmitOptions(debugInformationFormat: Microsoft.CodeAnalysis.Emit.DebugInformationFormat.Embedded));
                res.ok = emit.Success;
                foreach (var d in emit.Diagnostics.Where(d => d.Severity >= DiagnosticSeverity.Warning).OrderByDescending(d => d.Severity))
                {
                    var span = d.Location.GetMappedLineSpan();
                    res.diagnostics.Add(new Diag
                    {
                        file = span.Path, severity = d.Severity == DiagnosticSeverity.Error ? "error" : "warning", id = d.Id, message = d.GetMessage(System.Globalization.CultureInfo.GetCultureInfo("fr-FR")),
                        line = span.StartLinePosition.Line + 1, col = span.StartLinePosition.Character + 1,
                        endLine = span.EndLinePosition.Line + 1, endCol = span.EndLinePosition.Character + 1,
                    });
                }
            }
            if (res.ok)
            {
                // le code doit contenir un plugin BepInEx, sinon le jeu ne le chargera pas
                bool hasPlugin = trees.Any(t => t.GetText().ToString().Contains("BepInPlugin"));
                if (!hasPlugin) res.diagnostics.Insert(0, new Diag { severity = "warning", message = "Aucune classe [BepInPlugin] : le jeu ne chargera pas ce code." });
                Util.MoveFile(tmp, outputDll);
                res.output = outputDll;
            }
            else File.Delete(tmp);
            res.ms = sw.ElapsedMilliseconds;
            return res;
        }

        // ------------------------------------------------------------------ symboles (autocomplétion)

        private static string symbolsJson;

        /// <summary>Types et membres du jeu, de Unity, de BepInEx et Harmony pour l'autocomplétion de l'éditeur.</summary>
        public static string Symbols()
        {
            if (symbolsJson != null) return symbolsJson;
            var cache = Path.Combine(Util.DataRoot, "symbols-" + Util.AppVersion + ".json");
            var asmFile = Path.Combine(Game.ManagedDir, "Assembly-CSharp.dll");
            if (File.Exists(cache) && File.Exists(asmFile) && File.GetLastWriteTimeUtc(cache) > File.GetLastWriteTimeUtc(asmFile))
                return symbolsJson = File.ReadAllText(cache);

            var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Assembly-CSharp", "UnityEngine.CoreModule", "UnityEngine.IMGUIModule", "UnityEngine.InputLegacyModule", "UnityEngine.UI", "Unity.TextMeshPro", "BepInEx", "0Harmony", "UnityEngine.AudioModule", "UnityEngine.UIModule" };
            var comp = CSharpCompilation.Create("symbols", references: References());
            var types = new List<object>();
            foreach (var r in comp.References)
            {
                if (!(comp.GetAssemblyOrModuleSymbol(r) is IAssemblySymbol asm) || !wanted.Contains(asm.Name)) continue;
                bool game = asm.Name == "Assembly-CSharp";
                foreach (var t in AllTypes(asm.GlobalNamespace))
                {
                    if (!game && t.DeclaredAccessibility != Accessibility.Public) continue;
                    if (t.Name.StartsWith("<") || t.Name.Length == 0) continue;
                    var members = t.GetMembers()
                        .Where(m => !m.IsImplicitlyDeclared && !m.Name.StartsWith("<") && !m.Name.StartsWith("get_") && !m.Name.StartsWith("set_") && !m.Name.StartsWith("add_") && !m.Name.StartsWith("remove_") && m.Name != ".ctor" && m.Name != ".cctor")
                        .Where(m => game || m.DeclaredAccessibility == Accessibility.Public)
                        .Take(400)
                        .Select(m => new
                        {
                            n = m.Name,
                            k = m.Kind == SymbolKind.Method ? "m" : m.Kind == SymbolKind.Property ? "p" : m.Kind == SymbolKind.Field ? "f" : m.Kind == SymbolKind.Event ? "e" : "o",
                            s = m.IsStatic ? 1 : 0,
                            a = m.DeclaredAccessibility == Accessibility.Public ? 1 : 0,
                            d = m.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat),
                        }).ToList();
                    types.Add(new { n = t.Name, ns = t.ContainingNamespace?.IsGlobalNamespace == false ? t.ContainingNamespace.ToDisplayString() : "", k = t.TypeKind.ToString().ToLowerInvariant(), asm = asm.Name, g = game ? 1 : 0, m = members });
                }
            }
            symbolsJson = JsonConvert.SerializeObject(types);
            try { File.WriteAllText(cache, symbolsJson); } catch { }
            return symbolsJson;
        }

        private static IEnumerable<INamedTypeSymbol> AllTypes(INamespaceSymbol ns)
        {
            foreach (var t in ns.GetTypeMembers())
            {
                yield return t;
                foreach (var n in t.GetTypeMembers()) yield return n;
            }
            foreach (var sub in ns.GetNamespaceMembers())
                foreach (var t in AllTypes(sub)) yield return t;
        }
    }
}
