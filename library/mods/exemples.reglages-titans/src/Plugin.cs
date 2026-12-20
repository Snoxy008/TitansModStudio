using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace TitansTweaks
{
    [BepInPlugin(Guid, "Titans Tweaks", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        public const string Guid = "exemples.reglages-titans";

        internal static ManualLogSource Log;

        internal static ConfigEntry<float> MoneyMultiplier;
        internal static ConfigEntry<float> CorruptionMultiplier;
        internal static ConfigEntry<float> LoveMultiplier;
        internal static ConfigEntry<float> DayDurationMultiplier;
        internal static ConfigEntry<KeyboardShortcut> MenuKey;

        private bool showMenu;
        private Rect windowRect = new Rect(20, 20, 340, 430);

        private void Awake()
        {
            Log = Logger;

            MoneyMultiplier = Config.Bind("Multiplicateurs", "Argent", 1f,
                new ConfigDescription("Multiplie l'argent gagné à la fin de chaque jour.", new AcceptableValueRange<float>(0f, 20f)));
            CorruptionMultiplier = Config.Bind("Multiplicateurs", "Corruption", 1f,
                new ConfigDescription("Multiplie les gains de corruption.", new AcceptableValueRange<float>(0f, 20f)));
            LoveMultiplier = Config.Bind("Multiplicateurs", "Amour", 1f,
                new ConfigDescription("Multiplie les gains d'amour (la baisse naturelle n'est pas touchée).", new AcceptableValueRange<float>(0f, 20f)));
            DayDurationMultiplier = Config.Bind("Multiplicateurs", "DureeDuJour", 1f,
                new ConfigDescription("Multiplie la durée d'un jour (2 = jours deux fois plus longs). S'applique au prochain jour.", new AcceptableValueRange<float>(0.1f, 20f)));
            MenuKey = Config.Bind("Touches", "Menu", new KeyboardShortcut(KeyCode.F1),
                "Touche pour ouvrir/fermer le menu du mod.");

            new Harmony(Guid).PatchAll();
            Log.LogInfo("Titans Tweaks chargé. Appuie sur " + MenuKey.Value + " en jeu pour le menu.");
        }

        private void Update()
        {
            if (MenuKey.Value.IsDown())
                showMenu = !showMenu;
        }

        private void OnGUI()
        {
            if (!showMenu) return;
            windowRect = GUILayout.Window(0x7171, windowRect, DrawWindow, "Titans Tweaks  (" + MenuKey.Value + ")");
        }

        private void DrawWindow(int id)
        {
            var shop = MonoSingleton<TitansShopCanvas>.I;
            var corruption = MonoSingleton<CorruptionManager>.I;
            var love = MonoSingleton<LoveManager>.I;
            var day = MonoSingleton<DayCanvas>.I;

            if (day != null)
                GUILayout.Label("Jour : " + (day.dayCount + 1));

            // --- Argent ---
            if (shop != null)
            {
                GUILayout.Label("Argent : $" + shop.money);
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("+100")) shop.incMoney(100);
                if (GUILayout.Button("+1 000")) shop.incMoney(1000);
                if (GUILayout.Button("+10 000")) shop.incMoney(10000);
                GUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("(Lance une partie pour voir l'argent)");
            }

            // --- Corruption ---
            if (corruption != null)
            {
                GUILayout.Label("Corruption : " + Mathf.RoundToInt(corruption.curCorruption * 100) + " %");
                float c = GUILayout.HorizontalSlider(corruption.curCorruption, 0f, 1f);
                if (!Mathf.Approximately(c, corruption.curCorruption))
                    corruption.setCorruptionAmt(c);
            }

            if (love != null)
                GUILayout.Label("Amour : " + Mathf.RoundToInt(love.curLove * 100) + " %");

            GUILayout.Space(8);
            GUILayout.Label("<b>Multiplicateurs</b> (sauvegardés dans la config)");
            Slider("Argent", MoneyMultiplier, 0f, 20f);
            Slider("Corruption", CorruptionMultiplier, 0f, 20f);
            Slider("Amour", LoveMultiplier, 0f, 20f);
            Slider("Durée du jour", DayDurationMultiplier, 0.1f, 20f);

            GUILayout.Space(4);
            if (GUILayout.Button("Remettre tout à 1"))
            {
                MoneyMultiplier.Value = CorruptionMultiplier.Value = LoveMultiplier.Value = DayDurationMultiplier.Value = 1f;
            }

            GUI.DragWindow();
        }

        private static void Slider(string label, ConfigEntry<float> entry, float min, float max)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(110));
            float v = GUILayout.HorizontalSlider(entry.Value, min, max);
            GUILayout.Label("x" + entry.Value.ToString("0.0"), GUILayout.Width(45));
            GUILayout.EndHorizontal();
            v = Mathf.Round(v * 10f) / 10f;
            if (!Mathf.Approximately(v, entry.Value))
                entry.Value = v;
        }
    }
}
