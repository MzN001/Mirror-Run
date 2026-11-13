using UnityEngine;

namespace MirrorRun
{
    // Every texture in the game is generated here at startup: zero imported art needed.
    public static class Art
    {
        public static Material SpriteMat, AddMat;
        public static Sprite Px, Circle, Glow, Round, Tri, Vignette, Ring;
        static bool done;

        public static void Init()
        {
            // Textures can be destroyed between editor play sessions; rebuild if anything is missing.
            if (done && Px != null && Circle != null && Glow != null && Round != null && Tri != null && Vignette != null && Ring != null
                && SpriteMat != null && AddMat != null) return;
            done = true;
            SpriteMat = Resources.Load<Material>("MR_Sprite");
            if (SpriteMat == null) SpriteMat = new Material(Shader.Find("Sprites/Default"));
            AddMat = Resources.Load<Material>("MR_Additive");
            if (AddMat == null) AddMat = new Material(Shader.Find("Legacy Shaders/Particles/Additive"));

            Px = Make(Tex(4, 4, (u, v) => Color.white, FilterMode.Point), 4);
            Circle = Make(Tex(64, 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f));
                return new Color(1, 1, 1, Mathf.Clamp01((0.5f - d) * 64f));
            }), 64);
            Ring = Make(Tex(64, 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f));
                float a = Mathf.Clamp01((0.5f - d) * 64f) * Mathf.Clamp01((d - 0.42f) * 64f);
                return new Color(1, 1, 1, a);
            }), 64);
            Glow = Make(Tex(64, 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 2f;
                float a = Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f);
                return new Color(1, 1, 1, a);
            }), 64);
            Round = Make(Tex(32, 32, (u, v) =>
            {
                float rr = 0.32f;
                float dx = Mathf.Max(Mathf.Abs(u - .5f) - (.5f - rr), 0), dy = Mathf.Max(Mathf.Abs(v - .5f) - (.5f - rr), 0);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                return new Color(1, 1, 1, Mathf.Clamp01((rr - d) * 32f));
            }), 32);
            Tri = Make(Tex(32, 32, (u, v) =>
            {
                float half = (1f - v) * 0.5f;
                return new Color(1, 1, 1, Mathf.Clamp01((half - Mathf.Abs(u - .5f)) * 32f));
            }), 32);
            Vignette = Make(Tex(64, 64, (u, v) =>
            {
                float d = Vector2.Distance(new Vector2(u, v), new Vector2(.5f, .5f)) * 1.41f;
                return new Color(0, 0, 0, Mathf.SmoothStep(0.45f, 1.05f, d) * 0.6f);
            }), 64);
        }

        static Texture2D Tex(int w, int h, System.Func<float, float, Color> f, FilterMode fm = FilterMode.Bilinear)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = fm };
            var c = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    c[y * w + x] = f((x + .5f) / w, (y + .5f) / h);
            t.SetPixels(c); t.Apply();
            return t;
        }

        static Sprite Make(Texture2D t, float ppu) =>
            Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), ppu, 0, SpriteMeshType.FullRect);

        // Vertical gradient: bottom colour -> top colour.
        public static Sprite Gradient(Color bottom, Color top)
        {
            var t = Tex(4, 128, (u, v) => Color.Lerp(bottom, top, Mathf.SmoothStep(0, 1, v)));
            return Make(t, 128);
        }

        public static SpriteRenderer Quad(string name, Transform parent, Sprite s, Color c, Vector2 pos, Vector2 size,
                                          int order, bool additive = false, float rot = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(pos.x, pos.y, 0);
            go.transform.localRotation = Quaternion.Euler(0, 0, rot);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = s; sr.color = c; sr.sortingOrder = order;
            sr.sharedMaterial = additive ? AddMat : SpriteMat;
            var b = s.bounds.size;
            go.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1);
            return sr;
        }

        public static void Size(SpriteRenderer sr, Vector2 size)
        {
            var b = sr.sprite.bounds.size;
            sr.transform.localScale = new Vector3(size.x / b.x, size.y / b.y, 1);
        }

        public static Color A(Color c, float a) { c.a = a; return c; }
    }

    // Colour script. Warm gold world above, cold blue world below. They only mix at the end.
    public static class Pal
    {
        public static readonly Color MinaSkyFar = new Color(0.98f, 0.58f, 0.42f), MinaSkyNear = new Color(1f, 0.88f, 0.64f);
        public static readonly Color MinaStormFar = new Color(0.30f, 0.28f, 0.38f), MinaStormNear = new Color(0.62f, 0.52f, 0.52f);
        public static readonly Color MinaTile = new Color(0.36f, 0.21f, 0.17f), MinaEdge = new Color(1f, 0.78f, 0.48f);
        public static readonly Color MinaAccent = new Color(1f, 0.66f, 0.30f), MinaSpike = new Color(0.55f, 0.12f, 0.12f);
        public static readonly Color MinaCoat = new Color(0.92f, 0.33f, 0.27f), MinaScarf = new Color(1f, 0.82f, 0.30f);
        public static readonly Color MinaHair = new Color(0.33f, 0.18f, 0.12f);

        public static readonly Color EliSkyFar = new Color(0.02f, 0.03f, 0.08f), EliSkyNear = new Color(0.09f, 0.13f, 0.25f);
        public static readonly Color EliStormFar = new Color(0.01f, 0.01f, 0.04f), EliStormNear = new Color(0.06f, 0.08f, 0.16f);
        public static readonly Color EliTile = new Color(0.20f, 0.26f, 0.42f), EliEdge = new Color(0.50f, 0.86f, 1f);
        public static readonly Color EliAccent = new Color(0.40f, 0.85f, 1f), EliSpike = new Color(0.80f, 0.93f, 1f);
        public static readonly Color EliCoat = new Color(0.30f, 0.66f, 0.98f), EliScarf = new Color(0.90f, 0.96f, 1f);
        public static readonly Color EliHair = new Color(0.12f, 0.13f, 0.20f);

        public static readonly Color Skin = new Color(1f, 0.85f, 0.72f), SkinCold = new Color(0.86f, 0.90f, 1f);
        public static readonly Color DawnFar = new Color(0.99f, 0.80f, 0.74f), DawnNear = new Color(0.88f, 0.84f, 1f);
        public static readonly Color Rift = new Color(0.85f, 0.65f, 1f);
    }
}
