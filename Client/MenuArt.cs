using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace TraktorPerks.Client
{
    // Textures and font styles are created once on first use; the headless host never loads them.
    internal sealed class MenuArt : IDisposable
    {
        internal static readonly Color Ink = new Color(.055f, .061f, .053f), Panel = new Color(.083f, .089f, .077f),
            Line = new Color(.28f, .29f, .24f), Ivory = new Color(.83f, .82f, .73f), Muted = new Color(.49f, .51f, .44f),
            Gold = new Color(.72f, .62f, .39f), Bright = new Color(.91f, .79f, .51f), Red = new Color(.66f, .34f, .28f);
        internal readonly Texture2D[] Icons = new Texture2D[Rules.Catalog.Length];
        internal readonly Texture2D Lock, HexFill, HexEdge, Grain;
        internal readonly GUIStyle Search;
        private readonly Dictionary<int, GUIStyle> labels = new Dictionary<int, GUIStyle>();
        private readonly Font font;

        internal MenuArt()
        {
            font = Resources.FindObjectsOfTypeAll<Font>().FirstOrDefault(f => f.name.IndexOf("bender", StringComparison.OrdinalIgnoreCase) >= 0) ?? GUI.skin.font;
            for (int i = 0; i < Icons.Length; i++) Icons[i] = Load("perk-" + i.ToString("00"));
            Lock = Load("lock"); HexFill = Load("hex-fill"); HexEdge = Load("hex-edge");
            Grain = new Texture2D(64, 64, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Repeat };
            var random = new System.Random(481); var pixels = new Color[64 * 64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color(1, 1, 1, (float)random.NextDouble() * .025f);
            Grain.SetPixels(pixels); Grain.Apply(false, true);
            Search = new GUIStyle(GUI.skin.textField) { font = font, fontSize = 14, padding = new RectOffset(12, 12, 9, 8) };
            Search.normal.background = Search.focused.background = null;
            Search.normal.textColor = Search.focused.textColor = Ivory;
        }

        private static Texture2D Load(string name)
        {
            using (var stream = typeof(MenuArt).Assembly.GetManifestResourceStream("TraktorPerks.Icons." + name + ".png"))
            {
                if (stream == null) throw new InvalidOperationException("Missing perk icon: " + name);
                using (var bytes = new MemoryStream())
                {
                    stream.CopyTo(bytes);
                    var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear };
                    texture.LoadImage(bytes.ToArray(), true);
                    return texture;
                }
            }
        }

        internal void Text(Rect rect, string value, int size, Color color, bool bold = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            int key = size * 100 + (int)align * 2 + (bold ? 1 : 0);
            if (!labels.TryGetValue(key, out var style))
            {
                style = new GUIStyle(GUI.skin.label) { font = font, fontSize = size, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal,
                    alignment = align, wordWrap = true, richText = false, padding = new RectOffset() };
                labels[key] = style;
            }
            style.normal.textColor = color;
            GUI.Label(rect, value, style);
        }

        internal static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = old;
        }
        internal static void Frame(Rect r, Color color)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), color); Fill(new Rect(r.x, r.yMax - 1, r.width, 1), color);
            Fill(new Rect(r.x, r.y, 1, r.height), color); Fill(new Rect(r.xMax - 1, r.y, 1, r.height), color);
        }
        internal static void Texture(Rect rect, Texture2D texture, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, texture); GUI.color = old;
        }
        internal void Hex(float x, float y, float radius, Color fill, Color edge)
        {
            var r = new Rect(x - radius, y - radius, radius * 2, radius * 2);
            Texture(r, HexFill, fill); Texture(r, HexEdge, edge);
        }
        internal void Icon(int perk, float x, float y, float size, Color tint) => Texture(new Rect(x - size / 2, y - size / 2, size, size), Icons[perk], tint);
        internal static void Segment(Vector2 a, Vector2 b, Color color, float width = 1)
        {
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y, Vector2.Distance(a, b), width), color);
            GUI.matrix = old;
        }
        public void Dispose()
        {
            foreach (var icon in Icons) UnityEngine.Object.Destroy(icon);
            UnityEngine.Object.Destroy(Lock); UnityEngine.Object.Destroy(HexFill); UnityEngine.Object.Destroy(HexEdge); UnityEngine.Object.Destroy(Grain);
        }
    }
}
