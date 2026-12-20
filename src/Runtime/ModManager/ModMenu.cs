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
        private static float BodyHeight => ModRegistry.NeedsRestart ? 492f : 560f;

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

            GUILayout.BeginArea(rect, Styles.Panel);
            DrawHeader();
            GUILayout.Space(10);
            GUILayout.BeginHorizontal();
            DrawList();
            GUILayout.Space(18);
            DrawDetails();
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
            GUILayout.Label($"{ModRegistry.Mods.Count} mod(s) installé(s) · {active} actif(s) · <b>{Plugin.OpenKey.Value}</b> pour ouvrir ce menu partout", Styles.MutedLabel);
            if (Tms.UpdateAvailable)
                GUILayout.Label(Color($"Titans Mod Studio {Tms.LatestVersion} est disponible : ouvre le Studio pour mettre à jour.", Styles.Yellow), Styles.MutedLabel);
            GUILayout.EndVertical();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("X", Styles.ButtonClose, GUILayout.Width(48), GUILayout.Height(48)))
                Defer(Close);
            GUILayout.EndHorizontal();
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
            GUILayout.Label(m.IsPackage ? $"Version {m.Version}" + (m.Author.Length > 0 ? " · par " + m.Author : "") + " · paquet Titans Mod Studio" : $"Version {m.Version} · {m.RelPath}", Styles.MutedLabel);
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
            if (ModRegistry.NeedsRestart)
            {
                GUILayout.BeginHorizontal(Styles.Banner);
                GUILayout.BeginVertical();
                GUILayout.Space(8);
                GUILayout.Label(Color("Des mods seront chargés au prochain lancement du jeu.", Styles.Yellow), Styles.Label);
                GUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("REDÉMARRER LE JEU", Styles.ButtonAccent, GUILayout.Width(250), GUILayout.Height(40)))
                    Defer(ModRegistry.RestartGame);
                GUILayout.EndHorizontal();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Ouvrir Titans Mod Studio", Styles.Button, GUILayout.Height(42)))
                Defer(() => { if (!Tms.OpenStudio()) ModRegistry.OpenModsFolder(); });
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
