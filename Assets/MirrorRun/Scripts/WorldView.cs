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
            Color houseC = Color.Lerp(near, eli ? new Color(0.01f, 0.02f, 0.06f) : new Color(0.4f, 0.16f, 0.3f), eli ? 0.45f : 0.5f);
            painted = L.name != "HOME" && PaintedBackdrop();   // every level but the house prologue (its window and lightning matter)
            while (!inside && !painted && L.scene != "crack" && x < W + 4)
            {
                float w = 2 + (float)rnd.NextDouble() * 3f, h = 1.5f + (float)rnd.NextDouble() * 4.5f;
                float hx = eli ? W - x - w : x;
                Art.Quad("house", farT, Art.Px, Art.A(houseC, 0.75f), new Vector2(hx + w / 2, 1 + h / 2), new Vector2(w, h), -90);
                Art.Quad("roof", farT, Art.Tri, Art.A(houseC, 0.75f), new Vector2(hx + w / 2, 1 + h + 0.45f), new Vector2(w + 0.3f, 0.9f), -90);
                for (int wy = 0; wy < (int)(h / 1.2f); wy++)
                    for (int wx = 0; wx < (int)(w / 1.1f); wx++)
                    {
                        bool lit = rnd.NextDouble() < 0.5;
                        Color wc = eli ? (lit ? new Color(0.4f, 0.7f, 1f, 0.22f) : new Color(0.2f, 0.25f, 0.4f, 0.12f))
                                       : (lit ? new Color(1f, 0.92f, 0.7f, 0.35f) : new Color(0.8f, 0.5f, 0.4f, 0.15f));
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
                    // Hand-drawn terrain (Kenney, CC0): pick the right 9-slice piece from the neighbours.
                    bool buried = SolidChar(g.At(x, r + 1)) && (r == 0 || SolidChar(g.At(x, r - 1))) && (x == 0 || SolidChar(g.At(x - 1, r))) && (x == g.W - 1 || SolidChar(g.At(x + 1, r)));
                    float dk = buried ? 0.82f : 1f;
                    Color wt = IsInterior(L.scene) ? Color.white : (eli ? new Color(0.78f, 0.66f, 1f) : new Color(1f, 0.86f, 0.6f));   // tiles take the colour of their world
                    if (painted)
                    {
                        // painterly tiles that belong to the backdrop: dark earth + golden moss (Mina), dusky violet stone + glowing crystal (Eli)
                        Color body = eli ? new Color(0.72f, 0.66f, 0.95f) : new Color(0.42f, 0.28f, 0.18f);
                        list.Add(Art.Quad("tile", T, Art.TileSprite("stone", (x * 7 + r * 3) & 3), body * dk + new Color(0, 0, 0, 1 - dk), ctr, new Vector2(1.02f, 1.02f), 0));
                        if (!SolidChar(g.At(x, r + 1)))
                        {
                            Color edge = eli ? new Color(0.92f, 0.8f, 1f) : new Color(1f, 0.82f, 0.35f);
                            list.Add(Art.Quad("edge", T, Art.Px, edge, new Vector2(x + .5f, r + 0.95f), new Vector2(1.02f, 0.1f), 1));
                            list.Add(Art.Quad("edgeGlow", T, Art.Glow, Art.A(edge, 0.35f), new Vector2(x + .5f, r + 1f), new Vector2(1.6f, 0.6f), 1, true));
                            list.Add(Art.Quad("moss", T, Art.EdgeSprite(eli ? "crystal" : "moss"), eli ? new Color(0.8f, 0.6f, 1f, 0.9f) : new Color(1f, 0.85f, 0.4f), new Vector2(x + .5f, r + 0.9f), new Vector2(1.05f, 0.45f), 3));
                        }
                    }
                    else list.Add(Art.Quad("tile", T, TerrainPiece(x, r), new Color(dk * wt.r, dk * wt.g, dk * wt.b, 1f), ctr, new Vector2(1.01f, 1.01f), 0));
                    bool exposed = !SolidChar(g.At(x, r + 1)) && g.At(x, r + 1) != '%';
                    // a little life on top of the ground: bushes, rocks, flowers
                    if (!painted && exposed && r + 1 < g.H && g.At(x, r + 1) == '.' && IsOutdoor())
                    {
                        int h = (x * 73 + r * 37 + (eli ? 11 : 0)) % 9;
                        string deco = h == 0 ? "bush" : h == 4 ? "rock" : h == 7 && !eli ? "mushroom_red" : null;
                        if (deco != null)
                            list.Add(Art.Quad("deco", T, KT(deco), Color.white, new Vector2(x + .5f, r + 1.3f), new Vector2(0.75f, 0.75f), -2));
                    }
                    tiles[key] = list;
                    break;
                }
                case '%':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("crumble").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder; it.bp = ctr;
                    it.a = Art.Quad("base", holder, KT("block_empty_warning"), Color.white, Vector2.zero, new Vector2(1.0f, 1.0f), 0);
                    items.Add(it);
                    break;
                }
                case '^':
                case 'v':
                {
                    bool up = c == '^';
                    var s = Art.Quad("spike", T, KT("spikes"), Color.white, ctr, new Vector2(1f, 1f), 2);
                    if (!up) s.transform.localScale = new Vector3(s.transform.localScale.x, -s.transform.localScale.y, 1);
                    break;
                }
                case 'E':
                {
                    if (L.final) break;
                    var it = new Item { c = c, x = x, r = r };
                    it.glow = Art.Quad("exitGlow", T, Art.Glow, Art.A(accent, 0.35f), new Vector2(x + .5f, r + 1.0f), new Vector2(3f, 3.8f), 3, true);
                    it.a = Art.Quad("door", T, KT("door_open"), Color.white, new Vector2(x + .5f, r + 0.5f), new Vector2(1f, 1f), 4);
                    Art.Quad("doorTop", T, KT("door_open_top"), Color.white, new Vector2(x + .5f, r + 1.5f), new Vector2(1f, 1f), 4);
                    it.b = Art.Quad("doorIn", T, Art.Round, Art.A(Color.white, 0.55f), new Vector2(x + .5f, r + 0.85f), new Vector2(0.5f, 1.4f), 5, true);
                    items.Add(it);
                    exitPoints.Add(new Vector3(x + .5f, r + 0.8f));
                    break;
                }
                case 'a': case 'b': case 'd':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("lever").transform; holder.SetParent(T, false); holder.localPosition = ctr;
                    it.t = holder;
                    it.a = Art.Quad("lever", holder, KT("lever_left"), Color.white, Vector2.zero, new Vector2(1f, 1f), 6);
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(accent, 0.35f), new Vector2(0, 0.1f), new Vector2(1.6f, 1.6f), 5, true);
                    items.Add(it);
                    break;
                }
                case 'A': case 'B': case 'D':
                {
                    var it = new Item { c = c, x = x, r = r };
                    var holder = new GameObject("gate").transform; holder.SetParent(T, false); holder.localPosition = new Vector2(x + .5f, r);
                    it.t = holder;
                    it.a = Art.Quad("bar", holder, KT("block_strong_empty"), Color.Lerp(Color.white, otherAccent, 0.55f), new Vector2(0, 0.5f), new Vector2(1.01f, 1.01f), 3);
                    it.b = Art.Quad("core", holder, Art.Glow, Art.A(otherAccent, 0.6f), new Vector2(0, 0.5f), new Vector2(0.9f, 0.9f), 4, true);
                    it.glow = Art.Quad("glow", holder, Art.Glow, Art.A(otherAccent, 0.2f), new Vector2(0, 0.5f), new Vector2(1.6f, 1.6f), 2, true);
                    items.Add(it);
                    break;
                }
                case 'o':
                {
                    var it = new Item { c = c, x = x, r = r };
                    it.a = Art.Quad("torch", T, KT("torch_off"), Color.white, ctr, new Vector2(1f, 1f), 6);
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
                    it.a = Art.Quad("box", holder, KT("block_planks"), Color.white, Vector2.zero, new Vector2(1f, 1f), 2);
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
                    it.a = Art.Quad("spring", holder, KT("spring"), Color.white, new Vector2(0, 0.5f), new Vector2(1f, 1f), 6);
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
                    it.a = Art.Quad("gem", holder, KT("gem_green"), Color.white, Vector2.zero, new Vector2(0.8f, 0.8f), 8);
                    it.b = Art.Quad("core", holder, Art.Glow, Color.white, Vector2.zero, new Vector2(0.5f, 0.5f), 9, true);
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
                    it.a = Art.Quad("heart", holder, KT("heart"), Color.white, Vector2.zero, new Vector2(0.75f, 0.75f), 8);
                    it.b = Art.Quad("sparkle", holder, Art.Glow, Art.A(Color.white, 1f), new Vector2(0.15f, 0.15f), new Vector2(0.3f, 0.3f), 9, true);
                    items.Add(it);
                    break;
                }
                case '.':
                    if (r == 0)
                    {
                        Art.Quad("void", T, Art.Gradient(new Color(0.55f, 0.25f, 0.9f, 0.55f), new Color(0.1f, 0.02f, 0.2f, 0.0f)), Color.white, ctr, new Vector2(1.02f, 1.02f), 0);
                        Art.Quad("voidGlow", T, Art.Glow, new Color(0.6f, 0.3f, 1f, 0.25f), new Vector2(x + .5f, 0f), new Vector2(1.6f, 1.2f), 1, true);
                    }
                    break;
            }
        }

        public void OpenCrack() { crackT = 0; }

        // A spring was just used: show it sprung for a moment.
        public void PopSpring(Vector2 pos)
        {
            int x = Mathf.FloorToInt(pos.x), r = Mathf.FloorToInt(pos.y);
            foreach (var it in items) if (it.c == 'S' && it.x == x && it.r == r) it.anim = 0.25f;
        }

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
                            it.a.color = Color.Lerp(Color.white, new Color(1f, 0.45f, 0.35f), k * 0.6f);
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
                        it.a.sprite = KT(used ? "lever_right" : "lever_left");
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
                        it.a.sprite = KT(!lit ? "torch_off" : (t * 8f % 2f) < 1f ? "torch_on_a" : "torch_on_b");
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
                        it.anim = Mathf.MoveTowards(it.anim, 0, dt);
                        it.a.sprite = KT(it.anim > 0 ? "spring_out" : "spring");
                        break;
                    }
                    case 'r':
                    {
                        bool used = g.used[it.x, it.r];
                        it.anim = Mathf.MoveTowards(it.anim, used ? 0 : 1, dt * (used ? 8f : 3f));
                        it.t.localPosition = it.bp + new Vector3(0, Mathf.Sin(t * 3f + it.x) * 0.1f, 0);
                        it.t.localScale = Vector3.one * Mathf.Max(0.0001f, it.anim);
                        it.a.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 2f + it.x) * 10f);
                        it.b.color = Art.A(Color.white, 0.3f + 0.3f * Mathf.Sin(t * 8f));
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
                        float beat = 1f + 0.12f * Mathf.Max(0, Mathf.Sin(t * 5f));   // a little heartbeat
                        it.t.localScale = Vector3.one * (1 + it.anim) * beat;
                        it.a.color = Art.A(Color.white, k); it.b.color = Art.A(Color.white, k * (0.5f + 0.5f * Mathf.Sin(t * 7f)));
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
