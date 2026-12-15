using UnityEngine;

namespace LastLight
{
    /// <summary>
    /// Procedurally generated placeholder art (no external assets needed): flat sprites, rounded UI panels and
    /// world-space text. Swap for real art later by replacing these factory methods.
    /// </summary>
    public static class Art
    {
        private static Sprite square, circle, rounded;
        private static Font font;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            square = circle = rounded = null;
            font = null;
        }

        public static Font Font
        {
            get
            {
                if (font == null)
                {
                    font = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }

                return font;
            }
        }

        /// <summary>1x1 world unit white square.</summary>
        public static Sprite Square
        {
            get
            {
                if (square == null)
                {
                    Texture2D texture = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
                    Color[] px = new Color[16];
                    for (int index = 0; index < px.Length; index++)
                    {
                        px[index] = Color.white;
                    }

                    texture.SetPixels(px);
                    texture.Apply();
                    square = Sprite.Create(texture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);
                }
                return square;
            }
        }

        /// <summary>1 world unit wide white circle.</summary>
        public static Sprite Circle
        {
            get
            {
                if (circle == null)
                {
                    circle = MakeRounded(64, 32, 64f, false);
                }

                return circle;
            }
        }

        /// <summary>9-sliced rounded rectangle for UI panels and buttons.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (rounded == null)
                {
                    rounded = MakeRounded(48, 14, 100f, true);
                }

                return rounded;
            }
        }

        private static Sprite MakeRounded(int size, float radius, float ppu, bool sliced)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Color[] px = new Color[size * size];
            float half = size / 2f;
            for (int row = 0; row < size; row++)
            {
                for (int column = 0; column < size; column++)
                {
                    float dx = Mathf.Max(Mathf.Abs(column + 0.5f - half) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(row + 0.5f - half) - (half - radius), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    px[row * size + column] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(px);
            texture.Apply();
            Vector4 border = sliced ? new Vector4(radius, radius, radius, radius) : Vector4.zero;
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect, border);
        }

        // ------------------------------------------------------------------ world objects

        public static SpriteRenderer Box(Transform parent, string name, Vector2 center, Vector2 size, Color color, int order, bool round = false)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = round ? Circle : Square;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        public static TextMesh Text(Transform parent, string content, Vector2 center, float size, Color color, int order, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            GameObject go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(center.x, center.y, 0f);
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.fontSize = 64;
            tm.characterSize = size / 6.4f; // ~ line height in world units for fontSize 64
            tm.anchor = anchor;
            tm.alignment = anchor == TextAnchor.MiddleCenter ? TextAlignment.Center : TextAlignment.Left;
            tm.color = color;
            tm.text = content;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = Font.material;
            mr.sortingOrder = order;
            return tm;
        }
    }
}
