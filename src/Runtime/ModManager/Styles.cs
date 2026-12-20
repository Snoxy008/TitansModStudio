using UnityEngine;

namespace ModManager
{
    /// <summary>Styles IMGUI aux couleurs du jeu (sombre + orange).</summary>
    internal static class Styles
    {
        public static readonly Color Bg = Hex("1c1622");
        public static readonly Color Card = Hex("2a2232");
        public static readonly Color CardHover = Hex("342a3e");
        public static readonly Color Accent = Hex("f5a028");
        public static readonly Color AccentDark = Hex("c4561c");
        public static readonly Color Text = Hex("f4eef8");
        public static readonly Color Muted = Hex("a99fb5");
        public static readonly Color Green = Hex("4cc77a");
        public static readonly Color Red = Hex("e0565b");
        public static readonly Color Yellow = Hex("f2c94c");

        public static GUIStyle Panel, Header, Title, CardTitle, H2, Label, Small, MutedLabel, Card_, CardSelected,
            Button, ButtonAccent, ButtonOn, ButtonOff, ButtonClose, TextField, Entry, Section, Banner, Slider, Thumb;

        public static Texture2D Dim;

        private static bool ready;

        public static void Ensure()
        {
            if (ready && Panel != null && Panel.normal.background != null) return;
            ready = true;

            Panel = Box(Rounded(Bg, 18, Hex("3b2f45"), 3), 18, new RectOffset(28, 28, 22, 22));
            Card_ = Box(Rounded(Card, 12), 12, new RectOffset(16, 16, 12, 12), hover: Rounded(CardHover, 12));
            CardSelected = Box(Rounded(Hex("3a2a2a"), 12, Accent, 3), 12, new RectOffset(16, 16, 12, 12));
            Entry = Box(Rounded(Hex("241d2b"), 10), 10, new RectOffset(14, 14, 10, 10));
            Banner = Box(Rounded(Hex("4a3415"), 10, Accent, 2), 10, new RectOffset(16, 16, 10, 10));
            Banner.normal.textColor = Yellow; Banner.fontSize = 18; Banner.wordWrap = true; Banner.richText = true;

            Header = Text_(46, Accent, FontStyle.Bold);
            Title = Text_(30, Text, FontStyle.Bold);
            CardTitle = Text_(23, Text, FontStyle.Bold);
            CardTitle.wordWrap = true;

            Dim = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            Dim.SetPixel(0, 0, new Color(0.03f, 0.01f, 0.05f, 0.62f));
            Dim.Apply();

            Slider = new GUIStyle(GUI.skin.horizontalSlider)
            {
                fixedHeight = 10,
                border = new RectOffset(5, 5, 5, 5),
                margin = new RectOffset(4, 4, 12, 4),
                padding = new RectOffset(0, 0, 0, 0),
            };
            Slider.normal.background = Rounded(Hex("4a3e57"), 5);
            Thumb = new GUIStyle(GUI.skin.horizontalSliderThumb)
            {
                fixedWidth = 24,
                fixedHeight = 24,
                border = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, -7, 0),
            };
            Thumb.normal.background = Rounded(Accent, 12, Hex("ffd28a"), 2);
            Thumb.hover.background = Thumb.active.background = Thumb.focused.background = Rounded(Hex("ffb84a"), 12, Color.white, 2);
            H2 = Text_(22, Accent, FontStyle.Bold);
            Label = Text_(19, Text, FontStyle.Normal);
            Small = Text_(16, Text, FontStyle.Normal);
            MutedLabel = Text_(15, Muted, FontStyle.Normal);
            MutedLabel.wordWrap = true;
            Section = Text_(17, Accent, FontStyle.Bold);

            Button = Btn(Hex("3b3046"), Hex("4b3d58"), Text);
            ButtonAccent = Btn(Accent, Hex("ffb84a"), Hex("1c1622"));
            ButtonOn = Btn(Green, Hex("62dc8e"), Hex("102516"));
            ButtonOff = Btn(Hex("5a4650"), Hex("6c5560"), Text);
            ButtonClose = Btn(Hex("3b3046"), Red, Text);
            ButtonClose.fontSize = 22;

            TextField = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 18,
                padding = new RectOffset(10, 10, 7, 7),
                border = new RectOffset(8, 8, 8, 8),
            };
            TextField.normal.background = Rounded(Hex("15111a"), 8, Hex("4b3d58"), 2);
            TextField.focused.background = Rounded(Hex("15111a"), 8, Accent, 2);
            TextField.hover.background = TextField.normal.background;
            TextField.normal.textColor = TextField.focused.textColor = TextField.hover.textColor = Text;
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
            s.normal.background = Rounded(normal, 10);
            s.hover.background = Rounded(hover, 10);
            s.active.background = Rounded(Color.Lerp(normal, Color.black, 0.25f), 10);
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
