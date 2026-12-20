using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CustomContent
{
    /// <summary>Ajoute les persos custom dans l'écran de sélection.</summary>
    [HarmonyPatch(typeof(TitansCharacterSelectCanvas), "Start")]
    internal static class CharacterSelectStartPatch
    {
        private static void Prefix(TitansCharacterSelectCanvas __instance, List<TitansCharacterInfo> ___characters)
        {
            try
            {
                ContentDb.EnsureLoaded();
                SpriteSwap.ActiveCharacter = null;
                SpriteSwap.RebuildActive();

                int insertAt = ___characters.FindIndex(c => c.comingSoon);
                if (insertAt < 0) insertAt = ___characters.Count;

                foreach (var pack in ContentDb.Characters)
                {
                    if (!pack.Enabled.Value) continue;
                    if (___characters.Any(c => c.title.Equals(pack.Def.name, StringComparison.OrdinalIgnoreCase))) continue;

                    var baseInfo = ___characters.FirstOrDefault(c => !c.comingSoon && c.title.Equals(pack.Def.@base, StringComparison.OrdinalIgnoreCase));
                    if (baseInfo == null)
                    {
                        Plugin.Log.LogError($"'{pack.Def.name}' : personnage de base '{pack.Def.@base}' introuvable. Bases possibles : " +
                                            string.Join(", ", ___characters.Where(c => !c.comingSoon).Select(c => c.title)));
                        continue;
                    }

                    // Portrait : copie de celui du perso de base, avec les sprites du pack.
                    var holder = UnityEngine.Object.Instantiate(baseInfo.imageHolder.gameObject, baseInfo.imageHolder.parent, false);
                    holder.name = "CC_" + pack.SafeName + "Icon";
                    holder.AddComponent<CCExclude>();
                    foreach (var img in holder.GetComponentsInChildren<Image>(true))
                        img.sprite = SpriteSwap.MapWith(img.sprite, pack.Overrides);
                    holder.SetActive(false);

                    var info = new TitansCharacterInfo
                    {
                        title = pack.Def.name,
                        imageHolder = holder.transform,
                        age = pack.Def.age,
                        breastSize = string.IsNullOrEmpty(pack.Def.breastSize) ? baseInfo.breastSize : pack.Def.breastSize,
                        crime = string.IsNullOrEmpty(pack.Def.crime) ? "???" : pack.Def.crime,
                        comingSoon = false,
                        isNew = pack.Def.isNew,
                    };
                    ___characters.Insert(insertAt++, info);
                    CharacterRegistry.ByTitle[pack.Def.name] = (pack, baseInfo.title);
                    Plugin.Log.LogInfo($"Personnage ajouté à la sélection : {pack.Def.name}");
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Sélection des persos : " + e); }
        }
    }

    internal static class CharacterRegistry
    {
        public static readonly Dictionary<string, (CharacterPack pack, string baseTitle)> ByTitle =
            new Dictionary<string, (CharacterPack, string)>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Bouton CHOOSE : pour un perso custom, on charge la scène du perso de base.</summary>
    [HarmonyPatch(typeof(TitansCharacterSelectCanvas), nameof(TitansCharacterSelectCanvas.choose))]
    internal static class CharacterChoosePatch
    {
        private static bool Prefix(List<TitansCharacterInfo> ___characters, int ___ci)
        {
            try
            {
                var info = ___characters[___ci];
                if (CharacterRegistry.ByTitle.TryGetValue(info.title, out var entry))
                {
                    SpriteSwap.ActiveCharacter = entry.pack;
                    Plugin.Log.LogInfo($"Lancement de {entry.pack.Def.name} (scène Titans{entry.baseTitle})");
                    MonoSingleton<TransitionCanvas>.I.loadScene("Titans" + entry.baseTitle);
                    return false;
                }
                SpriteSwap.ActiveCharacter = null;
            }
            catch (Exception e) { Plugin.Log.LogError("Choix du perso : " + e); }
            return true;
        }
    }

    /// <summary>Sauvegarde séparée pour chaque perso custom.</summary>
    [HarmonyPatch(typeof(TitansStoryManager), "saveTag", MethodType.Getter)]
    internal static class SaveTagPatch
    {
        private static void Postfix(ref string __result)
        {
            var c = SpriteSwap.ActiveCharacter;
            if (c != null) __result = "CC_" + c.SafeName + "_" + __result;
        }
    }

    /// <summary>Remplace le nom du perso de base par celui du perso custom dans les textes.</summary>
    internal static class NameReplacer
    {
        private static float next;

        public static void Tick()
        {
            var c = SpriteSwap.ActiveCharacter;
            if (c == null || !c.Def.renameInTexts || Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            string from = c.Def.@base, to = c.Def.name;
            if (to.IndexOf(from, StringComparison.OrdinalIgnoreCase) >= 0) return; // ex: "Jinx Rose" : on ne remplace pas
            foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude))
            {
                var s = t.text;
                if (string.IsNullOrEmpty(s) || s.IndexOf(from, StringComparison.OrdinalIgnoreCase) < 0) continue;
                t.text = s.Replace(from.ToUpperInvariant(), to.ToUpperInvariant()).Replace(from, to).Replace(from.ToLowerInvariant(), to.ToLowerInvariant());
            }
        }
    }
}
