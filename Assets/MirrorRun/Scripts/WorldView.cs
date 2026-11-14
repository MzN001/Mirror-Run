using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // Draws one world from its Grid. Eli's world is the same code under a parent with scale.y = -1.
    public partial class WorldView : MonoBehaviour
    {
        public Grid g;
        public bool eli;
        LevelDef L;
        Color accent, otherAccent, tileC, edgeC, spikeC;
        SpriteRenderer overlay;
        public float blend;
        float crackT = -1;
        readonly Dictionary<int, List<SpriteRenderer>> tiles = new Dictionary<int, List<SpriteRenderer>>();
        readonly List<Item> items = new List<Item>();
        public readonly List<Vector3> exitPoints = new List<Vector3>();
        public float exitGlow;

        class Item
        {
            public char c; public int x, r;
            public Transform t, t2;
            public SpriteRenderer a, b, glow;
            public List<SpriteRenderer> more = new List<SpriteRenderer>();
            public float anim; public Vector3 bp;
        }

        public static WorldView Create(Transform parent, Grid g, bool eli, LevelDef L, int seed)
        {
            var go = new GameObject(eli ? "EliWorld" : "MinaWorld");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(-g.W / 2f, 0, 0);
            go.transform.localScale = new Vector3(1, eli ? -1 : 1, 1);
            var v = go.AddComponent<WorldView>();
            v.Build(g, eli, L, seed);
            return v;
        }

        void Build(Grid g, bool eli, LevelDef L, int seed)
        {
            this.g = g; this.eli = eli; this.L = L;
            accent = eli ? Pal.EliAccent : Pal.MinaAccent;
            otherAccent = eli ? Pal.MinaAccent : Pal.EliAccent;
            tileC = eli ? Pal.EliTile : Pal.MinaTile;
            edgeC = eli ? Pal.EliEdge : Pal.MinaEdge;
            spikeC = eli ? Pal.EliSpike : Pal.MinaSpike;
            int W = g.W, H = g.H;
            var T = transform;

            Color far = eli ? (L.storm ? Pal.EliStormFar : Pal.EliSkyFar) : (L.storm ? Pal.MinaStormFar : Pal.MinaSkyFar);
            Color near = eli ? (L.storm ? Pal.EliStormNear : Pal.EliSkyNear) : (L.storm ? Pal.MinaStormNear : Pal.MinaSkyNear);
            skyNear = near; skyFar = far;
            Art.Quad("sky", T, Art.Gradient(near, far), Color.white, new Vector2(W / 2f, (H + 30) / 2f - 1), new Vector2(W + 70, H + 30), -100);

            // Far layer: moves slower than the camera for depth.
            farT = new GameObject("far").transform; farT.SetParent(T, false);

            bool inside = IsInterior(L.scene);
            if (!inside)
            {
                // sun / moon, mirrored positions
                float ox = eli ? 6f : 25f;
                Color orb = eli ? new Color(0.6f, 0.75f, 1f) : new Color(1f, 0.85f, 0.5f);
                Art.Quad("orbGlow", farT, Art.Glow, Art.A(orb, L.storm ? 0.15f : 0.45f), new Vector2(ox, H - 2f), new Vector2(7, 7), -95, true);
                Art.Quad("orb", farT, Art.Circle, Art.A(Color.Lerp(orb, Color.white, .5f), L.storm ? 0.2f : 0.8f), new Vector2(ox, H - 2f), new Vector2(1.6f, 1.6f), -94);
            }

            // Skyline: same random houses in both worlds, mirrored. Parallel universes.
            var rnd = new System.Random(seed);
            float x = -4;
            Color houseC = Color.Lerp(near, eli ? Color.black : new Color(0.55f, 0.3f, 0.25f), eli ? 0.45f : 0.35f);
            while (!inside && L.scene != "crack" && x < W + 4)
            {
                float w = 2 + (float)rnd.NextDouble() * 3f, h = 1.5f + (float)rnd.NextDouble() * 4.5f;
                float hx = eli ? W - x - w : x;
                Art.Quad("house", farT, Art.Px, Art.A(houseC, 0.55f), new Vector2(hx + w / 2, 1 + h / 2), new Vector2(w, h), -90);
                Art.Quad("roof", farT, Art.Tri, Art.A(houseC, 0.55f), new Vector2(hx + w / 2, 1 + h + 0.45f), new Vector2(w + 0.3f, 0.9f), -90);
                for (int wy = 0; wy < (int)(h / 1.2f); wy++)
                    for (int wx = 0; wx < (int)(w / 1.1f); wx++)
                    {
                        bool lit = rnd.NextDouble() < 0.5;
                        Color wc = eli ? (lit ? new Color(0.4f, 0.7f, 1f, 0.35f) : new Color(0.2f, 0.25f, 0.4f, 0.3f))
                                       : (lit ? new Color(1f, 0.95f, 0.7f, 0.6f) : new Color(0.8f, 0.5f, 0.4f, 0.35f));
                        Art.Quad("win", farT, Art.Px, wc, new Vector2(hx + 0.55f + wx * 1.1f, 1.7f + wy * 1.2f), new Vector2(0.4f, 0.55f), -89);
                    }
                x += w + 0.3f + (float)rnd.NextDouble() * 1.5f;
            }

            Dress(seed);

            for (int tx = 0; tx < W; tx++)
                for (int r = 0; r < H; r++)
                    BuildTile(tx, r);

            if (L.final)
            {
                int cxm = g.W / 2; var it = new Item { c = 'C', x = cxm, r = 0 };
                it.glow = Art.Quad("crackGlow", T, Art.Glow, Art.A(Color.white, 0.5f), new Vector2(cxm, 0.2f), new Vector2(3.5f, 2.2f), 3, true);
                it.a = Art.Quad("crack", T, Art.Px, Art.A(Color.white, 0.8f), new Vector2(cxm, 0.3f), new Vector2(0.12f, 0.6f), 4, true);
                items.Add(it);
            }

            overlay = Art.Quad("dawn", T, Art.Gradient(Pal.DawnNear, Pal.DawnFar), Art.A(Color.white, 0), new Vector2(W / 2f, (H + 30) / 2f - 1), new Vector2(W + 70, H + 30), 18);
        }

        bool SolidChar(char c) => c == '#' || c == '%';

        void BuildTile(int x, int r)
        {
            char c = g.At(x, r);
            var T = transform;
            Vector2 ctr = new Vector2(x + .5f, r + .5f);
            int key = x * 100 + r;
            switch (c)
            {
                case '#':
                {
                    var list = new List<SpriteRenderer>();
                    // textured material, darker the deeper it sits under other tiles
                    int depth = 0;
                    for (int k = 1; k <= 3; k++) if (SolidChar(g.At(x, r + k))) depth++; else break;
                    float var = 0.93f + 0.12f * Mathf.PerlinNoise(x * 0.37f + (eli ? 50 : 0), r * 0.41f);
                    float shade = var * (1f - 0.12f * depth);
                    int variant = (x * 7 + r * 13 + (eli ? 3 : 0)) & 3;
                    Color tint = MaterialTint() * shade; tint.a = 1;
                    list.Add(Art.Quad("tile", T, Art.TileSprite(TileKind(), variant), tint, ctr, new Vector2(1.02f, 1.02f), 0));
                    bool exposed = !SolidChar(g.At(x, r + 1)) && !(x < 0);
                    if (exposed)
                    {
                        list.Add(Art.Quad("edge", T, Art.Px, Art.A(edgeC, 0.85f), new Vector2(x + .5f, r + 0.95f), new Vector2(1.02f, 0.09f), 1));
                        list.Add(Art.Quad("lip", T, Art.Shade, Art.A(Color.white, 0.12f), new Vector2(x + .5f, r + 0.82f), new Vector2(1.02f, 0.18f), 1, false, 180));
                        string ek = EdgeKind();
                        if (ek != null)
                        {
                            var deco = Art.Quad("deco", T, Art.EdgeSprite(ek), EdgeTint(ek), new Vector2(x + .5f, r + 0.9f), new Vector2(1.05f, ek == "snow" ? 0.4f : 0.45f), 3);
                            if (((x * 31 + r * 17) & 1) == 1) deco.transform.localScale = new Vector3(-deco.transform.localScale.x, deco.transform.localScale.y, 1);
                        }
                    }
                    // soft shadow under overhangs
                    if (r > 0 && !SolidChar(g.At(x, r - 1)) && g.At(x, r - 1) != 'v')
                        list.Add(Art.Quad("under", T, Art.Shade, Art.A(Color.white, 0.35f), new Vector2(x + .5f, r - 0.25f), new Vector2(1.02f, 0.5f), -1, false, 180));
                    if (r == 0) list.Add(Art.Quad("deep", T, Art.Px, Art.A(Color.black, 0.25f), new Vector2(x + .5f, 0.15f), new Vector2(1.02f, 0.3f), 1));
                    tiles[key] = list;
                    break;
                }
                case '%':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("crumble").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder; it.bp = ctr;
                    it.a = Art.Quad("base", holder, Art.TileSprite(TileKind(), 2), Color.Lerp(MaterialTint(), edgeC, 0.15f), Vector2.zero, new Vector2(1.0f, 1.0f), 0);
                    it.more.Add(Art.Quad("crack1", holder, Art.Px, Art.A(Color.black, 0.45f), new Vector2(-0.1f, 0.05f), new Vector2(0.05f, 0.7f), 1, false, 30));
                    it.more.Add(Art.Quad("crack2", holder, Art.Px, Art.A(Color.black, 0.45f), new Vector2(0.2f, -0.1f), new Vector2(0.05f, 0.5f), 1, false, -40));
                    it.more.Add(Art.Quad("edge", holder, Art.Px, Art.A(edgeC, 0.8f), new Vector2(0, 0.43f), new Vector2(1.0f, 0.12f), 1));
                    items.Add(it);
                    break;
                }
                case '^':
                case 'v':
                {
                    bool up = c == '^';
                    float y = up ? r + 0.22f : r + 0.78f;
                    for (int k = 0; k < 2; k++)
                    {
                        var s = Art.Quad("spike", T, Art.Tri, spikeC, new Vector2(x + 0.27f + k * 0.46f, y), new Vector2(0.46f, 0.46f), 2);
                        if (!up) s.transform.localScale = new Vector3(s.transform.localScale.x, -s.transform.localScale.y, 1);
                    }
                    if (!up) Art.Quad("mount", T, Art.Px, tileC, new Vector2(x + .5f, r + 0.97f), new Vector2(1f, 0.06f), 2);
                    break;
                }
                case 'E':
                {
                    if (L.final) break;
                    var it = new Item { c = c, x = x, r = r };
                    it.glow = Art.Quad("exitGlow", T, Art.Glow, Art.A(accent, 0.35f), new Vector2(x + .5f, r + 0.9f), new Vector2(2.6f, 3.4f), 3, true);
                    it.a = Art.Quad("door", T, Art.Round, Art.A(accent, 0.6f), new Vector2(x + .5f, r + 0.78f), new Vector2(0.84f, 1.56f), 4);
                    it.b = Art.Quad("doorIn", T, Art.Round, Art.A(Color.white, 0.55f), new Vector2(x + .5f, r + 0.74f), new Vector2(0.58f, 1.36f), 5, true);
                    items.Add(it);
                    exitPoints.Add(new Vector3(x + .5f, r + 0.8f));
                    break;
                }
                case 'a': case 'b': case 'd':
                {
                    var it = new Item { c = c, x = x, r = r };
                    Art.Quad("post", T, Art.Px, Color.Lerp(tileC, Color.black, 0.3f), new Vector2(x + .5f, r + 0.15f), new Vector2(0.5f, 0.3f), 5);
                    var holder = new GameObject("handle").transform; holder.SetParent(T, false); holder.localPosition = new Vector2(x + .5f, r + 0.28f);
                    it.t = holder;
                    Art.Quad("stick", holder, Art.Px, edgeC, new Vector2(0, 0.25f), new Vector2(0.08f, 0.5f), 6);
                    it.a = Art.Quad("knob", holder, Art.Circle, accent, new Vector2(0, 0.52f), new Vector2(0.24f, 0.24f), 7);
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(accent, 0.35f), new Vector2(0, 0.52f), new Vector2(1.4f, 1.4f), 6, true);
                    holder.localRotation = Quaternion.Euler(0, 0, 35);
                    items.Add(it);
                    break;
                }
                case 'A': case 'B': case 'D':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("gate").transform; holder.SetParent(T, false); holder.localPosition = new Vector2(x + .5f, r);
                    it.t = holder;
                    it.a = Art.Quad("bar", holder, Art.Px, Art.A(Color.Lerp(otherAccent, tileC, 0.25f), 0.92f), new Vector2(0, 0.5f), new Vector2(0.55f, 1.02f), 3);
                    it.b = Art.Quad("core", holder, Art.Px, Art.A(otherAccent, 0.9f), new Vector2(0, 0.5f), new Vector2(0.12f, 1.02f), 4, true);
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(otherAccent, 0.2f), new Vector2(0, 0.5f), new Vector2(1.6f, 1.6f), 2, true);
                    items.Add(it);
                    break;
                }
                case 'o':
                {
                    var it = new Item { c = c, x = x, r = r };
                    Art.Quad("post", T, Art.Px, Color.Lerp(tileC, Color.black, 0.3f), new Vector2(x + .5f, r + 0.25f), new Vector2(0.08f, 0.5f), 5);
                    Art.Quad("cage", T, Art.Round, Color.Lerp(tileC, Color.black, 0.2f), new Vector2(x + .5f, r + 0.7f), new Vector2(0.4f, 0.48f), 5);
                    it.a = Art.Quad("flame", T, Art.Circle, Art.A(accent, 0.5f), new Vector2(x + .5f, r + 0.7f), new Vector2(0.24f, 0.24f), 6);
                    it.glow = Art.Quad("halo", T, Art.Glow, Art.A(accent, 0.15f), new Vector2(x + .5f, r + 0.7f), new Vector2(1.6f, 1.6f), 4, true);
                    items.Add(it);
                    break;
                }
                case '+':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("ghost").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder;
                    it.a = Art.Quad("fill", holder, Art.Px, Art.A(otherAccent, 0.06f), Vector2.zero, new Vector2(0.96f, 0.96f), 1);
                    float th = 0.05f;
                    it.more.Add(Art.Quad("e", holder, Art.Px, Art.A(otherAccent, 0.3f), new Vector2(0, 0.48f), new Vector2(0.96f, th), 2));
                    it.more.Add(Art.Quad("e", holder, Art.Px, Art.A(otherAccent, 0.3f), new Vector2(0, -0.48f), new Vector2(0.96f, th), 2));
                    it.more.Add(Art.Quad("e", holder, Art.Px, Art.A(otherAccent, 0.3f), new Vector2(0.48f, 0), new Vector2(th, 0.96f), 2));
                    it.more.Add(Art.Quad("e", holder, Art.Px, Art.A(otherAccent, 0.3f), new Vector2(-0.48f, 0), new Vector2(th, 0.96f), 2));
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(otherAccent, 0f), Vector2.zero, new Vector2(2.2f, 2.2f), 0, true);
                    it.anim = Random.Range(0f, 0.25f);
                    items.Add(it);
                    break;
                }
                case 'x':
                {
                    // crate: planks, a cross brace, and a crack hint that says "dash me"
                    var it = new Item { c = c, x = x, r = r, bp = ctr };
                    var holder = new GameObject("crate").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder;
                    Color wood = eli ? new Color(0.42f, 0.5f, 0.68f) : new Color(0.72f, 0.5f, 0.3f);
                    it.a = Art.Quad("box", holder, Art.TileSprite("wood", (x + r) & 3), wood, Vector2.zero, new Vector2(0.96f, 0.96f), 2);
                    it.more.Add(Art.Quad("frameT", holder, Art.Px, Color.Lerp(wood, Color.black, 0.45f), new Vector2(0, 0.43f), new Vector2(0.96f, 0.1f), 3));
                    it.more.Add(Art.Quad("frameB", holder, Art.Px, Color.Lerp(wood, Color.black, 0.45f), new Vector2(0, -0.43f), new Vector2(0.96f, 0.1f), 3));
                    it.more.Add(Art.Quad("brace", holder, Art.Px, Color.Lerp(wood, Color.black, 0.35f), Vector2.zero, new Vector2(1.2f, 0.1f), 3, false, 45));
                    it.glow = Art.Quad("hint", holder, Art.Glow, Art.A(accent, 0.0f), Vector2.zero, new Vector2(1.6f, 1.6f), 1, true);
                    items.Add(it);
                    break;
                }
                case 'S':
                {
                    // spring: a coiled pad that glows
                    var it = new Item { c = c, x = x, r = r, bp = new Vector2(x + .5f, r) };
                    var holder = new GameObject("spring").transform; holder.SetParent(T, false); holder.localPosition = it.bp;
                    it.t = holder;
                    Art.Quad("base", holder, Art.Round, Color.Lerp(tileC, Color.black, 0.2f), new Vector2(0, 0.06f), new Vector2(0.8f, 0.14f), 5);
                    for (int k = 0; k < 3; k++)
                        Art.Quad("coil", holder, Art.Px, Art.A(edgeC, 0.9f), new Vector2(0, 0.14f + k * 0.08f), new Vector2(0.5f, 0.04f), 5, false, k % 2 == 0 ? 12 : -12);
                    it.a = Art.Quad("pad", holder, Art.Round, Color.Lerp(accent, Color.white, 0.3f), new Vector2(0, 0.4f), new Vector2(0.86f, 0.16f), 6);
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(accent, 0.45f), new Vector2(0, 0.45f), new Vector2(2f, 1.4f), 4, true);
                    items.Add(it);
                    break;
                }
                case 'r':
                {
                    // dash crystal
                    var it = new Item { c = c, x = x, r = r, bp = ctr };
                    var holder = new GameObject("crystal").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder;
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(new Color(0.6f, 1f, 0.75f), 0.6f), Vector2.zero, new Vector2(2.2f, 2.2f), 6, true);
                    it.a = Art.Quad("gem", holder, Art.Px, new Color(0.75f, 1f, 0.85f), Vector2.zero, new Vector2(0.36f, 0.5f), 8, false, 0);
                    it.b = Art.Quad("core", holder, Art.Px, Color.white, Vector2.zero, new Vector2(0.14f, 0.24f), 9, true);
                    items.Add(it);
                    break;
                }
                case '$':
                {
                    var it = new Item { c = c, x = x, r = r, bp = new Vector2(x + .5f, r + 0.6f) };
                    var holder = new GameObject("rift").transform; holder.SetParent(T, false); holder.localPosition = it.bp;
                    it.t = holder;
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(Pal.Rift, 0.6f), Vector2.zero, new Vector2(3f, 3f), 6, true);
                    it.a = Art.Quad("gem", holder, Art.Px, new Color(0.97f, 0.92f, 1f), Vector2.zero, new Vector2(0.45f, 0.45f), 8, false, 45);
                    it.b = Art.Quad("ring", holder, Art.Ring, Art.A(Pal.Rift, 0.8f), Vector2.zero, new Vector2(1.1f, 1.1f), 7, true);
                    items.Add(it);
                    break;
                }
                case '&':
                {
                    var it = new Item { c = c, x = x, r = r, bp = ctr };
                    var holder = new GameObject("shard").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder;
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(Color.white, 0.5f), Vector2.zero, new Vector2(1.6f, 1.6f), 6, true);
                    it.a = Art.Quad("s1", holder, Art.Px, Color.white, Vector2.zero, new Vector2(0.28f, 0.28f), 8, false, 45);
                    it.b = Art.Quad("s2", holder, Art.Px, Art.A(accent, 1f), Vector2.zero, new Vector2(0.14f, 0.14f), 9, false, 45);
                    items.Add(it);
                    break;
                }
                case '.':
                    if (r == 0)
                    {
                        Art.Quad("void", T, Art.Px, new Color(0.02f, 0f, 0.05f, 0.92f), ctr, new Vector2(1.02f, 1.02f), 0);
                        Art.Quad("voidGlow", T, Art.Glow, new Color(0.6f, 0.3f, 1f, 0.25f), new Vector2(x + .5f, 0f), new Vector2(1.6f, 1.2f), 1, true);
                    }
                    break;
            }
        }

        public void OpenCrack() { crackT = 0; }

        public void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            foreach (var it in items)
            {
                switch (it.c)
                {
                    case '%':
                    {
                        float ct = g.crumble[it.x, it.r];
                        if (g.fallen[it.x, it.r])
                        {
                            it.anim += dt;
                            it.t.localPosition = it.bp + new Vector3(0, -it.anim * it.anim * 12f, 0);
                            float a = Mathf.Clamp01(1 - it.anim * 2f);
                            it.a.color = Art.A(it.a.color, a);
                            foreach (var s in it.more) s.color = Art.A(s.color, a * 0.8f);
                        }
                        else if (ct >= 0)
                        {
                            float k = ct / Sim.CrumbleTime;
                            it.t.localPosition = it.bp + (Vector3)(Random.insideUnitCircle * 0.06f * k);
                            it.a.color = Color.Lerp(Color.Lerp(MaterialTint(), edgeC, 0.15f), new Color(1f, 0.4f, 0.3f), k * 0.5f);
                        }
                        break;
                    }
                    case 'E':
                    {
                        float pulse = 0.5f + 0.5f * Mathf.Sin(t * 2.5f);
                        it.glow.color = Art.A(accent, 0.25f + 0.15f * pulse + exitGlow * 0.5f);
                        it.b.color = Art.A(Color.white, 0.35f + 0.2f * pulse + exitGlow * 0.4f);
                        break;
                    }
                    case 'a': case 'b': case 'd':
                    {
                        bool used = g.used[it.x, it.r];
                        float target = used ? -35 : 35;
                        float cur = it.t.localEulerAngles.z; if (cur > 180) cur -= 360;
                        it.t.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(cur, target, dt * 14));
                        it.glow.color = Art.A(accent, used ? 0.7f + 0.2f * Mathf.Sin(t * 6) : 0.25f + 0.15f * Mathf.Sin(t * 3));
                        break;
                    }
                    case 'A': case 'B': case 'D':
                    {
                        bool open = g.open.Contains(it.c);
                        if (open) it.anim = Mathf.MoveTowards(it.anim, 1, dt * 2.5f);
                        float k = 1 - it.anim;
                        it.t.localScale = new Vector3(1 + it.anim * 0.6f, Mathf.Max(0.0001f, k), 1);
                        it.a.color = Art.A(it.a.color, 0.92f * k);
                        it.b.color = Art.A(otherAccent, (0.6f + 0.3f * Mathf.Sin(t * 4 + it.r)) * k);
                        it.glow.color = Art.A(otherAccent, 0.2f * k + it.anim * (1 - it.anim) * 2f);
                        break;
                    }
                    case 'o':
                    {
                        bool lit = g.used[it.x, it.r];
                        float fl = 0.85f + 0.15f * Mathf.PerlinNoise(t * 6, it.x);
                        it.a.color = lit ? Color.Lerp(accent, Color.white, 0.4f) : Art.A(accent, 0.35f + 0.1f * Mathf.Sin(t * 2));
                        it.anim = Mathf.MoveTowards(it.anim, lit ? 1 : 0, dt * 3);
                        it.glow.color = Art.A(accent, Mathf.Lerp(0.15f, 0.7f * fl, it.anim));
                        Art.Size(it.glow, Vector2.one * Mathf.Lerp(1.6f, 5.5f, it.anim) * fl);
                        break;
                    }
                    case '+':
                    {
                        if (g.ghostsLit) it.anim += dt * 3f; // anim starts slightly random for a staggered pop
                        float k = Mathf.Clamp01(it.anim - 0.25f);
                        float pop = 1 + Mathf.Sin(k * Mathf.PI) * 0.25f;
                        it.t.localScale = new Vector3(pop, pop, 1);
                        float sh = 0.5f + 0.5f * Mathf.Sin(t * 2 + it.x * 0.7f);
                        it.a.color = Art.A(Color.Lerp(otherAccent, Color.white, 0.15f), Mathf.Lerp(0.06f + 0.04f * sh, 0.85f, k));
                        foreach (var s in it.more) s.color = Art.A(Color.Lerp(otherAccent, Color.white, k * 0.6f), Mathf.Lerp(0.25f + 0.15f * sh, 1f, k));
                        it.glow.color = Art.A(otherAccent, k * (0.3f + 0.1f * sh));
                        break;
                    }
                    case 'x':
                    {
                        bool gone = g.fallen[it.x, it.r];
                        if (gone && it.t.gameObject.activeSelf) it.t.gameObject.SetActive(false);
                        else if (!gone) it.glow.color = Art.A(accent, 0.12f + 0.08f * Mathf.Sin(t * 3f + it.x));
                        break;
                    }
                    case 'S':
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(t * 4f + it.x);
                        it.glow.color = Art.A(accent, 0.3f + 0.25f * p);
                        it.a.transform.localPosition = new Vector3(0, 0.38f + 0.04f * p, 0);
                        break;
                    }
                    case 'r':
                    {
                        bool used = g.used[it.x, it.r];
                        it.anim = Mathf.MoveTowards(it.anim, used ? 0 : 1, dt * (used ? 8f : 3f));
                        it.t.localPosition = it.bp + new Vector3(0, Mathf.Sin(t * 3f + it.x) * 0.1f, 0);
                        it.t.localScale = Vector3.one * Mathf.Max(0.0001f, it.anim);
                        it.a.transform.localRotation = Quaternion.Euler(0, 0, 45);
                        it.b.color = Art.A(Color.white, 0.6f + 0.4f * Mathf.Sin(t * 8f));
                        it.glow.color = Art.A(new Color(0.6f, 1f, 0.75f), (0.4f + 0.2f * Mathf.Sin(t * 5f)) * it.anim);
                        break;
                    }
                    case '$':
                    {
                        bool used = g.used[it.x, it.r];
                        if (used) it.anim += dt * 2.5f;
                        float k = Mathf.Clamp01(1 - it.anim);
                        it.t.localPosition = it.bp + new Vector3(0, Mathf.Sin(t * 2) * 0.12f, 0);
                        it.t.localScale = Vector3.one * (k + Mathf.Clamp01(it.anim) * 2.5f * k);
                        it.a.transform.localRotation = Quaternion.Euler(0, 0, 45 + t * 90);
                        it.b.transform.localRotation = Quaternion.Euler(0, 0, -t * 60);
                        Art.Size(it.b, Vector2.one * (1.0f + 0.15f * Mathf.Sin(t * 5)));
                        it.glow.color = Art.A(Pal.Rift, (0.5f + 0.2f * Mathf.Sin(t * 5)) * k);
                        it.a.color = Art.A(it.a.color, k); it.b.color = Art.A(Pal.Rift, 0.8f * k);
                        break;
                    }
                    case '&':
                    {
                        bool used = g.used[it.x, it.r];
                        if (used) it.anim += dt * 3f;
                        float k = Mathf.Clamp01(1 - it.anim);
                        it.t.localPosition = it.bp + new Vector3(0, Mathf.Sin(t * 2.5f + it.x) * 0.12f + it.anim * 0.8f, 0);
                        it.a.transform.localRotation = Quaternion.Euler(0, 0, 45 + t * 70);
                        it.b.transform.localRotation = Quaternion.Euler(0, 0, 45 - t * 120);
                        it.t.localScale = Vector3.one * (1 + it.anim);
                        it.a.color = Art.A(Color.white, k); it.b.color = Art.A(accent, k);
                        it.glow.color = Art.A(Color.white, (0.35f + 0.15f * Mathf.Sin(t * 4)) * k);
                        break;
                    }
                    case 'C':
                    {
                        float p = 0.5f + 0.5f * Mathf.Sin(t * 3);
                        float open = crackT < 0 ? 0 : Mathf.Clamp01(crackT);
                        it.glow.color = Art.A(Color.white, 0.35f + 0.2f * p + open * 0.5f);
                        Art.Size(it.glow, new Vector2(3.5f + open * 6, 2.2f + open * 3));
                        Art.Size(it.a, new Vector2(0.12f + open * 1.6f, 0.6f + open * 0.6f));
                        break;
                    }
                }
            }

            if (crackT >= 0)
            {
                crackT += dt;
                float a = Mathf.Clamp01(1 - crackT);
                foreach (int cx in new[] { g.W / 2 - 1, g.W / 2 })
                    if (tiles.TryGetValue(cx * 100, out var list))
                        foreach (var s in list) s.color = Art.A(s.color, a);
            }

            overlay.color = Art.A(Color.white, blend * 0.75f);
            UpdateDressing(t, dt);
        }
    }
}
