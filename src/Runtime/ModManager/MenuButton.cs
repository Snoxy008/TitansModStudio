using System;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ModManager
{
    /// <summary>Ajoute le bouton MODS sous PLAY quand le menu principal s'ouvre.</summary>
    [HarmonyPatch(typeof(TitansMainMenuCanvas), "Start")]
    internal static class MainMenuPatch
    {
        private static void Postfix(RectTransform ___uiHolder)
        {
            try { MenuButton.Inject(___uiHolder); }
            catch (Exception e) { Plugin.Log.LogError("Bouton MODS : " + e); }
        }
    }

    internal static class MenuButton
    {
        // Position/taille par rapport au bouton PLAY (unités du canvas du menu).
        private const float OffsetY = -62f;
        private const float Scale = 0.6f;

        public static void Inject(RectTransform holder)
        {
            if (holder == null || holder.Find("ModsButton") != null) return;

            var play = holder.Find("PlayButton") as RectTransform;
            if (play == null)
            {
                Plugin.Log.LogWarning("PlayButton introuvable : bouton MODS non ajouté (utilise " + Plugin.OpenKey.Value + ").");
                return;
            }

            // Clone du bouton PLAY pour garder exactement le style du jeu.
            var go = UnityEngine.Object.Instantiate(play.gameObject, play.parent, false);
            go.name = "ModsButton";
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = play.anchoredPosition + new Vector2(0f, OffsetY);
            rt.localScale = play.localScale * Scale;

            // On retire les actions du bouton PLAY (sinon MODS lancerait la partie).
            var trigger = go.GetComponent<EventTrigger>();
            if (trigger != null) trigger.triggers.Clear();
            var button = go.GetComponent<Button>();
            button.onClick = new Button.ButtonClickedEvent();
            button.onClick.AddListener(() =>
            {
                Sfx("ButtonClick");
                ModMenu.Open();
            });

            var text = go.GetComponentInChildren<TMP_Text>(true);
            if (text != null) text.text = "MODS";

            go.AddComponent<HoverScale>();
            Plugin.Log.LogInfo("Bouton MODS ajouté au menu principal.");
        }

        internal static void Sfx(string name)
        {
            try { MonoSingleton<SFXManager>.I?.playSound(name); } catch { }
        }
    }

    /// <summary>Petit effet de survol (grossit) + son, comme les boutons du jeu.</summary>
    internal class HoverScale : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private Vector3 baseScale;
        private Vector3 target;
        private bool init;

        private void Init()
        {
            if (init) return;
            init = true;
            baseScale = transform.localScale;
            target = baseScale;
        }

        public void OnPointerEnter(PointerEventData e)
        {
            Init();
            target = baseScale * 1.12f;
            MenuButton.Sfx("ButtonHover");
        }

        public void OnPointerExit(PointerEventData e)
        {
            Init();
            target = baseScale;
        }

        private void Update()
        {
            if (!init) return;
            transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-18f * Time.unscaledDeltaTime));
        }
    }
}
