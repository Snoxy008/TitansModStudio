using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BepInEx.Configuration;
using UnityEngine;
using UnityEngine.UI;

namespace ModManager
{
    /// <summary>La fenêtre du gestionnaire de mods (dessinée en IMGUI).</summary>
    internal static class ModMenu
    {
        private const float RefHeight = 1080f;
        private const float PanelW = 1240f, PanelH = 744f;

        // Hauteur de la zone liste/détails : plus petite quand le bandeau "redémarrer" est affiché.
        private static bool RestartBanner => ModRegistry.NeedsRestart || Library.NeedsRestart;
        private static float BodyHeight => (RestartBanner ? 440f : 508f) - (Tms.UpdateAvailable ? 44f : 0f);

        private static string tab = "installed";   // installed | library
        private static LibMod libSelected;
        private static Vector2 libScroll, libDetailScroll;

        public static bool IsOpen { get; private set; }
        public static bool IsCapturingKey => capturing != null;

        private static ModEntry selected;
        private static Vector2 listScroll, detailScroll;
        private static ConfigEntryBase capturing;
        private static readonly Dictionary<string, string> textBuffers = new Dictionary<string, string>();
        private static readonly List<Action> deferred = new List<Action>();

        private static GameObject blocker;
        private static float savedTimeScale = 1f;
        private static bool paused;

        // ------------------------------------------------------------------ ouverture

        public static void Toggle()
        {
            if (IsOpen) Close(); else Open();
        }

        public static void Open()
        {
            if (IsOpen) return;
            ModRegistry.Refresh();
            if (selected == null || !ModRegistry.Mods.Contains(selected))
                selected = ModRegistry.Mods.FirstOrDefault(m => !m.IsSelf) ?? ModRegistry.Mods.FirstOrDefault();
            else
                selected = ModRegistry.Mods.FirstOrDefault(m => m.RelPath == selected.RelPath);
            textBuffers.Clear();
            IsOpen = true;
            SetBlocker(true);

            if (Plugin.PauseWhenOpen.Value && Time.timeScale > 0f)
            {
                savedTimeScale = Time.timeScale;
                Time.timeScale = 0f;
                paused = true;
            }
        }

        public static void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            capturing = null;
            SetBlocker(false);
            if (paused)
            {
                if (Time.timeScale == 0f) Time.timeScale = savedTimeScale;
                paused = false;
            }
        }

        /// <summary>Calque uGUI plein écran : assombrit le jeu et bloque les clics derrière la fenêtre.</summary>
        private static void SetBlocker(bool on)
        {
            if (on && blocker == null)
            {
                blocker = new GameObject("ModManagerBlocker");
                UnityEngine.Object.DontDestroyOnLoad(blocker);
                var canvas = blocker.AddComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 32000;
                blocker.AddComponent<GraphicRaycaster>();
                var dim = new GameObject("Dim");
                dim.transform.SetParent(blocker.transform, false);
                var img = dim.AddComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0f); // invisible : sert seulement à bloquer les clics (l'assombrissement est dessiné en IMGUI)
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = rt.offsetMax = Vector2.zero;
            }
            if (blocker != null) blocker.SetActive(on);
        }

        private static void Defer(Action a) => deferred.Add(a);

        // ------------------------------------------------------------------ dessin

        public static void OnGUI()
        {
            if (!IsOpen) return;

            var ev = Event.current;
            // Les changements qui modifient la mise en page sont appliqués au début d'une frame.
            if (ev.type == EventType.Layout && deferred.Count > 0)
            {
                var list = deferred.ToArray();
                deferred.Clear();
                foreach (var a in list)
                {
                    try { a(); } catch (Exception e) { Plugin.Log.LogError(e); }
                }
            }

            // Capture d'une touche pour un réglage "touche"
            if (capturing != null && ev.type == EventType.KeyDown && ev.keyCode != KeyCode.None)
            {
                var entry = capturing;
                if (ev.keyCode != KeyCode.Escape) entry.BoxedValue = new KeyboardShortcut(ev.keyCode);
                capturing = null;
                ev.Use();
            }
            else if (capturing == null && ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
            {
                Defer(Close);
                ev.Use();
            }

            Styles.Ensure();
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Styles.Dim);

            float scale = Screen.height / RefHeight;
            var oldMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            float vw = Screen.width / scale;
            float w = Mathf.Min(PanelW, vw - 40f);
            var rect = new Rect((vw - w) / 2f, (RefHeight - PanelH) / 2f, w, PanelH);

            if (ev.type == EventType.Layout) Library.MainThreadTick();

            GUILayout.BeginArea(rect, Styles.Panel);
            DrawHeader();
            GUILayout.Space(8);
            DrawTabs();
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if (tab == "library") { DrawLibList(); GUILayout.Space(18); DrawLibDetails(); }
            else { DrawList(); GUILayout.Space(18); DrawDetails(); }
            GUILayout.EndHorizontal();
            GUILayout.Space(10);
            DrawFooter();
            GUILayout.EndArea();

            GUI.matrix = oldMatrix;
        }

        private static void DrawHeader()
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label("MODS", Styles.Header);
            GUILayout.Space(16);
            GUILayout.BeginVertical();
            GUILayout.Space(14);
            int active = ModRegistry.Mods.Count(m => m.State == ModState.Active);
            GUILayout.Label($"{ModRegistry.Mods.Count} installés, {active} actifs. <b>{Plugin.OpenKey.Value}</b> ouvre ce menu n'importe où.", Styles.MutedLabel);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", Styles.ButtonClose, GUILayout.Width(48), GUILayout.Height(48)))
                Defer(Close);
            GUILayout.EndHorizontal();
        }

        private static void DrawTabs()
        {
            if (Tms.UpdateAvailable)
            {
                GUILayout.BeginHorizontal(Styles.Banner, GUILayout.Height(40));
                GUILayout.Label($"<b>La version {Tms.LatestVersion} est sortie</b> (tu as la {Tms.InstalledVersion}). " + (Tms.UpdateState ?? ""), Styles.Label);
                GUILayout.FlexibleSpace();
                bool busy = Tms.UpdateState != null && !Tms.UpdateState.StartsWith("Erreur");
                GUI.enabled = !busy;
                if (GUILayout.Button(busy ? "Patiente…" : "Mettre à jour et redémarrer", Styles.ButtonAccent, GUILayout.Width(300), GUILayout.Height(34)))
                    Defer(Tms.InstallUpdateAsync);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Toggle(tab == "installed", "  Installés  ", tab == "installed" ? Styles.ButtonAccent : Styles.Button, GUILayout.Height(40), GUILayout.Width(190)) && tab != "installed")
                Defer(() => { tab = "installed"; ModRegistry.Refresh(); });
            GUILayout.Space(6);
            if (GUILayout.Toggle(tab == "library", "  Bibliothèque  ", tab == "library" ? Styles.ButtonAccent : Styles.Button, GUILayout.Height(40), GUILayout.Width(190)) && tab != "library")
                Defer(() => { tab = "library"; Library.FetchAsync(); });
            GUILayout.FlexibleSpace();
            if (tab == "library")
            {
                if (GUILayout.Button("Actualiser", Styles.Button, GUILayout.Height(40), GUILayout.Width(150))) Defer(() => Library.FetchAsync(true));
                if (GUILayout.Button("Publier un mod", Styles.Button, GUILayout.Height(40), GUILayout.Width(190)))
                    Defer(() => Application.OpenURL($"https://github.com/{Tms.Repo}/blob/main/CONTRIBUTING.md"));
            }
            GUILayout.EndHorizontal();
        }

        // ------------------------------------------------------------------ bibliothèque

        private static void DrawLibList()
        {
            GUILayout.BeginVertical(GUILayout.Width(400));
            libScroll = GUILayout.BeginScrollView(libScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(BodyHeight));
            var state = Library.State;
            if (state == "loading" || state == "idle") GUILayout.Label("Chargement de la bibliothèque…", Styles.MutedLabel);
            else if (state == "error") GUILayout.Label("Bibliothèque injoignable : vérifie ta connexion, puis « Actualiser ».\n" + Library.Error, Styles.MutedLabel);
            else if (Library.Mods.Count == 0) GUILayout.Label("La bibliothèque est vide pour l'instant.", Styles.MutedLabel);
            foreach (var m in Library.Mods)
            {
                bool isSel = m == libSelected;
                GUILayout.BeginVertical(isSel ? Styles.CardSelected : Styles.Card_);
                GUILayout.BeginHorizontal();
                var thumb = GUILayoutUtility.GetRect(56, 56, GUILayout.Width(56), GUILayout.Height(56));
                if (m.Thumb != null) GUI.DrawTexture(thumb, m.Thumb, ScaleMode.ScaleAndCrop);
                GUILayout.Space(10);
                GUILayout.BeginVertical();
                GUILayout.Label(m.Name, Styles.CardTitle, GUILayout.Width(280));
                GUILayout.Label(m.UpdateAvailable ? Color("Mise à jour disponible", Styles.Accent) : m.InstalledVersion != null ? Color("Installé", Styles.Green) : "par " + m.Author, Styles.Small);
                GUILayout.EndVertical();
                GUILayout.EndHorizontal();
                GUILayout.EndVertical();
                var r = GUILayoutUtility.GetLastRect();
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition) && !isSel)
                {
                    var target = m;
                    Defer(() => { libSelected = target; libDetailScroll = Vector2.zero; });
                    MenuButton.Sfx("ButtonClick");
                    Event.current.Use();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
            if (libSelected == null && Library.Mods.Count > 0 && Event.current.type == EventType.Layout) libSelected = Library.Mods[0];
        }

        private static void DrawLibDetails()
        {
            GUILayout.BeginVertical(Styles.Card_, GUILayout.ExpandWidth(true), GUILayout.Height(BodyHeight));
            var m = libSelected;
            if (m == null) { GUILayout.Label("Choisis un mod à gauche.", Styles.MutedLabel); GUILayout.EndVertical(); return; }
            GUILayout.BeginHorizontal();
            if (m.Thumb != null)
            {
                var r = GUILayoutUtility.GetRect(150, 150, GUILayout.Width(150), GUILayout.Height(150));
                GUI.DrawTexture(r, m.Thumb, ScaleMode.ScaleAndCrop);
                GUILayout.Space(16);
            }
            GUILayout.BeginVertical();
            GUILayout.Label(m.Name, Styles.Title);
            GUILayout.Label($"Version {m.Version}, par {m.Author}. Vérifié avant publication.", Styles.MutedLabel);
            var parts = new List<string>();
            if (m.Characters > 0) parts.Add(m.Characters + (m.Characters > 1 ? " personnages" : " personnage"));
            if (m.Skins > 0) parts.Add(m.Skins + (m.Skins > 1 ? " skins" : " skin"));
            if (m.Accessories > 0) parts.Add(m.Accessories + (m.Accessories > 1 ? " accessoires" : " accessoire"));
            if (m.HasCode) parts.Add("du code (relu et compilé par le mainteneur)");
            if (parts.Count > 0) GUILayout.Label("Contient " + string.Join(", ", parts) + ".", Styles.Small);
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            if (m.Busy != null && !m.Busy.StartsWith("Erreur"))
            {
                GUI.enabled = false;
                GUILayout.Button(m.Busy, Styles.ButtonAccent, GUILayout.Width(240), GUILayout.Height(44));
                GUI.enabled = true;
            }
            else if (m.InstalledVersion == null || m.UpdateAvailable)
            {
                if (GUILayout.Button(m.UpdateAvailable ? "Mettre à jour" : "Installer", Styles.ButtonAccent, GUILayout.Width(240), GUILayout.Height(44)))
                { var t = m; Defer(() => Library.InstallAsync(t)); MenuButton.Sfx("ButtonClick"); }
            }
            else GUILayout.Label(Color("Installé (version " + m.InstalledVersion + ")", Styles.Green), Styles.Label, GUILayout.Height(44));
            if (!string.IsNullOrEmpty(m.Source) && GUILayout.Button("Voir la source", Styles.Button, GUILayout.Width(170), GUILayout.Height(44)))
            { var url = m.Source; Defer(() => Application.OpenURL(url)); }
            GUILayout.EndHorizontal();
            if (m.Busy != null && m.Busy.StartsWith("Erreur")) GUILayout.Label(Color(m.Busy, Styles.Red), Styles.Small);
            GUILayout.EndVertical();
            GUILayout.EndHorizontal();
            GUILayout.Space(12);
            libDetailScroll = GUILayout.BeginScrollView(libDetailScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            var desc = new GUIStyle(Styles.Label) { wordWrap = true };
            GUILayout.Label(string.IsNullOrEmpty(m.Description) ? "Pas de description." : m.Description, desc);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static void DrawList()
        {
            GUILayout.BeginVertical(GUILayout.Width(400));
            listScroll = GUILayout.BeginScrollView(listScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar, GUILayout.Height(BodyHeight));
            foreach (var m in ModRegistry.Mods)
            {
                bool isSel = m == selected;
                var r = EditorCard(m, isSel);
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition) && !isSel)
                {
                    var target = m;
                    Defer(() => { selected = target; detailScroll = Vector2.zero; textBuffers.Clear(); capturing = null; });
                    MenuButton.Sfx("ButtonClick");
                    Event.current.Use();
                }
            }
            if (ModRegistry.Mods.Count == 0)
                GUILayout.Label("Aucun mod trouvé dans BepInEx\\plugins.", Styles.MutedLabel);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static Rect EditorCard(ModEntry m, bool isSel)
        {
            GUILayout.BeginVertical(isSel ? Styles.CardSelected : Styles.Card_);
            GUILayout.BeginHorizontal();
            GUILayout.Label(m.Name, Styles.CardTitle, GUILayout.Width(290));
            GUILayout.FlexibleSpace();
            GUILayout.Label("v" + m.Version, Styles.MutedLabel);
            GUILayout.EndHorizontal();
            GUILayout.Label((m.IsPackage ? Color("PAQUET  ", Styles.Accent) : "") + StateText(m), Styles.Small);
            GUILayout.EndVertical();
            return GUILayoutUtility.GetLastRect();
        }

        private static string StateText(ModEntry m)
        {
            if (m.IsSelf) return Color("● Toujours actif", Styles.Accent);
            switch (m.State)
            {
                case ModState.Active: return Color("● Activé", Styles.Green);
                case ModState.DisabledNow: return Color("● Désactivé", Styles.Red);
                case ModState.Disabled: return Color("● Désactivé", Styles.Red);
                case ModState.PendingEnable: return Color("● Activé au prochain lancement", Styles.Yellow);
            }
            return "";
        }

        private static void DrawDetails()
        {
            GUILayout.BeginVertical(Styles.Card_, GUILayout.ExpandWidth(true), GUILayout.Height(BodyHeight));
            var m = selected;
            if (m == null)
            {
                GUILayout.Label("Sélectionne un mod à gauche.", Styles.MutedLabel);
                GUILayout.EndVertical();
                return;
            }

            // En-tête du mod
            GUILayout.BeginHorizontal();
            GUILayout.BeginVertical();
            GUILayout.Label(m.Name, Styles.Title);
            GUILayout.Label(m.IsPackage ? $"Version {m.Version}" + (m.Author.Length > 0 ? ", par " + m.Author : "") : $"Version {m.Version}, fichier {m.RelPath}", Styles.MutedLabel);
            if (m.IsPackage && m.Description.Length > 0) GUILayout.Label(m.Description, Styles.Small);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (m.IsSelf)
            {
                GUILayout.Label(Color("Toujours actif", Styles.Accent), Styles.Label);
            }
            else
            {
                bool on = m.WantEnabled;
                if (GUILayout.Button(on ? "ACTIVÉ" : "DÉSACTIVÉ", on ? Styles.ButtonOn : Styles.ButtonOff, GUILayout.Width(170), GUILayout.Height(46)))
                {
                    var target = m;
                    Defer(() => { ModRegistry.SetEnabled(target, !target.WantEnabled); textBuffers.Clear(); });
                    MenuButton.Sfx("ButtonClick");
                }
            }
            GUILayout.EndHorizontal();

            string info = StateInfo(m);
            if (info != null)
            {
                GUILayout.Space(4);
                GUILayout.Label(info, Styles.MutedLabel);
            }

            GUILayout.Space(10);
            detailScroll = GUILayout.BeginScrollView(detailScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            DrawSettings(m);
            GUILayout.EndScrollView();
            GUILayout.EndVertical();
        }

        private static string StateInfo(ModEntry m)
        {
            if (m.IsSelf) return "C'est ce menu. Ses réglages sont ci-dessous.";
            if (m.IsPackage && m.State == ModState.DisabledNow) return "Désactivé : ses personnages, skins et accessoires disparaissent au prochain lancement du jeu.";
            if (m.IsPackage && m.State == ModState.PendingEnable) return "Redémarre le jeu pour charger ce paquet (bouton en bas).";
            switch (m.State)
            {
                case ModState.DisabledNow: return "Coupé tout de suite. Il sera complètement retiré au prochain lancement du jeu.";
                case ModState.Disabled: return "Ce mod n'est pas chargé.";
                case ModState.PendingEnable: return "Redémarre le jeu pour charger ce mod (bouton en bas). S'il reste dans cet état après un redémarrage, regarde BepInEx\\LogOutput.log.";
            }
            return null;
        }

        // ------------------------------------------------------------------ réglages

        private static void DrawSettings(ModEntry m)
        {
            var cfg = m.Loaded.FirstOrDefault(p => p.Instance != null)?.Instance.Config;
            if (cfg == null)
            {
                GUILayout.Label("Les réglages apparaissent quand le mod est chargé.", Styles.MutedLabel);
                return;
            }

            var entries = cfg.Keys.Select(k => cfg[k]).ToList();
            if (entries.Count == 0)
            {
                GUILayout.Label("Ce mod n'a pas de réglages.", Styles.MutedLabel);
                return;
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("RÉGLAGES", Styles.H2);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Valeurs par défaut", Styles.Button))
            {
                Defer(() =>
                {
                    foreach (var e in entries) e.BoxedValue = e.DefaultValue;
                    textBuffers.Clear();
                });
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6);

            foreach (var group in entries.GroupBy(e => e.Definition.Section))
            {
                GUILayout.Label(group.Key.ToUpperInvariant(), Styles.Section);
                foreach (var e in group) DrawEntry(e);
                GUILayout.Space(6);
            }
        }

        private static void DrawEntry(ConfigEntryBase e)
        {
            GUILayout.BeginVertical(Styles.Entry);
            GUILayout.BeginHorizontal();
            GUILayout.Label(e.Definition.Key, Styles.Label, GUILayout.Width(230));

            var t = e.SettingType;
            try
            {
                if (t == typeof(bool)) DrawBool(e);
                else if (t == typeof(KeyboardShortcut)) DrawKey(e);
                else if (t.IsEnum) DrawEnum(e, t);
                else if (IsNumber(t) && TryGetRange(e, out float min, out float max)) DrawSlider(e, t, min, max);
                else DrawText(e, t);
            }
            catch (Exception ex)
            {
                GUILayout.Label("(erreur : " + ex.Message + ")", Styles.MutedLabel);
            }

            GUILayout.EndHorizontal();
            var desc = e.Description?.Description;
            if (!string.IsNullOrEmpty(desc)) GUILayout.Label(desc, Styles.MutedLabel);
            GUILayout.EndVertical();
        }

        private static void DrawBool(ConfigEntryBase e)
        {
            bool v = (bool)e.BoxedValue;
            if (GUILayout.Button(v ? "OUI" : "NON", v ? Styles.ButtonOn : Styles.ButtonOff, GUILayout.Width(100)))
                e.BoxedValue = !v;
            GUILayout.FlexibleSpace();
        }

        private static void DrawKey(ConfigEntryBase e)
        {
            bool waiting = capturing == e;
            string label = waiting ? "Appuie sur une touche… (Échap = annuler)" : e.BoxedValue.ToString();
            if (GUILayout.Button(label, waiting ? Styles.ButtonAccent : Styles.Button, GUILayout.MinWidth(200)))
                capturing = waiting ? null : e;
            GUILayout.FlexibleSpace();
        }

        private static void DrawEnum(ConfigEntryBase e, Type t)
        {
            var values = Enum.GetValues(t);
            int i = Array.IndexOf(values, e.BoxedValue);
            int n = values.Length;
            if (GUILayout.Button("<", Styles.Button, GUILayout.Width(44))) i = (i - 1 + n) % n;
            GUILayout.Label(values.GetValue(Math.Max(i, 0)).ToString(), Styles.Label, GUILayout.MinWidth(140));
            if (GUILayout.Button(">", Styles.Button, GUILayout.Width(44))) i = (i + 1) % n;
            if (i >= 0 && !Equals(values.GetValue(i), e.BoxedValue)) e.BoxedValue = values.GetValue(i);
            GUILayout.FlexibleSpace();
        }

        private static void DrawSlider(ConfigEntryBase e, Type t, float min, float max)
        {
            float cur = Convert.ToSingle(e.BoxedValue, CultureInfo.InvariantCulture);
            GUILayout.BeginVertical();
            GUILayout.Space(9);
            float nv = GUILayout.HorizontalSlider(cur, min, max, Styles.Slider, Styles.Thumb, GUILayout.MinWidth(200));
            GUILayout.EndVertical();
            GUILayout.Label(Format(e.BoxedValue), Styles.Label, GUILayout.Width(70));

            if (!Mathf.Approximately(nv, cur))
            {
                bool isInt = t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte);
                if (isInt) nv = Mathf.Round(nv);
                else
                {
                    float step = (max - min) <= 5f ? 0.05f : 0.1f;
                    nv = Mathf.Round(nv / step) * step;
                }
                e.BoxedValue = Convert.ChangeType(nv, t, CultureInfo.InvariantCulture);
            }
        }

        private static void DrawText(ConfigEntryBase e, Type t)
        {
            string key = e.Definition.ToString();
            if (!textBuffers.TryGetValue(key, out var buf))
                buf = textBuffers[key] = TomlTypeConverter.ConvertToString(e.BoxedValue, t);

            string nv = GUILayout.TextField(buf, Styles.TextField, GUILayout.MinWidth(200));
            if (nv != buf)
            {
                textBuffers[key] = nv;
                try { e.BoxedValue = TomlTypeConverter.ConvertToValue(nv, t); }
                catch { /* valeur pas encore valide pendant la saisie */ }
            }
        }

        private static bool IsNumber(Type t) =>
            t == typeof(float) || t == typeof(double) || t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(decimal);

        private static bool TryGetRange(ConfigEntryBase e, out float min, out float max)
        {
            min = max = 0f;
            var av = e.Description?.AcceptableValues;
            if (av == null) return false;
            var pMin = av.GetType().GetProperty("MinValue");
            var pMax = av.GetType().GetProperty("MaxValue");
            if (pMin == null || pMax == null) return false;
            min = Convert.ToSingle(pMin.GetValue(av, null), CultureInfo.InvariantCulture);
            max = Convert.ToSingle(pMax.GetValue(av, null), CultureInfo.InvariantCulture);
            return max > min;
        }

        private static string Format(object v)
        {
            if (v is float f) return f.ToString("0.##", CultureInfo.InvariantCulture);
            if (v is double d) return d.ToString("0.##", CultureInfo.InvariantCulture);
            return Convert.ToString(v, CultureInfo.InvariantCulture);
        }

        // ------------------------------------------------------------------ bas de fenêtre

        private static void DrawFooter()
        {
            if (RestartBanner)
            {
                GUILayout.BeginHorizontal(Styles.Banner);
                GUILayout.BeginVertical();
                GUILayout.Space(8);
                GUILayout.Label("Les changements seront appliqués au prochain lancement du jeu.", Styles.Label);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("REDÉMARRER LE JEU", Styles.ButtonAccent, GUILayout.Width(250), GUILayout.Height(40)))
                    Defer(ModRegistry.RestartGame);
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Ouvrir le dossier des mods", Styles.Button, GUILayout.Height(42)))
                Defer(ModRegistry.OpenModsFolder);
            if (GUILayout.Button("Actualiser la liste", Styles.Button, GUILayout.Height(42)))
                Defer(() =>
                {
                    string sel = selected?.RelPath;
                    ModRegistry.Refresh();
                    selected = ModRegistry.Mods.FirstOrDefault(x => x.RelPath == sel) ?? ModRegistry.Mods.FirstOrDefault();
                    textBuffers.Clear();
                });
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("FERMER", Styles.ButtonAccent, GUILayout.Width(180), GUILayout.Height(42)))
                Defer(Close);
            GUILayout.EndHorizontal();
        }

        private static string Color(string text, Color c) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{text}</color>";
    }
}
