using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CustomContent
{
    /// <summary>
    /// Contenu perso : nouveaux personnages, skins (vêtements/sprites remplacés) et accessoires,
    /// chargés depuis BepInEx\CustomContent. Voir le README de ce dossier.
    /// </summary>
    [BepInPlugin(Guid, "TMS · Contenu (persos, skins, accessoires)", "3.0.1")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "snoxy.titanstamer.customcontent";

        internal static Plugin Instance;
        internal static ManualLogSource Log;
        internal static ConfigEntry<KeyboardShortcut> ExportKey;

        private bool started;
        private string toast;
        private float toastUntil;

        // Unity 6.5 : Awake = seulement config + Harmony. Le reste au premier Update.
        private void Awake()
        {
            Instance = this;
            Log = Logger;
            ExportKey = Config.Bind("General", "ToucheExport", new KeyboardShortcut(KeyCode.F11),
                "Exporte en PNG les sprites de l'écran en cours dans BepInEx\\TMS\\export (modèles pour Titans Mod Studio).");
            new Harmony(Guid).PatchAll();
        }

        private void Update()
        {
            if (!started)
            {
                started = true;
                ContentDb.EnsureLoaded();
                SpriteSwap.RebuildActive();
                SceneManager.sceneLoaded += OnSceneLoaded;
                if (Environment.GetCommandLineArgs().Any(a => a.Equals("--cc-export-all", StringComparison.OrdinalIgnoreCase)))
                    ExportAll.Begin();
            }

            ExportAll.Tick();

            if (ExportKey.Value.IsDown())
            {
                var dir = ExportCurrentScene();
                Toast("Sprites exportés dans " + dir);
            }
        }

        private void LateUpdate()
        {
            if (ExportAll.Running) return;
            try
            {
                SpriteSwap.Tick();
                NameReplacer.Tick();
            }
            catch (Exception e) { Log.LogError(e); }
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Retour au menu : plus de perso custom actif.
            if (scene.name == "TitansMainMenu") SpriteSwap.ActiveCharacter = null;
            // Perso custom choisi mais autre scène chargée : on l'oublie.
            else if (SpriteSwap.ActiveCharacter != null &&
                     !scene.name.Equals("Titans" + SpriteSwap.ActiveCharacter.Def.@base, StringComparison.OrdinalIgnoreCase))
                SpriteSwap.ActiveCharacter = null;

            SpriteSwap.RebuildActive();
            SpriteSwap.InvalidateSceneLists();
        }

        internal static string ExportCurrentScene()
        {
            // Export sans les remplacements, pour avoir les sprites d'origine.
            var saved = SpriteSwap.ActiveCharacter;
            SpriteSwap.ActiveCharacter = null;
            ExportAll.SuspendSkins = true;
            SpriteSwap.RebuildActive();
            SpriteSwap.Tick();
            string dir;
            try { dir = Exporter.ExportScene(SceneManager.GetActiveScene()); }
            finally
            {
                ExportAll.SuspendSkins = false;
                SpriteSwap.ActiveCharacter = saved;
                SpriteSwap.RebuildActive();
            }
            return dir;
        }

        internal void Toast(string text)
        {
            toast = text;
            toastUntil = Time.unscaledTime + 4f;
        }

        private GUIStyle toastStyle;

        private void OnGUI()
        {
            if (toast == null || Time.unscaledTime > toastUntil) return;
            if (toastStyle == null)
            {
                toastStyle = new GUIStyle(GUI.skin.box) { fontSize = Mathf.RoundToInt(Screen.height / 45f), wordWrap = true, alignment = TextAnchor.MiddleCenter };
                toastStyle.normal.textColor = Color.white;
            }
            GUI.Box(new Rect(Screen.width * 0.2f, Screen.height * 0.04f, Screen.width * 0.6f, Screen.height * 0.07f), toast, toastStyle);
        }
    }

    /// <summary>
    /// Mode "--cc-export-all" : le jeu (lancé sans fenêtre) charge chaque scène, exporte tout, puis se ferme.
    /// </summary>
    internal static class ExportAll
    {
        public static bool Running;
        public static bool SuspendSkins;
        private static readonly Queue<string> scenes = new Queue<string>();
        private static float next;
        private static string waitingFor;

        public static void Begin()
        {
            Running = true;
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
            {
                var path = UnityEngine.SceneManagement.SceneUtility.GetScenePathByBuildIndex(i);
                scenes.Enqueue(System.IO.Path.GetFileNameWithoutExtension(path));
            }
            Plugin.Log.LogInfo("Export de toutes les scènes : " + string.Join(", ", scenes));
            next = Time.realtimeSinceStartup + 3f;
            waitingFor = SceneManager.GetActiveScene().name;
        }

        public static void Tick()
        {
            if (!Running || Time.realtimeSinceStartup < next) return;
            next = Time.realtimeSinceStartup + 3f;
            AudioListener.pause = true;

            if (waitingFor != null)
            {
                if (SceneManager.GetActiveScene().name != waitingFor) return; // pas encore chargée
                try { Plugin.ExportCurrentScene(); }
                catch (Exception e) { Plugin.Log.LogError("Export de " + waitingFor + " : " + e); }
                waitingFor = null;
            }

            while (scenes.Count > 0 && scenes.Peek() == SceneManager.GetActiveScene().name && System.IO.Directory.Exists(System.IO.Path.Combine(ContentDb.ExportRoot, scenes.Peek())))
                scenes.Dequeue(); // déjà fait

            if (scenes.Count == 0)
            {
                Plugin.Log.LogInfo("Export terminé : " + ContentDb.ExportRoot);
                Running = false;
                Application.Quit();
                return;
            }
            waitingFor = scenes.Dequeue();
            Plugin.Log.LogInfo("Chargement de " + waitingFor + "...");
            SceneManager.LoadScene(waitingFor);
            next = Time.realtimeSinceStartup + 4f;
        }
    }
}
