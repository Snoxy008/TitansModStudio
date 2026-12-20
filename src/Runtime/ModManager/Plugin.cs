using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace ModManager
{
    /// <summary>
    /// Gestionnaire de mods : ajoute un bouton MODS au menu principal
    /// et une fenêtre pour activer/désactiver et régler chaque mod.
    /// </summary>
    [BepInPlugin(Guid, "TMS · Gestionnaire de mods", Version)]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "snoxy.titanstamer.modmanager";
        public const string Version = "3.0.1";

        internal static Plugin Instance;
        internal static ManualLogSource Log;

        internal static ConfigEntry<KeyboardShortcut> OpenKey;
        internal static ConfigEntry<bool> PauseWhenOpen;

        // IMPORTANT (Unity 6.5) : pas de Start() ni de coroutine ici, BepInEx charge
        // les mods avant que le moteur soit prêt. Awake ne fait que du "pur C#".
        private void Awake()
        {
            Instance = this;
            Log = Logger;

            OpenKey = Config.Bind("General", "ToucheOuvrir", new KeyboardShortcut(KeyCode.F10),
                "Ouvre/ferme le gestionnaire de mods depuis n'importe où dans le jeu.");
            PauseWhenOpen = Config.Bind("General", "PauseQuandOuvert", true,
                "Met le jeu en pause pendant que le gestionnaire est ouvert.");

            new Harmony(Guid).PatchAll();
            Tms.CheckForUpdatesAsync();
            Log.LogInfo("Gestionnaire de mods prêt (bouton MODS dans le menu, ou " + OpenKey.Value + ").");
        }

        private void Update()
        {
            if (Tms.RestartReady) Tms.ApplyUpdateAndRestart();
            if (!ModMenu.IsCapturingKey && OpenKey.Value.IsDown())
                ModMenu.Toggle();
        }

        private float updateToastUntil = -1;
        private GUIStyle toastStyle;

        private void OnGUI()
        {
            ModMenu.OnGUI();

            // Petit bandeau au lancement quand une nouvelle version existe
            if (Tms.UpdateAvailable && updateToastUntil < 0) updateToastUntil = Time.realtimeSinceStartup + 12f;
            if (updateToastUntil > 0 && Time.realtimeSinceStartup < updateToastUntil && !ModMenu.IsOpen)
            {
                if (toastStyle == null)
                {
                    var bg = new Texture2D(1, 1);
                    bg.SetPixel(0, 0, new Color(0.12f, 0.08f, 0.16f, 0.92f));
                    bg.Apply();
                    toastStyle = new GUIStyle(GUI.skin.box) { fontSize = 18, richText = true, wordWrap = true, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 18, 12, 12) };
                    toastStyle.normal.background = bg;
                    toastStyle.normal.textColor = Color.white;
                }
                var r = new Rect(Screen.width - 520, 20, 500, 74);
                GUI.Box(r, $"<b>Mise à jour disponible : version {Tms.LatestVersion}</b>\nClique ici ou ouvre le menu MODS pour l'installer.", toastStyle);
                if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition)) { updateToastUntil = 0; ModMenu.Open(); }
            }
        }
    }
}
