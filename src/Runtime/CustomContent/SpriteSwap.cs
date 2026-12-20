using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace CustomContent
{
    /// <summary>Marque un objet (et ses enfants) que le remplacement global ne doit pas toucher.</summary>
    public class CCExclude : MonoBehaviour { }

    /// <summary>
    /// Remplace les sprites du jeu par ceux des packs.
    /// Chaque frame (LateUpdate), on vérifie les SpriteRenderer/Image de la scène : si leur sprite
    /// d'origine a un remplacement, on le met. Ça marche aussi quand le jeu change de sprite
    /// (expressions, vêtements...).
    /// </summary>
    public static class SpriteSwap
    {
        private static readonly List<OverrideSet> active = new List<OverrideSet>();
        private static readonly Dictionary<Sprite, Sprite> cache = new Dictionary<Sprite, Sprite>();
        private static readonly Dictionary<Sprite, Sprite> repToOrig = new Dictionary<Sprite, Sprite>();

        private static readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private static readonly List<Image> images = new List<Image>();
        private static float nextRefresh;

        public static CharacterPack ActiveCharacter;

        /// <summary>Recalcule les remplacements actifs (skins activés + perso custom en cours).</summary>
        public static void RebuildActive()
        {
            active.Clear();
            foreach (var s in ContentDb.Skins)
                if (s.Enabled.Value && !ExportAll.SuspendSkins) active.Add(s.Overrides);
            if (ActiveCharacter != null) active.Add(ActiveCharacter.Overrides); // le perso passe en dernier = prioritaire
            cache.Clear();
            nextRefresh = 0f;
        }

        /// <summary>Sprite à afficher pour un sprite d'origine, avec les packs actifs.</summary>
        public static Sprite Map(Sprite orig)
        {
            if (orig == null || active.Count == 0) return orig;
            if (cache.TryGetValue(orig, out var r)) return r;
            r = Build(orig, active) ?? orig;
            cache[orig] = r;
            return r;
        }

        /// <summary>Remplacement avec un seul pack (pour les portraits des persos custom).</summary>
        public static Sprite MapWith(Sprite orig, OverrideSet set)
        {
            if (orig == null) return null;
            return Build(orig, new List<OverrideSet> { set }) ?? orig;
        }

        private static readonly Dictionary<string, Sprite> built = new Dictionary<string, Sprite>();

        private static Sprite Build(Sprite orig, List<OverrideSet> sets)
        {
            var tex = orig.texture;
            if (tex == null) return null;
            string key = tex.name + "/" + orig.name;

            for (int i = sets.Count - 1; i >= 0; i--)
            {
                var set = sets[i];
                // 1) un PNG pour ce sprite précis
                if (set.SpriteFiles.TryGetValue(key, out var spritePng))
                {
                    var cacheKey = spritePng + "|" + orig.rect;
                    if (built.TryGetValue(cacheKey, out var done) && done != null) return Register(done, orig);
                    var t = ContentDb.LoadTexture(spritePng);
                    if (t == null) continue;
                    float ppu = orig.pixelsPerUnit * (t.width / Mathf.Max(1f, orig.rect.width));
                    var pivot = new Vector2(orig.pivot.x / orig.rect.width, orig.pivot.y / orig.rect.height);
                    var s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), pivot, ppu, 0, SpriteMeshType.FullRect);
                    s.name = orig.name;
                    built[cacheKey] = s;
                    return Register(s, orig);
                }
                // 2) l'atlas complet remplacé
                if (set.AtlasFiles.TryGetValue(tex.name, out var atlasPng))
                {
                    var cacheKey = atlasPng + "|" + orig.name + "|" + orig.rect;
                    if (built.TryGetValue(cacheKey, out var done) && done != null) return Register(done, orig);
                    var t = ContentDb.LoadTexture(atlasPng);
                    if (t == null) continue;
                    float sx = t.width / (float)tex.width, sy = t.height / (float)tex.height;
                    var rect = new Rect(orig.rect.x * sx, orig.rect.y * sy, orig.rect.width * sx, orig.rect.height * sy);
                    var pivot = new Vector2(orig.pivot.x / orig.rect.width, orig.pivot.y / orig.rect.height);
                    var s = Sprite.Create(t, rect, pivot, orig.pixelsPerUnit * sx, 0, SpriteMeshType.FullRect);
                    s.name = orig.name;
                    built[cacheKey] = s;
                    return Register(s, orig);
                }
            }
            return null;
        }

        private static Sprite Register(Sprite rep, Sprite orig)
        {
            repToOrig[rep] = orig;
            return rep;
        }

        public static void InvalidateSceneLists() => nextRefresh = 0f;

        /// <summary>Appelé à chaque LateUpdate.</summary>
        public static void Tick()
        {
            if (active.Count == 0 && repToOrig.Count == 0) return;

            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + 2f;
                renderers.Clear();
                images.Clear();
                foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include))
                    if (sr.GetComponentInParent<CCExclude>(true) == null) renderers.Add(sr);
                foreach (var img in Object.FindObjectsByType<Image>(FindObjectsInactive.Include))
                    if (img.GetComponentInParent<CCExclude>(true) == null) images.Add(img);
            }

            for (int i = 0; i < renderers.Count; i++)
            {
                var sr = renderers[i];
                if (sr == null) continue;
                var cur = sr.sprite;
                if (cur == null) continue;
                var orig = repToOrig.TryGetValue(cur, out var o) ? o : cur;
                var want = Map(orig);
                if (want != cur) sr.sprite = want;
            }
            for (int i = 0; i < images.Count; i++)
            {
                var img = images[i];
                if (img == null) continue;
                var cur = img.sprite;
                if (cur == null) continue;
                var orig = repToOrig.TryGetValue(cur, out var o) ? o : cur;
                var want = Map(orig);
                if (want != cur) img.sprite = want;
            }
        }
    }
}
