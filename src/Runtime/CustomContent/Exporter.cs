using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CustomContent
{
    /// <summary>
    /// Exporte les sprites d'origine du jeu en PNG (modèles pour faire des skins / persos),
    /// la liste des objets (points d'attache pour les accessoires) et la liste des accessoires.
    /// </summary>
    [Serializable] public class SpriteMeta { public string texture, name; public int w, h; public float pivotX, pivotY, ppu; }
    [Serializable] public class NodeMeta { public string path, sprite, texture; public bool visible, flipX, flipY, masked; public float x, y, rot, sx, sy, r, g, b, a; public int layer, order; }
    public class SceneMeta
    {
        public string scene; public List<SpriteMeta> sprites = new List<SpriteMeta>(); public List<NodeMeta> nodes = new List<NodeMeta>();

        // Écrit à la main : JsonUtility n'écrit pas les listes dans ce build.
        public string ToJson()
        {
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            string S(string v) => "\"" + (v ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            string F(float v) => v.ToString("0.#####", ci);
            string B(bool v) => v ? "true" : "false";
            var sb = new StringBuilder();
            sb.Append("{\"scene\":").Append(S(scene)).Append(",\n\"sprites\":[\n");
            for (int i = 0; i < sprites.Count; i++)
            {
                var m = sprites[i];
                sb.Append($"{{\"texture\":{S(m.texture)},\"name\":{S(m.name)},\"w\":{m.w},\"h\":{m.h},\"pivotX\":{F(m.pivotX)},\"pivotY\":{F(m.pivotY)},\"ppu\":{F(m.ppu)}}}");
                sb.Append(i < sprites.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("],\n\"nodes\":[\n");
            for (int i = 0; i < nodes.Count; i++)
            {
                var n = nodes[i];
                sb.Append($"{{\"path\":{S(n.path)},\"sprite\":{S(n.sprite)},\"texture\":{S(n.texture)},\"visible\":{B(n.visible)},\"x\":{F(n.x)},\"y\":{F(n.y)},\"rot\":{F(n.rot)},\"sx\":{F(n.sx)},\"sy\":{F(n.sy)},\"layer\":{n.layer},\"order\":{n.order},\"flipX\":{B(n.flipX)},\"flipY\":{B(n.flipY)},\"r\":{F(n.r)},\"g\":{F(n.g)},\"b\":{F(n.b)},\"a\":{F(n.a)},\"masked\":{B(n.masked)}}}");
                sb.Append(i < nodes.Count - 1 ? ",\n" : "\n");
            }
            sb.Append("]}");
            return sb.ToString();
        }
    }

    public static class Exporter
    {
        public static string ExportScene(Scene scene)
        {
            string outDir = Path.Combine(ContentDb.ExportRoot, scene.name);
            Directory.CreateDirectory(outDir);

            // 1) Tous les sprites utilisés dans la scène (renderers, UI, masques)
            var uses = new Dictionary<Sprite, List<string>>();
            void Use(Sprite s, Transform t)
            {
                if (s == null || s.texture == null) return;
                if (!uses.TryGetValue(s, out var l)) uses[s] = l = new List<string>();
                if (l.Count < 6) l.Add(AccessoryMenuAwakePatch.PathOf(t));
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true)) if (sr.GetComponentInParent<CCExclude>(true) == null) Use(OriginalOf(sr.sprite), sr.transform);
                foreach (var img in root.GetComponentsInChildren<Image>(true)) if (img.GetComponentInParent<CCExclude>(true) == null) Use(OriginalOf(img.sprite), img.transform);
                foreach (var m in root.GetComponentsInChildren<SpriteMask>(true)) Use(m.sprite, m.transform);
            }

            int count = 0;
            var meta = new SceneMeta { scene = scene.name };
            var index = new StringBuilder();
            index.AppendLine("Sprites de la scène " + scene.name);
            index.AppendLine("Pour remplacer un sprite : copie le PNG dans  Skins\\<TonSkin>\\<texture>\\<sprite>.png  (même nom).");
            index.AppendLine("Pour remplacer tout un atlas : copie  <texture>.png  dans  Skins\\<TonSkin>\\  (mêmes dimensions conseillées).");
            index.AppendLine();

            foreach (var group in uses.Keys.GroupBy(s => s.texture))
            {
              try
              {
                var tex = group.Key;
                var readable = ReadableCopy(tex);
                if (readable == null) continue;
                string texDir = Path.Combine(outDir, Safe(tex.name));
                Directory.CreateDirectory(texDir);
                File.WriteAllBytes(Path.Combine(outDir, Safe(tex.name) + ".png"), readable.EncodeToPNG());
                index.AppendLine($"== Texture '{tex.name}' ({tex.width}x{tex.height})");

                var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var s in group.OrderBy(x => x.name))
                {
                    if (!usedNames.Add(s.name)) continue; // même nom = même fichier de remplacement
                    var r = s.rect;
                    int x = Mathf.Clamp(Mathf.FloorToInt(r.x), 0, readable.width - 1);
                    int y = Mathf.Clamp(Mathf.FloorToInt(r.y), 0, readable.height - 1);
                    int w = Mathf.Clamp(Mathf.CeilToInt(r.width), 1, readable.width - x);
                    int h = Mathf.Clamp(Mathf.CeilToInt(r.height), 1, readable.height - y);
                    var crop = new Texture2D(w, h, TextureFormat.RGBA32, false);
                    crop.SetPixels(readable.GetPixels(x, y, w, h));
                    crop.Apply();
                    File.WriteAllBytes(Path.Combine(texDir, Safe(s.name) + ".png"), crop.EncodeToPNG());
                    UnityEngine.Object.Destroy(crop);
                    index.AppendLine($"  {s.name}  ({w}x{h})  utilisé par : {string.Join(" | ", uses[s])}");
                    meta.sprites.Add(new SpriteMeta { texture = Safe(tex.name), name = Safe(s.name), w = w, h = h, pivotX = s.pivot.x, pivotY = s.pivot.y, ppu = s.pixelsPerUnit });
                    count++;
                }
                UnityEngine.Object.Destroy(readable);
              }
              catch (Exception e) { Plugin.Log.LogWarning($"Texture '{group.Key.name}' : {e.Message}"); }
            }
            File.WriteAllText(Path.Combine(outDir, "sprites.txt"), index.ToString());

            // 1b) Données pour l'éditeur : chaque morceau affiché (position, rotation, ordre) => aperçu du perso
            foreach (var root in scene.GetRootGameObjects())
                foreach (var sr in root.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (sr.GetComponentInParent<CCExclude>(true) != null || sr.sprite == null || sr.sprite.texture == null) continue;
                    var t = sr.transform;
                    var c = sr.color;
                    meta.nodes.Add(new NodeMeta
                    {
                        path = AccessoryMenuAwakePatch.PathOf(t), sprite = Safe(sr.sprite.name), texture = Safe(sr.sprite.texture.name),
                        visible = sr.enabled && sr.gameObject.activeInHierarchy && c.a > 0.01f,
                        x = t.position.x, y = t.position.y, rot = t.eulerAngles.z, sx = t.lossyScale.x, sy = t.lossyScale.y,
                        layer = SortingLayer.GetLayerValueFromID(sr.sortingLayerID), order = sr.sortingOrder,
                        flipX = sr.flipX, flipY = sr.flipY, r = c.r, g = c.g, b = c.b, a = c.a,
                        masked = sr.maskInteraction != SpriteMaskInteraction.None,
                    });
                }
            File.WriteAllText(Path.Combine(outDir, "meta.json"), meta.ToJson());

            // 2) Arborescence (noms pour "attachTo")
            var tree = new StringBuilder();
            tree.AppendLine("Objets de la scène " + scene.name + "  (utilise un nom ou une fin de chemin dans \"attachTo\")");
            foreach (var root in scene.GetRootGameObjects()) Tree(root.transform, 0, tree);
            File.WriteAllText(Path.Combine(outDir, "hierarchy.txt"), tree.ToString());

            // 3) Accessoires et onglets
            var acc = UnityEngine.Object.FindAnyObjectByType<TitansAccessoryMenuCanvas>(FindObjectsInactive.Include);
            if (acc != null && acc.gameObject.scene == scene)
            {
                var sb = new StringBuilder();
                sb.AppendLine("Onglets et objets (utilisables dans \"tab\" et \"sortLike\")");
                foreach (var t in Traverse.Create(acc).Field("tabInfos").GetValue<List<TitansAccessoryMenuTabInfo>>())
                {
                    if (string.IsNullOrEmpty(t.title)) continue;
                    sb.AppendLine($"[{t.title}]  (type {t.clothingType})");
                    foreach (var o in t.options) sb.AppendLine($"   {o.text}   prix {o.cost}");
                }
                File.WriteAllText(Path.Combine(outDir, "accessories.txt"), sb.ToString());
            }

            Plugin.Log.LogInfo($"Export de {scene.name} : {count} sprites -> {outDir}");
            return outDir;
        }

        private static Sprite OriginalOf(Sprite s) => s; // les remplacements ne sont pas actifs pendant l'export

        private static void Tree(Transform t, int depth, StringBuilder sb)
        {
            if (t.GetComponent<CCExclude>() != null) return;
            var sr = t.GetComponent<SpriteRenderer>();
            string extra = sr != null && sr.sprite != null ? $"   [sprite {sr.sprite.name}, calque {sr.sortingLayerName}, ordre {sr.sortingOrder}]" : "";
            sb.AppendLine(new string(' ', depth * 2) + t.name + (t.gameObject.activeSelf ? "" : " (caché)") + extra);
            foreach (Transform c in t) Tree(c, depth + 1, sb);
        }

        /// <summary>Copie lisible d'une texture (même si elle est compressée / non lisible).</summary>
        private static Texture2D ReadableCopy(Texture2D src)
        {
            try
            {
                var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
                var prev = RenderTexture.active;
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                var copy = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0);
                copy.Apply();
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                return copy;
            }
            catch (Exception e)
            {
                Plugin.Log.LogWarning($"Texture '{src.name}' non exportée : {e.Message}");
                return null;
            }
        }

        private static string Safe(string s)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            return s.Length > 60 ? s.Substring(0, 60) : s; // évite les chemins trop longs de Windows
        }
    }
}
