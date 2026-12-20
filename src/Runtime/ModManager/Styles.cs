using UnityEngine;

namespace ModManager
{
    /// <summary>Styles IMGUI : mêmes couleurs que Titans Mod Studio (vert administratif, contours encre, orange).</summary>
    internal static class Styles
    {
        public static readonly Color Ink = Hex("1f1d24");
        public static readonly Color Bg = Hex("cfdccb");          // vert administratif
        public static readonly Color Card = Hex("f4f7f1");        // fiche
        public static readonly Color CardHover = Hex("ffffff");
        public static readonly Color Accent = Hex("c84f12");      // orange lisible sur fond clair (texte)
        public static readonly Color Orange = Hex("ee6a24");      // orange combinaison (boutons)
        public static readonly Color Text = Hex("1f1d24");
        public static readonly Color Muted = Hex("5c5e64");
        public static readonly Color Green = Hex("2f7d47");
        public static readonly Color Red = Hex("b3362a");
        public static readonly Color Yellow = Hex("8a6400");

        public static GUIStyle Panel, Header, Title, CardTitle, H2, Label, Small, MutedLabel, Card_, CardSelected,
            Button, ButtonAccent, ButtonOn, ButtonOff, ButtonClose, TextField, Entry, Section, Banner, Slider, Thumb;

        public static Texture2D Dim;

        private static bool ready;

        public static void Ensure()
        {
            if (ready && Panel != null && Panel.normal.background != null) return;
            ready = true;

            Panel = Box(Rounded(Bg, 16, Ink, 4), 16, new RectOffset(28, 28, 22, 22));
            Card_ = Box(Rounded(Card, 9, Hex("8f978d"), 2), 9, new RectOffset(16, 16, 12, 12), hover: Rounded(CardHover, 9, Ink, 2));
            CardSelected = Box(Rounded(Hex("fbd9c4"), 9, Ink, 3), 9, new RectOffset(16, 16, 12, 12));
            Entry = Box(Rounded(Hex("e3ebe0"), 8), 8, new RectOffset(14, 14, 10, 10));
            Banner = Box(Rounded(Hex("f6e6b8"), 8, Ink, 3), 8, new RectOffset(16, 16, 10, 10));
            Banner.normal.textColor = Ink; Banner.fontSize = 18; Banner.wordWrap = true; Banner.richText = true;

            Header = Text_(48, Ink, FontStyle.Bold);
            Title = Text_(30, Ink, FontStyle.Bold);
            CardTitle = Text_(22, Ink, FontStyle.Bold);
            CardTitle.wordWrap = true;

            Dim = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            Dim.SetPixel(0, 0, new Color(0.12f, 0.11f, 0.14f, 0.62f));
            Dim.Apply();

            Slider = new GUIStyle(GUI.skin.horizontalSlider)
            {
                fixedHeight = 12,
                border = new RectOffset(6, 6, 6, 6),
                margin = new RectOffset(4, 4, 12, 4),
                padding = new RectOffset(0, 0, 0, 0),
            };
            Slider.normal.background = Rounded(Hex("bfcfbb"), 6, Ink, 2);
            Thumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
            {
                fixedWidth = 24,
                fixedHeight = 24,
                border = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, -6, 0),
            };
            Thumb.normal.background = Rounded(Card, 12, Ink, 3);
            Thumb.hover.background = Thumb.active.background = Thumb.focused.background = Rounded(Orange, 12, Ink, 3);
            H2 = Text_(22, Ink, FontStyle.Bold);
            Label = Text_(19, Text, FontStyle.Normal);
            Small = Text_(16, Text, FontStyle.Normal);
            MutedLabel = Text_(15, Muted, FontStyle.Normal);
            MutedLabel.wordWrap = true;
            Section = Text_(17, Ink, FontStyle.Bold);

            Button = Btn(Hex("e3ebe0"), CardHover, Ink);
            ButtonAccent = Btn(Orange, Hex("f47c3c"), Hex("1a1208"));
            ButtonOn = Btn(Hex("7fcf93"), Hex("97dca8"), Ink);
            ButtonOff = Btn(Hex("e9c3bd"), Hex("f2d3ce"), Ink);
            ButtonClose = Btn(Hex("e3ebe0"), Hex("f2d3ce"), Ink);
            ButtonClose.fontSize = 22;

            TextField = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 18,
                padding = new RectOffset(10, 10, 7, 7),
                border = new RectOffset(8, 8, 8, 8),
            };
            TextField.normal.background = Rounded(Card, 6, Ink, 2);
            TextField.focused.background = Rounded(CardHover, 6, Orange, 3);
            TextField.hover.background = TextField.normal.background;
            TextField.normal.textColor = TextField.focused.textColor = TextField.hover.textColor = Ink;
        }

        private static GUIStyle Text_(int size, Color color, FontStyle style)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = style, richText = true, wordWrap = false };
            s.normal.textColor = color;
            s.hover.textColor = color;
            return s;
        }

        private static GUIStyle Box(Texture2D bg, int border, RectOffset padding, Texture2D hover = null)
        {
            var s = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(border, border, border, border),
                padding = padding,
                margin = new RectOffset(0, 0, 0, 8),
            };
            s.normal.background = bg;
            s.hover.background = hover ?? bg;
            s.normal.textColor = Text;
            return s;
        }

        private static GUIStyle Btn(Color normal, Color hover, Color text)
        {
            var s = new GUIStyle(GUI.skin.button)
            {
                fontSize = 18,
                fontStyle = FontStyle.Bold,
                border = new RectOffset(10, 10, 10, 10),
                padding = new RectOffset(14, 14, 8, 8),
                alignment = TextAnchor.MiddleCenter,
            };
            s.normal.background = Rounded(normal, 7, Ink, 2);
            s.hover.background = Rounded(hover, 7, Ink, 2);
            s.active.background = Rounded(Color.Lerp(normal, Ink, 0.2f), 7, Ink, 2);
            s.focused.background = s.normal.background;
            s.normal.textColor = s.hover.textColor = s.active.textColor = s.focused.textColor = text;
            return s;
        }

        /// <summary>Texture 9-slice arrondie (avec bordure optionnelle).</summary>
        public static Texture2D Rounded(Color fill, int radius, Color? border = null, int borderWidth = 0)
        {
            int size = radius * 2 + 4;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                    float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                    float alpha = Mathf.Clamp01(radius - d + 0.5f);
                    Color c = fill;
                    if (border.HasValue && borderWidth > 0)
                        c = Color.Lerp(fill, border.Value, Mathf.Clamp01(d - (radius - borderWidth) + 0.5f));
                    c.a *= alpha;
                    px[y * size + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
