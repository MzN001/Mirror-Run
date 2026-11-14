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

        // ------------------------------------------------------------------ detailed materials
        // Greyscale surface textures (tinted per world by the sprite colour), 64 px per tile.
        static readonly System.Collections.Generic.Dictionary<string, Sprite> cache = new System.Collections.Generic.Dictionary<string, Sprite>();

        static Sprite Cached(string key, System.Func<Sprite> make)
        {
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = make(); cache[key] = s; return s;
        }

        static float H(float x, float y) { float h = Mathf.Sin(x * 127.1f + y * 311.7f) * 43758.5453f; return h - Mathf.Floor(h); }

        static float Fbm(float x, float y, int oct = 4)
        {
            float a = 0.5f, s = 0, f = 1;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f + 17.3f * i, y * f + 9.1f * i); f *= 2; a *= 0.5f; }
            return s;
        }

        // kind: brick, wood, shingle, stone, crystal. variant: 0..3
        public static Sprite TileSprite(string kind, int variant) => Cached("tile_" + kind + variant, () =>
        {
            float vo = variant * 13.7f;
            var t = Tex(64, 64, (u, v) =>
            {
                float n = Fbm(u * 3 + vo, v * 3 + vo);
                float l;
                switch (kind)
                {
                    case "brick":
                    {
                        int row = Mathf.FloorToInt(v * 4);
                        float bu = u * 2 + (row % 2 == 0 ? 0 : 0.5f);
                        int col = Mathf.FloorToInt(bu);
                        float fu = bu - col, fv = v * 4 - row;
                        float mortar = Mathf.Min(Mathf.Min(fu, 1 - fu) * 2.2f, Mathf.Min(fv, 1 - fv) * 1.1f);
                        float face = 0.78f + (H(col + vo, row) - 0.5f) * 0.16f + (n - 0.5f) * 0.22f;
                        face += fv > 0.82f ? 0.08f : 0; face -= fv < 0.16f ? 0.08f : 0;   // bevel
                        l = mortar < 0.06f ? 0.5f + n * 0.1f : face;
                        break;
                    }
                    case "wood":
                    {
                        int row = Mathf.FloorToInt(v * 3);
                        float fv = v * 3 - row;
                        float grain = Mathf.Sin((u * 9 + Fbm(u * 2 + row, v * 8 + vo, 3) * 5) * 6.283f) * 0.05f;
                        float plank = 0.8f + (H(row + vo, 3) - 0.5f) * 0.14f + grain + (n - 0.5f) * 0.1f;
                        float seam = Mathf.Min(fv, 1 - fv);
                        l = seam < 0.04f ? 0.48f : plank + (fv > 0.85f ? 0.05f : 0);
                        float nail = Vector2.Distance(new Vector2(u, fv), new Vector2(0.1f + 0.8f * (row % 2), 0.5f));
                        if (nail < 0.025f) l = 0.45f;
                        float joint = Mathf.Abs(u - (0.3f + H(row, vo) * 0.5f));
                        if (joint < 0.012f) l = 0.5f;
                        break;
                    }
                    case "shingle":
                    {
                        int row = Mathf.FloorToInt(v * 4);
                        float su = u * 4 + (row % 2 == 0 ? 0 : 0.5f);
                        float fu = su - Mathf.Floor(su), fv = v * 4 - row;
                        float curve = 0.25f * (1 - Mathf.Pow(2 * fu - 1, 2));
                        float edge = fv - curve;
                        l = 0.75f + (H(Mathf.Floor(su) + vo, row) - 0.5f) * 0.18f + (n - 0.5f) * 0.15f + fv * 0.12f;
                        if (edge < 0.08f && edge > -0.05f) l = 0.45f;
                        break;
                    }
                    case "stone":
                    {
                        // cobbles: a jittered grid of rounded stones
                        float best = 9, second = 9; float id = 0;
                        for (int gx = -1; gx <= 2; gx++)
                            for (int gy = -1; gy <= 2; gy++)
                            {
                                Vector2 p = new Vector2((gx + 0.2f + 0.6f * H(gx + vo, gy)) / 2f, (gy + 0.2f + 0.6f * H(gy + vo, gx + 5)) / 2f);
                                float dd = Vector2.Distance(new Vector2(u, v), p);
                                if (dd < best) { second = best; best = dd; id = H(gx * 7 + vo, gy * 3); }
                                else if (dd < second) second = dd;
                            }
                        float edgeD = second - best;
                        l = 0.72f + (id - 0.5f) * 0.2f + (n - 0.5f) * 0.2f - best * 0.25f;
                        if (edgeD < 0.035f) l = 0.42f;
                        break;
                    }
                    default: // crystal
                    {
                        float f = Mathf.Abs(Mathf.Sin((u + v * 0.6f + vo) * 7f)) * 0.15f + Mathf.Abs(Mathf.Sin((u * 0.7f - v + vo) * 5f)) * 0.12f;
                        l = 0.55f + f + (n - 0.5f) * 0.1f;
                        if (H(Mathf.Floor(u * 16) + vo, Mathf.Floor(v * 16)) > 0.985f) l = 1f;
                        break;
                    }
                }
                l = Mathf.Clamp01(l);
                return new Color(l, l, l, 1);
            });
            t.wrapMode = TextureWrapMode.Repeat;
            return Make(t, 64);
        });

        // Surface decoration on top of ledges: grass (warm), frost (cold), moss, snow, crystals.
        public static Sprite EdgeSprite(string kind) => Cached("edge_" + kind, () =>
        {
            var rnd = new System.Random(kind.GetHashCode());
            var px = new Color[64 * 32];
            for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
            void Put(int x, int y, Color c) { x = (x + 64) % 64; if (y < 0 || y >= 32) return; var o = px[y * 64 + x]; px[y * 64 + x] = Color.Lerp(o, c, c.a); px[y * 64 + x].a = Mathf.Max(o.a, c.a); }
            if (kind == "grass" || kind == "moss")
            {
                int blades = kind == "grass" ? 46 : 70;
                for (int b = 0; b < blades; b++)
                {
                    int x0 = rnd.Next(64); int hgt = kind == "grass" ? 6 + rnd.Next(16) : 3 + rnd.Next(5);
                    float lean = (float)(rnd.NextDouble() - 0.5) * 0.9f; float shade = 0.7f + (float)rnd.NextDouble() * 0.3f;
                    for (int y = 0; y < hgt; y++)
                    {
                        float k = y / (float)hgt; int x = x0 + Mathf.RoundToInt(lean * y * k * 1.5f);
                        Color c = new Color(shade * (0.75f + 0.25f * k), shade * (0.75f + 0.25f * k), shade * (0.75f + 0.25f * k), 1);
                        Put(x, y, c); if (k < 0.5f) Put(x + 1, y, c);
                    }
                }
                for (int x = 0; x < 64; x++) for (int y = 0; y < 3; y++) Put(x, y, new Color(0.7f, 0.7f, 0.7f, 1));
            }
            else if (kind == "frost" || kind == "snow")
            {
                for (int x = 0; x < 64; x++)
                {
                    int top = kind == "snow" ? 6 + Mathf.RoundToInt(Mathf.PerlinNoise(x * 0.12f, 3) * 6) : 2 + Mathf.RoundToInt(Mathf.PerlinNoise(x * 0.3f, 1) * 3);
                    for (int y = 0; y < top; y++) { float k = y / (float)top; Put(x, y, new Color(0.85f + 0.15f * k, 0.9f + 0.1f * k, 1, 1)); }
                }
                for (int s = 0; s < (kind == "frost" ? 22 : 6); s++)
                {
                    int x0 = rnd.Next(64), hgt = 4 + rnd.Next(9);
                    for (int y = 0; y < hgt; y++) Put(x0, y + 2, new Color(1, 1, 1, 1 - y / (float)hgt));
                    Put(x0 - 1, 3, new Color(1, 1, 1, 0.6f)); Put(x0 + 1, 3, new Color(1, 1, 1, 0.6f));
                }
            }
            else // crystal
            {
                for (int s = 0; s < 9; s++)
                {
                    int x0 = rnd.Next(64), hgt = 6 + rnd.Next(20), wdt = 2 + rnd.Next(3);
                    for (int y = 0; y < hgt; y++)
                    {
                        int w = Mathf.Max(1, Mathf.RoundToInt(wdt * (1 - y / (float)hgt)));
                        for (int x = -w; x <= w; x++) Put(x0 + x, y, new Color(0.8f + 0.2f * (x > 0 ? 1 : 0), 0.85f, 1, 0.9f));
                    }
                }
            }
            var t = new Texture2D(64, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            t.SetPixels(px); t.Apply();
            return Sprite.Create(t, new Rect(0, 0, 64, 32), new Vector2(0.5f, 0f), 64, 0, SpriteMeshType.FullRect);
        });

        // Soft cumulus cloud.
        public static Sprite Cloud(int variant) => Cached("cloud" + variant, () =>
        {
            float vo = variant * 7.3f;
            var t = Tex(128, 64, (u, v) =>
            {
                float dx = (u - 0.5f) * 2, dy = (v - 0.35f) * 2.6f;
                float shape = 1 - (dx * dx + dy * dy * 1.6f);
                float puffs = Fbm(u * 4 + vo, v * 4 + vo, 4);
                float a = Mathf.Clamp01((shape + puffs * 0.9f - 0.75f) * 2.2f);
                float lit = Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(v * 1.4f));
                return new Color(lit, lit, lit, a);
            });
            return Make(t, 64);
        });

        // A light shaft: bright at the source, fading along its length and at its sides.
        public static Sprite Ray => Cached("ray", () =>
        {
            var t = Tex(32, 128, (u, v) =>
            {
                float side = 1 - Mathf.Abs(u - 0.5f) * 2;
                float a = Mathf.Pow(Mathf.Clamp01(side), 1.6f) * Mathf.Pow(v, 1.4f);
                return new Color(1, 1, 1, a);
            });
            return Sprite.Create(t, new Rect(0, 0, 32, 128), new Vector2(0.5f, 1f), 128, 0, SpriteMeshType.FullRect);
        });

        // Vertical shading overlay: dark at the bottom, clear at the top.
        public static Sprite Shade => Cached("shade", () => Make(Tex(4, 64, (u, v) => new Color(0, 0, 0, Mathf.Pow(1 - v, 1.5f))), 64));
    }

    // Colour script. Warm gold world above, cold blue world below. They only mix at the end.
    public static class Pal
    {
        public static readonly Color MinaSkyFar = new Color(0.42f, 0.28f, 0.58f), MinaSkyNear = new Color(1f, 0.58f, 0.32f);
        public static readonly Color MinaStormFar = new Color(0.18f, 0.16f, 0.28f), MinaStormNear = new Color(0.48f, 0.36f, 0.42f);
        public static readonly Color MinaTile = new Color(0.36f, 0.21f, 0.17f), MinaEdge = new Color(1f, 0.78f, 0.48f);
        public static readonly Color MinaAccent = new Color(1f, 0.66f, 0.30f), MinaSpike = new Color(0.55f, 0.12f, 0.12f);
        public static readonly Color MinaCoat = new Color(0.92f, 0.33f, 0.27f), MinaScarf = new Color(1f, 0.82f, 0.30f);
        public static readonly Color MinaHair = new Color(0.33f, 0.18f, 0.12f);

        public static readonly Color EliSkyFar = new Color(0.01f, 0.02f, 0.08f), EliSkyNear = new Color(0.07f, 0.14f, 0.34f);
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
