using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace GameSpeed
{
    /// <summary>
    /// MOD D'EXEMPLE : change la vitesse du jeu.
    ///
    /// Ce qu'il montre :
    ///  - des réglages (Config.Bind) qui apparaissent tout seuls dans le menu MODS
    ///    (curseur pour un nombre avec une plage, OUI/NON pour un bool, touche pour un raccourci)
    ///  - la lecture du clavier dans Update()
    ///  - un petit affichage à l'écran avec OnGUI()
    ///  - OnDisable() pour tout remettre en ordre quand on désactive le mod depuis le menu MODS
    /// </summary>
    [BepInPlugin("snoxy.titanstamer.gamespeed", "Vitesse du jeu", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        private ConfigEntry<float> speed;
        private ConfigEntry<KeyboardShortcut> fasterKey;
        private ConfigEntry<KeyboardShortcut> slowerKey;
        private ConfigEntry<KeyboardShortcut> resetKey;
        private ConfigEntry<bool> showIndicator;

        private float messageUntil;

        // Rappel Unity 6.5 : dans Awake, seulement Config.Bind / Harmony. Pas de Start() ni de coroutine.
        private void Awake()
        {
            speed = Config.Bind("Vitesse", "Vitesse", 1f,
                new ConfigDescription("Vitesse du jeu (1 = normale, 2 = deux fois plus rapide).",
                    new AcceptableValueRange<float>(0.25f, 4f)));
            fasterKey = Config.Bind("Touches", "Accelerer", new KeyboardShortcut(KeyCode.KeypadPlus), "Accélère le jeu.");
            slowerKey = Config.Bind("Touches", "Ralentir", new KeyboardShortcut(KeyCode.KeypadMinus), "Ralentit le jeu.");
            resetKey = Config.Bind("Touches", "VitesseNormale", new KeyboardShortcut(KeyCode.Keypad0), "Remet la vitesse à 1.");
            showIndicator = Config.Bind("Affichage", "AfficherIndicateur", true, "Affiche la vitesse en haut à droite quand elle n'est pas normale.");

            Logger.LogInfo("Vitesse du jeu chargé (pavé numérique + / - / 0).");
        }

        private void Update()
        {
            if (fasterKey.Value.IsDown()) Change(+0.25f);
            if (slowerKey.Value.IsDown()) Change(-0.25f);
            if (resetKey.Value.IsDown()) { speed.Value = 1f; messageUntil = Time.unscaledTime + 1.5f; }

            // Le jeu remet timeScale à 1 à chaque changement de scène, et à 0 quand il est en pause :
            // on n'impose notre vitesse que quand le jeu tourne.
            if (Time.timeScale > 0f && !Mathf.Approximately(Time.timeScale, speed.Value))
                Time.timeScale = speed.Value;
        }

        private void Change(float delta)
        {
            speed.Value = Mathf.Clamp(Mathf.Round((speed.Value + delta) * 4f) / 4f, 0.25f, 4f);
            messageUntil = Time.unscaledTime + 1.5f;
        }

        // Appelé quand on désactive le mod depuis le menu MODS : on rend la vitesse normale.
        private void OnDisable()
        {
            if (Time.timeScale > 0f) Time.timeScale = 1f;
        }

        private GUIStyle style;

        private void OnGUI()
        {
            bool notNormal = !Mathf.Approximately(speed.Value, 1f);
            if (!showIndicator.Value || (!notNormal && Time.unscaledTime > messageUntil)) return;

            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(Screen.height / 30f), fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperRight };
                style.normal.textColor = new Color(1f, 0.65f, 0.15f);
            }

            string text = ">> x" + speed.Value.ToString("0.##");
            var rect = new Rect(0, Screen.height * 0.02f, Screen.width - Screen.width * 0.02f, Screen.height * 0.1f);
            // petite ombre pour la lisibilité
            var shadow = new GUIStyle(style); shadow.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(rect.x + 2, rect.y + 2, rect.width, rect.height), text, shadow);
            GUI.Label(rect, text, style);
        }
    }
}
