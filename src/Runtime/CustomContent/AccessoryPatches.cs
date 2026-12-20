using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CustomContent
{
    /// <summary>
    /// Ajoute les accessoires custom au menu des accessoires, juste avant que le jeu le prépare
    /// (TitansAccessoryMenuCanvas.Awake), pour qu'ils soient gérés comme les objets d'origine
    /// (achat, sauvegarde, bouton on/off).
    /// </summary>
    [HarmonyPatch(typeof(TitansAccessoryMenuCanvas), "Awake")]
    internal static class AccessoryMenuAwakePatch
    {
        private static void Prefix(TitansAccessoryMenuCanvas __instance, List<TitansAccessoryMenuTabInfo> ___tabInfos)
        {
            try
            {
                ContentDb.EnsureLoaded();
                string scene = __instance.gameObject.scene.name;               // ex: TitansJinx
                string baseChar = scene.StartsWith("Titans") ? scene.Substring(6) : scene;
                string customChar = SpriteSwap.ActiveCharacter?.Def.name;

                foreach (var pack in ContentDb.Accessories)
                {
                    if (!pack.Enabled.Value) continue;
                    var d = pack.Def;
                    bool forMe = d.character == "*" || string.IsNullOrEmpty(d.character)
                                 || d.character.Equals(baseChar, StringComparison.OrdinalIgnoreCase)
                                 || (customChar != null && d.character.Equals(customChar, StringComparison.OrdinalIgnoreCase));
                    if (!forMe) continue;
                    // Un accessoire réservé à un perso custom ne doit pas apparaître sur le perso de base
                    if (customChar == null && ContentDb.Characters.Any(c => c.Def.name.Equals(d.character, StringComparison.OrdinalIgnoreCase))) continue;

                    try { Add(pack, ___tabInfos, __instance.gameObject.scene); }
                    catch (Exception e) { Plugin.Log.LogError($"Accessoire '{d.name}' : {e}"); }
                }
            }
            catch (Exception e) { Plugin.Log.LogError("Accessoires : " + e); }
        }

        private static readonly Dictionary<string, Titans.clothingType> TabAliases = new Dictionary<string, Titans.clothingType>(StringComparer.OrdinalIgnoreCase)
        {
            { "Hat", Titans.clothingType.Hat }, { "Hats", Titans.clothingType.Hat }, { "Chapeaux", Titans.clothingType.Hat }, { "Tete", Titans.clothingType.Hat },
            { "Top", Titans.clothingType.Top }, { "Tops", Titans.clothingType.Top }, { "Hauts", Titans.clothingType.Top },
            { "Bottom", Titans.clothingType.Bottom }, { "Bottoms", Titans.clothingType.Bottom }, { "Bas", Titans.clothingType.Bottom },
            { "Underwear", Titans.clothingType.Underwear }, { "SousVetements", Titans.clothingType.Underwear },
            { "Accessory", Titans.clothingType.Accessory }, { "Accessories", Titans.clothingType.Accessory }, { "Accessoires", Titans.clothingType.Accessory },
            { "Toy", Titans.clothingType.Toy }, { "Toys", Titans.clothingType.Toy },
        };

        private static void Add(AccessoryPack pack, List<TitansAccessoryMenuTabInfo> tabs, Scene scene)
        {
            var d = pack.Def;

            // Onglet
            TitansAccessoryMenuTabInfo tab = null;
            if (TabAliases.TryGetValue(d.tab.Replace(" ", ""), out var type))
                tab = tabs.FirstOrDefault(t => t.clothingType == type && !string.IsNullOrEmpty(t.title));
            if (tab == null) tab = tabs.FirstOrDefault(t => t.title.Equals(d.tab, StringComparison.OrdinalIgnoreCase));
            if (tab == null)
            {
                Plugin.Log.LogError($"Accessoire '{d.name}' : onglet '{d.tab}' introuvable. Onglets : " + string.Join(", ", tabs.Where(t => !string.IsNullOrEmpty(t.title)).Select(t => t.title)));
                return;
            }
            if (tabs.SelectMany(t => t.options).Any(o => o.text.Equals(d.name, StringComparison.OrdinalIgnoreCase)))
            {
                Plugin.Log.LogWarning($"Accessoire '{d.name}' : un objet porte déjà ce nom, ignoré.");
                return;
            }

            // Point d'attache
            var attach = FindTransform(scene, d.attachTo);
            if (attach == null)
            {
                Plugin.Log.LogError($"Accessoire '{d.name}' : objet '{d.attachTo}' introuvable dans {scene.name}. Regarde BepInEx\\TMS\\export\\{scene.name}\\hierarchy.txt.");
                return;
            }

            var tex = ContentDb.LoadTexture(Path.Combine(pack.Folder, d.image));
            if (tex == null) return;

            var attachSr = attach.GetComponent<SpriteRenderer>() ?? attach.GetComponentInChildren<SpriteRenderer>(true);
            float ppu = d.pixelsPerUnit > 0 ? d.pixelsPerUnit : (attachSr != null && attachSr.sprite != null ? attachSr.sprite.pixelsPerUnit : 100f);

            // Objet de l'accessoire (créé désactivé : il s'active quand on l'équipe)
            var go = new GameObject("CC_" + ContentDb.Safe(d.name).Replace(' ', '_'));
            go.SetActive(false);
            go.transform.SetParent(attach, false);
            go.transform.localPosition = new Vector3(d.position.x, d.position.y, 0f);
            go.transform.localEulerAngles = new Vector3(0f, 0f, d.rotation);
            go.transform.localScale = Vector3.one * (d.scale <= 0 ? 1f : d.scale);

            go.AddComponent<CCExclude>(); // pas d'export ni de remplacement de sprite sur nos objets
            var nd = go.AddComponent<NonDraggableInstance>();
            var tr = Traverse.Create(nd);
            if (tr.Field("loveInc").GetValue() == null) tr.Field("loveInc").SetValue(new LoveIncInfo());
            if (tr.Field("corruptionInc").GetValue() == null) tr.Field("corruptionInc").SetValue(new CorruptionIncInfo());
            if (tr.Field("heartParticles").GetValue() == null) tr.Field("heartParticles").SetValue(new HeartParticleSpawnerInstance());
            if (tr.Field("vibrator").GetValue() == null) tr.Field("vibrator").SetValue(new VibratorInstance());

            var sprGo = new GameObject("sprite");
            sprGo.transform.SetParent(go.transform, false);
            var sr = sprGo.AddComponent<SpriteRenderer>();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
            sr.sprite.name = go.name;
            sr.flipX = d.flipX;

            // Ordre d'affichage : comme un objet existant (sortLike), sinon comme le 1er objet de l'onglet, sinon le point d'attache.
            var refSr = SortReference(tabs, tab, d.sortLike) ?? attachSr;
            if (refSr != null)
            {
                sr.sortingLayerID = refSr.sortingLayerID;
                sr.sortingOrder = refSr.sortingOrder + d.sortingOrderOffset;
            }

            var lewd = TitansAccessoryButtonInfo.TitansAccessoryLewdnessType.Generic;
            if (d.lewdness.Equals("None", StringComparison.OrdinalIgnoreCase)) lewd = TitansAccessoryButtonInfo.TitansAccessoryLewdnessType.None;
            else if (d.lewdness.Equals("Lewd", StringComparison.OrdinalIgnoreCase)) lewd = TitansAccessoryButtonInfo.TitansAccessoryLewdnessType.Lewd;

            var info = new TitansAccessoryButtonInfo
            {
                text = d.name,
                interactType = TitansAccessoryButtonInfo.TitansAccessoryButtonInteractType.Toggle,
                isLocked = false,
                isBought = d.cost <= 0,
                cost = Math.Max(0, d.cost),
                canBeLookedAt = true,
                lewdnessType = lewd,
            };
            info.nonDraggables.Add(nd);
            tab.options.Add(info);
            Plugin.Log.LogInfo($"Accessoire ajouté : {d.name} -> onglet {tab.title}, sur {PathOf(attach)}");
        }

        private static SpriteRenderer SortReference(List<TitansAccessoryMenuTabInfo> tabs, TitansAccessoryMenuTabInfo tab, string sortLike)
        {
            IEnumerable<TitansAccessoryButtonInfo> opts = string.IsNullOrEmpty(sortLike)
                ? tab.options
                : tabs.SelectMany(t => t.options).Where(o => o.text.Equals(sortLike, StringComparison.OrdinalIgnoreCase));
            foreach (var o in opts)
            {
                var objs = o.draggables.Where(x => x != null).Select(x => x.gameObject)
                    .Concat(o.nonDraggables.Where(x => x != null).Select(x => x.gameObject));
                SpriteRenderer best = null;
                foreach (var go in objs)
                    foreach (var r in go.GetComponentsInChildren<SpriteRenderer>(true))
                        if (best == null || r.sortingLayerID == best.sortingLayerID && r.sortingOrder > best.sortingOrder) best = r;
                if (best != null) return best;
            }
            return null;
        }

        /// <summary>Trouve un objet par nom ("head") ou fin de chemin ("headMover/head"). Préfère les objets visibles.</summary>
        internal static Transform FindTransform(Scene scene, string nameOrPath)
        {
            if (string.IsNullOrEmpty(nameOrPath)) return null;
            string want = nameOrPath.Replace('\\', '/').Trim('/');
            var found = new List<Transform>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.GetComponentInParent<CCExclude>(true) != null) continue;
                    var p = PathOf(t);
                    if (t.name.Equals(want, StringComparison.OrdinalIgnoreCase) || p.EndsWith("/" + want, StringComparison.OrdinalIgnoreCase) || p.Equals(want, StringComparison.OrdinalIgnoreCase))
                        found.Add(t);
                }
            return found
                .OrderByDescending(t => t.gameObject.activeInHierarchy)
                .ThenBy(t => PathOf(t).IndexOf("Back", StringComparison.OrdinalIgnoreCase) >= 0) // évite la vue de dos
                .ThenBy(t => PathOf(t).Length)
                .FirstOrDefault();
        }

        internal static string PathOf(Transform t)
        {
            var s = t.name;
            while (t.parent != null) { t = t.parent; s = t.name + "/" + s; }
            return s;
        }
    }
}
