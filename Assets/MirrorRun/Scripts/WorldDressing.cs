using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // Set dressing: every level looks like the place it is named after.
    // Props sit behind the tiles and are kept low-contrast so the platforms stay readable.
    // Eli's world gets the same props, mirrored and in cold colours: the same house, the other side.
    public partial class WorldView
    {
        Transform farT;
        Color skyNear, skyFar, ink, light, wallLo, wallHi;

        class Lamp { public SpriteRenderer sr; public float a, ph; public bool flicker; }
        class Floater { public Transform t; public Vector3 bp; public float ph, rot; }
        readonly List<Lamp> lamps = new List<Lamp>();
        readonly List<Floater> floaters = new List<Floater>();

        public static bool IsInterior(string s) => s == "stairs" || s == "kitchen" || s == "hall";

        // ---------------------------------------------------------------- Kenney tiles (CC0)
        static readonly Dictionary<string, Sprite> kt = new Dictionary<string, Sprite>();
        public static Sprite KT(string name)
        {
            if (kt.TryGetValue(name, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Sprites/Tiles/" + name);
            if (s == null)
            {
                var tex = Resources.Load<Texture2D>("Sprites/Tiles/" + name);
                if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            if (s == null) s = Art.Px;
            kt[name] = s;
            return s;
        }

        bool IsOutdoor() => !IsInterior(L.scene) && L.scene != "crack";

        // The painted backdrops from the character sheet: golden forest for Mina, purple ruins for Eli.
        bool painted; float paintW;
        bool PaintedBackdrop()
        {
            var s = Resources.Load<Sprite>("Sprites/Bg/" + (eli ? "dark" : "light"));
            if (s == null) return false;
            foreach (Transform c in farT) Destroy(c.gameObject);     // the painting has its own sky, sun and moon
            float h = g.H + 7f, w = h * s.bounds.size.x / s.bounds.size.y; paintW = w;
            int i = 0;
            for (float x = -40; x < g.W + 40; x += w, i++)
            {
                var sr = QA("paint", s, eli ? new Color(0.42f, 0.38f, 0.55f) : Color.white, x + w / 2, h / 2 - 0.3f, w + 0.02f, h, -98, false, 0, farT);   // dark world backdrop pushed back so floors pop
                sr.flipX = (i & 1) == 1;   // mirror every other panel so the edges meet seamlessly
            }
            return true;
        }

        // Mina's world and Eli's world are the same place in two seasons: grass and snow, sand and stone.
        string TerrainSet()
        {
            switch (L.scene)
            {
                case "door": return eli ? "snow" : "grass";
                case "roof": return eli ? "stone" : "sand";
                case "street": return eli ? "stone" : "sand";
                case "storm": return eli ? "stone" : "grass";
                case "crack": return "purple";
                default: return null; // interiors use bricks
            }
        }

        bool S(int x, int r)
        {
            if (x < 0 || x >= g.W) return true;
            if (r < 0) return true;
            char c = g.At(x, r);
            return c == '#';
        }

        // Pick the 9-slice piece (or column / ledge piece) that fits this tile's neighbours.
        Sprite TerrainPiece(int x, int r)
        {
            string set = TerrainSet();
            if (set == null) return KT(eli ? "bricks_grey" : "bricks_brown");
            bool u = S(x, r + 1), d = S(x, r - 1), l = S(x - 1, r), rt = S(x + 1, r);
            string name;
            if (!u && !d) name = !l && !rt ? "block" : !l ? "horizontal_left" : !rt ? "horizontal_right" : "horizontal_middle";
            else if (!l && !rt) name = !u ? "vertical_top" : !d ? "vertical_bottom" : "vertical_middle";
            else
            {
                string row = !u ? "top" : !d ? "bottom" : "";
                string col = !l ? "left" : !rt ? "right" : "";
                name = "block_" + (row == "" && col == "" ? "center" : row == "" ? col : col == "" ? row : row + "_" + col);
            }
            return KT("terrain_" + set + "_" + name);
        }

        // ---------------------------------------------------------------- materials
        string TileKind()
        {
            switch (L.scene)
            {
                case "stairs": case "kitchen": case "hall": return "wood";
                case "roof": return "shingle";
                case "street": case "storm": return "stone";
                case "crack": return "crystal";
                default: return "brick";
            }
        }

        Color MaterialTint()
        {
            Color c;
            switch (TileKind())
            {
                case "wood": c = eli ? new Color(0.36f, 0.45f, 0.66f) : new Color(0.78f, 0.5f, 0.32f); break;
                case "shingle": c = eli ? new Color(0.3f, 0.38f, 0.6f) : new Color(0.7f, 0.36f, 0.3f); break;
                case "stone": c = eli ? new Color(0.36f, 0.42f, 0.58f) : new Color(0.62f, 0.5f, 0.44f); break;
                case "crystal": c = eli ? new Color(0.38f, 0.46f, 0.9f) : new Color(0.75f, 0.45f, 0.62f); break;
                default: c = eli ? new Color(0.32f, 0.4f, 0.62f) : new Color(0.74f, 0.42f, 0.32f); break;
            }
            return c;
        }

        string EdgeKind()
        {
            switch (L.scene)
            {
                case "door": case "street": return eli ? "frost" : "grass";
                case "storm": return eli ? "frost" : "moss";
                case "roof": return eli ? "snow" : "moss";
                case "crack": return "crystal";
                default: return null; // interiors: floors stay clean
            }
        }

        Color EdgeTint(string k)
        {
            switch (k)
            {
                case "grass": return new Color(0.78f, 0.7f, 0.34f);
                case "moss": return new Color(0.5f, 0.58f, 0.3f);
                case "crystal": return eli ? new Color(0.55f, 0.75f, 1f, 0.9f) : new Color(1f, 0.7f, 0.85f, 0.9f);
                default: return new Color(0.82f, 0.92f, 1f, 0.95f); // frost, snow
            }
        }

        // Called by Game every frame: the far layer drifts slower than the camera.
        public void Parallax(float camX)
        {
            // parallax plus a slow drift; the mirrored panels repeat every two widths, so the drift wraps seamlessly
            float drift = paintW > 0 ? -((Time.time * 0.35f) % (paintW * 2f)) : 0f;
            if (farT) farT.localPosition = new Vector3(camX * 0.35f + drift, 0, 0);
            if (midT) midT.localPosition = new Vector3(camX * 0.15f, 0, 0);
        }

        // ---------------------------------------------------------------- helpers
        float MX(float x) => eli ? g.W - x : x;

        // mirrored placement (the same house, seen from the other world)
        SpriteRenderer Q(string n, Sprite s, Color c, float x, float y, float w, float h, int order = -80, bool add = false, float rot = 0, Transform p = null)
            => Art.Quad(n, p ? p : transform, s, c, new Vector2(MX(x), y), new Vector2(w, h), order, add, eli ? -rot : rot);

        // absolute placement (things tied to this world's own layout, like its exit)
        SpriteRenderer QA(string n, Sprite s, Color c, float x, float y, float w, float h, int order = -80, bool add = false, float rot = 0, Transform p = null)
            => Art.Quad(n, p ? p : transform, s, c, new Vector2(x, y), new Vector2(w, h), order, add, rot);

        // local placement inside a holder (x mirrored for Eli)
        SpriteRenderer QL(Transform p, string n, Sprite s, Color c, float x, float y, float w, float h, int order = -80, bool add = false)
            => Art.Quad(n, p, s, c, new Vector2(eli ? -x : x, y), new Vector2(w, h), order, add);

        SpriteRenderer Glow(float x, float y, float w, float h, float a, bool flicker = false, bool absolute = false, Transform p = null)
        {
            var sr = absolute ? QA("light", Art.Glow, Art.A(light, a), x, y, w, h, -79, true, 0, p)
                              : Q("light", Art.Glow, Art.A(light, a), x, y, w, h, -79, true, 0, p);
            lamps.Add(new Lamp { sr = sr, a = a, ph = Random.Range(0f, 100f), flicker = flicker });
            return sr;
        }

        Color Ink(float a) => Art.A(ink, a);

        float ExitX()
        {
            for (int x = 0; x < g.W; x++) for (int r = 0; r < g.H; r++) if (g.At(x, r) == 'E') return x + 0.5f;
            return g.W / 2f;
        }

        Transform Holder(string n, float x, float y, float rot = 0)
        {
            var h = new GameObject(n).transform; h.SetParent(transform, false);
            h.localPosition = new Vector3(MX(x), y, 0);
            h.localRotation = Quaternion.Euler(0, 0, eli ? -rot : rot);
            return h;
        }

        // ---------------------------------------------------------------- build
        void Dress(int seed)
        {
            ink = eli ? new Color(0.22f, 0.32f, 0.55f) : new Color(0.45f, 0.24f, 0.18f);
            light = eli ? new Color(0.5f, 0.82f, 1f) : new Color(1f, 0.82f, 0.5f);
            wallLo = eli ? new Color(0.05f, 0.08f, 0.2f) : new Color(0.74f, 0.44f, 0.36f);
            wallHi = eli ? new Color(0.12f, 0.18f, 0.38f) : new Color(0.9f, 0.62f, 0.46f);
            var rnd = new System.Random(seed + 7);

            bool outside = !IsInterior(L.scene) && L.scene != "crack";
            if (outside && !painted)
            {
                Clouds(rnd, L.storm ? 9 : 7);
                if (!L.storm) Rays();
                if (L.scene != "door") MidLayer(rnd);
                Fog();
            }
            if (L.scene == "crack") Nebula(rnd);

            if (painted && L.scene != "crack") { MemoryProps(); return; }   // the painting replaces rooms; the memory objects stay
            switch (L.scene)
            {
                case "door": if (!painted) FrontDoor(); break;
                case "stairs": Wall(); Stairs(); break;
                case "kitchen": Wall(); Kitchen(); break;
                case "hall": Wall(); Hallway(); break;
                case "roof": Stars(rnd, 45, eli ? 0.6f : 0.3f); Rooftops(); break;
                case "street": Street(false); break;
                case "storm": Street(true); break;
                case "crack": Stars(rnd, 90, eli ? 0.8f : 0.5f); Crack(); break;
            }
        }

        // ---------------------------------------------------------------- atmosphere
        class Drifter { public Transform t; public float speed; }
        readonly List<Drifter> drifters = new List<Drifter>();
        Transform midT;

        void Clouds(System.Random rnd, int n)
        {
            for (int i = 0; i < n; i++)
            {
                float w = 3.5f + (float)rnd.NextDouble() * 5f;
                float x = -6 + (float)rnd.NextDouble() * (g.W + 12), y = 6.6f + (float)rnd.NextDouble() * 4f;
                Color c = eli ? (L.storm ? new Color(0.14f, 0.17f, 0.3f, 0.85f) : new Color(0.38f, 0.5f, 0.78f, 0.38f))
                              : (L.storm ? new Color(0.48f, 0.44f, 0.52f, 0.85f) : new Color(1f, 0.86f, 0.76f, 0.6f));
                var sr = QA("cloud", Art.Cloud(i % 3), c, x, y, w, w * 0.5f, -92, false, 0, farT);
                if ((i & 1) == 1) sr.flipX = true;
                drifters.Add(new Drifter { t = sr.transform, speed = (L.storm ? 1.1f : 0.18f) + (float)rnd.NextDouble() * 0.25f });
            }
        }

        void Rays()
        {
            // shafts of light from the sun (Mina) or the moon (Eli)
            float ox = eli ? 6f : 25f, oy = g.H - 2f;
            for (int i = 0; i < 6; i++)
            {
                float ang = (eli ? 1 : -1) * (12f + i * 9f) + (i % 2 == 0 ? 3 : -2);
                float w = 1.2f + (i % 3) * 0.9f;
                var sr = QA("ray", Art.Ray, Art.A(light, eli ? 0.06f : 0.09f), ox, oy, w, 15f, -93, true, ang, farT);
                lamps.Add(new Lamp { sr = sr, a = sr.color.a, ph = i * 1.9f, flicker = false });
            }
        }

        void MidLayer(System.Random rnd)
        {
            midT = new GameObject("mid").transform; midT.SetParent(transform, false);
            Color c = Color.Lerp(skyNear, eli ? new Color(0.02f, 0.03f, 0.08f) : new Color(0.42f, 0.22f, 0.2f), eli ? 0.55f : 0.5f);
            float x = -6;
            while (x < g.W + 6)
            {
                float w = 3 + (float)rnd.NextDouble() * 4f, h = 2.2f + (float)rnd.NextDouble() * 3.2f;
                float hx = eli ? g.W - x - w : x;
                QA("midHouse", Art.Px, Art.A(c, 0.7f), hx + w / 2, 1 + h / 2, w, h, -87, false, 0, midT);
                QA("midRoof", Art.Tri, Art.A(c, 0.7f), hx + w / 2, 1 + h + 0.55f, w + 0.4f, 1.1f, -87, false, 0, midT);
                if (rnd.NextDouble() < 0.6)
                    QA("midChimney", Art.Px, Art.A(c, 0.7f), hx + w * 0.75f, 1 + h + 0.6f, 0.45f, 1.1f, -87, false, 0, midT);
                for (int k = 0; k < 2; k++)
                    if (rnd.NextDouble() < 0.55)
                    {
                        float wx = hx + 0.8f + (float)rnd.NextDouble() * (w - 1.6f), wy = 1.6f + (float)rnd.NextDouble() * (h - 1.2f);
                        QA("midWin", Art.Px, Art.A(light, eli ? 0.5f : 0.65f), wx, wy, 0.42f, 0.55f, -86, false, 0, midT);
                        var gl = QA("midWinGlow", Art.Glow, Art.A(light, 0.18f), wx, wy, 1.6f, 1.6f, -86, true, 0, midT);
                        lamps.Add(new Lamp { sr = gl, a = 0.18f, ph = wx, flicker = false });
                    }
                x += w + 0.6f + (float)rnd.NextDouble() * 2f;
            }
        }

        void Fog()
        {
            Color f = L.storm ? Color.Lerp(skyNear, Color.gray, 0.3f) : skyNear;
            QA("fogFar", Art.Gradient(Art.A(f, 0.14f), Art.A(f, 0f)), Color.white, g.W / 2f, 2.6f, g.W + 16, 3.4f, -88);
            QA("fogNear", Art.Gradient(Art.A(f, 0.07f), Art.A(f, 0f)), Color.white, g.W / 2f, 1.7f, g.W + 16, 1.6f, -85);
        }

        void Nebula(System.Random rnd)
        {
            for (int i = 0; i < 6; i++)
            {
                float x = (float)rnd.NextDouble() * g.W, y = 4f + (float)rnd.NextDouble() * 6f, w = 8f + (float)rnd.NextDouble() * 8f;
                Color c = i % 2 == 0 ? (eli ? new Color(0.3f, 0.45f, 1f, 0.16f) : new Color(1f, 0.5f, 0.7f, 0.14f)) : new Color(0.7f, 0.5f, 1f, 0.12f);
                var sr = QA("nebula", Art.Cloud(i % 3), c, x, y, w, w * 0.55f, -97, true, 0, farT);
                drifters.Add(new Drifter { t = sr.transform, speed = 0.08f + (float)rnd.NextDouble() * 0.1f });
            }
        }

        void Wall()
        {
            int W = g.W;
            QA("wall", Art.Gradient(wallLo, wallHi), Color.white, W / 2f, 14f, W + 70, 30, -92);
            for (float sx = -34; sx < W + 35; sx += 1.5f) QA("stripe", Art.Px, Ink(eli ? 0.08f : 0.05f), sx, 14, 0.55f, 30, -91);
            QA("rail", Art.Px, Ink(0.22f), W / 2f, 3.3f, W + 70, 0.12f, -88);
            QA("base", Art.Px, Ink(0.4f), W / 2f, 1.2f, W + 70, 0.4f, -88);
            QA("ceiling", Art.Px, Ink(0.3f), W / 2f, g.H + 1.4f, W + 70, 1.7f, -87);
        }

        void Window(float x, float y, float w, float h)
        {
            Q("winFrame", Art.Px, Ink(0.6f), x, y, w + 0.3f, h + 0.3f, -86);
            Q("winSky", Art.Gradient(skyNear, skyFar), Color.white, x, y, w, h, -85);
            Q("winBarV", Art.Px, Ink(0.6f), x, y, 0.1f, h, -84);
            Q("winBarH", Art.Px, Ink(0.6f), x, y, w, 0.1f, -84);
            Q("sill", Art.Px, Ink(0.7f), x, y - h / 2 - 0.15f, w + 0.6f, 0.15f, -84);
            Glow(x, y - h / 2 - 1.4f, w * 2.4f, 3f, 0.12f);
            // light shafts falling through the window into the room
            for (int i = 0; i < 2; i++)
            {
                var sr = Q("shaft", Art.Ray, Art.A(light, eli ? 0.07f : 0.1f), x + (i - 0.5f) * w * 0.4f, y + h / 2, w * (0.7f + i * 0.3f), 8f, -85, true, -22f - i * 6f);
                lamps.Add(new Lamp { sr = sr, a = sr.color.a, ph = x + i, flicker = false });
            }
        }

        void Frame(float x, float y, float w, float h, bool family)
        {
            Q("frame", Art.Px, Ink(0.55f), x, y, w + 0.18f, h + 0.18f, -84);
            Q("pic", Art.Px, eli ? new Color(0.25f, 0.33f, 0.52f) : new Color(1f, 0.9f, 0.76f), x, y, w, h, -83);
            if (family)
            {
                // two tiny kids holding hands: a photo from before
                for (int k = 0; k < 2; k++)
                {
                    float kx = x + (k == 0 ? -0.18f : 0.18f) * w;
                    Color coat = k == 0 ? Pal.MinaCoat : Pal.EliCoat;
                    Q("kidBody", Art.Round, Art.A(coat, 0.85f), kx, y - h * 0.18f, w * 0.22f, h * 0.32f, -82);
                    Q("kidHead", Art.Circle, Art.A(Pal.Skin, 0.9f), kx, y + h * 0.12f, w * 0.18f, w * 0.18f, -82);
                }
                Q("hands", Art.Px, Art.A(Pal.Skin, 0.9f), x, y - h * 0.15f, w * 0.2f, h * 0.05f, -82);
            }
            else Q("hill", Art.Round, Art.A(eli ? Pal.EliAccent : Pal.MinaAccent, 0.45f), x, y - h * 0.2f, w * 0.8f, h * 0.35f, -82);
        }

        void Door(float x, float w, float h)
        {
            Q("door", Art.Round, Ink(0.4f), x, 1 + h / 2, w, h, -84);
            Q("panel", Art.Px, Ink(0.25f), x, 1 + h * 0.7f, w * 0.6f, h * 0.28f, -83);
            Q("panel", Art.Px, Ink(0.25f), x, 1 + h * 0.3f, w * 0.6f, h * 0.28f, -83);
            Q("knob", Art.Circle, Art.A(light, 0.8f), x + w * 0.32f, 1 + h * 0.48f, 0.16f, 0.16f, -82);
        }

        // Each level is a memory of home. Over the painted world, the memory's objects appear again and
        // again along the way, warm in Mina's world and cold in Eli's: the thing they both remember.
        void MemoryProps()
        {
            Color mem = eli ? new Color(0.78f, 0.74f, 1f, 0.92f) : new Color(1f, 0.9f, 0.72f, 0.95f);
            Color dark = eli ? new Color(0.2f, 0.18f, 0.38f, 0.92f) : new Color(0.32f, 0.18f, 0.12f, 0.92f);
            Color warm = eli ? new Color(0.65f, 0.8f, 1f) : new Color(1f, 0.8f, 0.45f);
            // every memory stands on real ground: find a flat, open stretch under it, never over a pit
            float dy = 0;
            SpriteRenderer P(string n, Sprite s, Color c, float px, float py, float w, float h, int o = -80, bool add = false, float rot = 0) => Q(n, s, c, px, py + dy, w, h, o, add, rot);
            void GL(float gx, float gy, float w, float h, float a, bool fl = false) => Glow(gx, gy + dy, w, h, a, fl);
            void FR(float fx, float fy, float w, float h, bool fam) => Frame(fx, fy + dy, w, h, fam);
            int Ground(float fx)
            {
                int c = Mathf.FloorToInt(MX(fx));
                if (c < 0 || c >= g.W) return -1;
                for (int r = 1; r < g.H - 1; r++) if (g.Solid(c, r - 1) && !g.Solid(c, r)) return r;
                return -1;
            }
            bool Open(float fx, int r0) { int c = Mathf.FloorToInt(MX(fx)); for (int k = 0; k < 4; k++) if (g.Solid(c, r0 + k)) return false; return true; }

            for (float x0 = 6f; x0 < g.W - 6f; x0 += 15f)
            {
                float x = x0; bool ok = false;
                for (int tries = 0; tries < 9 && !ok; tries++)
                {
                    x = x0 + tries;
                    int r0 = Ground(x);
                    if (r0 < 1) continue;
                    ok = true;
                    for (float sx = x - 1.2f; sx <= x + 3.8f && ok; sx += 0.5f)
                        if (Ground(sx) != r0 || !Open(sx, r0)) ok = false;
                    if (ok) dy = r0 - 1;
                }
                if (!ok) continue;
                switch (L.scene)
                {
                    case "door":   // the front door: two pairs of shoes on the mat, two coats on the hooks
                    {
                        Color wood = eli ? new Color(0.3f, 0.28f, 0.52f) : new Color(0.52f, 0.3f, 0.17f);
                        Color woodL = Color.Lerp(wood, Color.white, 0.18f);
                        P("doorShadow", Art.Glow, new Color(0, 0, 0, 0.35f), x, 2.5f, 2.6f, 3.8f, -87);
                        P("doorFrame", Art.Px, dark, x, 2.55f, 1.85f, 3.1f, -86);
                        P("door", Art.Px, wood, x, 2.5f, 1.5f, 3.0f, -85);
                        for (int i = 0; i < 2; i++)
                        {
                            P("panel", Art.Px, woodL, x - 0.33f + i * 0.66f, 1.75f, 0.5f, 0.9f, -84);
                            P("panel", Art.Px, woodL, x - 0.33f + i * 0.66f, 2.85f, 0.5f, 0.75f, -84);
                        }
                        P("doorWin", Art.Round, Art.A(warm, 0.85f), x, 3.6f, 0.9f, 0.4f, -84);
                        GL(x, 3.6f, 2.2f, 1.6f, 0.35f);
                        P("knob", Art.Circle, new Color(1f, 0.82f, 0.4f), x + 0.52f, 2.35f, 0.15f, 0.15f, -83);
                        P("step", Art.Px, dark, x, 1.04f, 2.3f, 0.08f, -84);
                        // porch light
                        P("porch", Art.Round, Art.A(warm, 0.95f), x - 1.25f, 3.3f, 0.26f, 0.34f, -84);
                        GL(x - 1.25f, 3.3f, 3f, 3f, 0.4f, true);
                        // the mat and the two pairs of shoes
                        P("mat", Art.Round, eli ? new Color(0.35f, 0.4f, 0.6f) : new Color(0.62f, 0.35f, 0.22f), x + 2.2f, 1.06f, 1.9f, 0.12f, -84);
                        float[] sx = { 1.55f, 1.8f, 2.45f, 2.7f };
                        for (int i = 0; i < 4; i++)
                        {
                            Color sc = i < 2 ? Pal.MinaCoat : Pal.EliCoat;
                            P("shoe", Art.Round, Color.Lerp(sc, Color.black, 0.15f), x + sx[i], 1.17f, 0.24f, 0.15f, -83);
                            P("toe", Art.Circle, Color.Lerp(sc, Color.white, 0.25f), x + sx[i] + 0.07f, 1.2f, 0.09f, 0.07f, -82);
                        }
                        // coat hooks
                        P("rack", Art.Px, dark, x + 2.2f, 3.55f, 1.5f, 0.1f, -84);
                        P("coat", Art.Round, Pal.MinaCoat, x + 1.8f, 3.0f, 0.5f, 1.05f, -83);
                        P("scarf", Art.Px, Pal.MinaScarf, x + 1.8f, 3.25f, 0.5f, 0.1f, -82);
                        P("coat", Art.Round, Pal.EliCoat, x + 2.6f, 2.95f, 0.45f, 0.95f, -83);
                        P("scarf", Art.Px, Pal.EliScarf, x + 2.6f, 3.2f, 0.45f, 0.1f, -82);
                        break;
                    }
                    case "stairs":   // the race up the stairs at bedtime
                        for (int i = 0; i < 5; i++)
                        {
                            float sh = (i + 1) * 0.5f;
                            P("step", Art.Px, Art.A(dark, 0.75f), x + i * 0.7f, 1 + sh / 2, 0.72f, sh, -86);
                            P("nose", Art.Px, mem, x + i * 0.7f, 1 + sh, 0.72f, 0.07f, -85);
                        }
                        P("rail", Art.Px, mem, x + 1.4f, 3.3f, 3.9f, 0.09f, -85, false, 35f);
                        FR(x + 4.8f, 3.6f, 0.9f, 0.75f, true);
                        break;
                    case "kitchen":   // the birthday cake: two candles, only one blown out
                        P("table", Art.Px, dark, x, 2.2f, 2.6f, 0.16f, -85);
                        P("leg", Art.Px, dark, x - 1.1f, 1.6f, 0.12f, 1.2f, -85);
                        P("leg", Art.Px, dark, x + 1.1f, 1.6f, 0.12f, 1.2f, -85);
                        P("cake", Art.Round, mem, x, 2.6f, 1.1f, 0.6f, -84);
                        P("icing", Art.Px, Pal.MinaCoat, x, 2.78f, 1.1f, 0.1f, -83);
                        P("candle", Art.Px, Pal.MinaScarf, x - 0.22f, 3.1f, 0.07f, 0.34f, -83);
                        P("candle", Art.Px, Pal.EliScarf, x + 0.22f, 3.1f, 0.07f, 0.34f, -83);
                        P("flame", Art.Circle, warm, x - 0.22f, 3.36f, 0.1f, 0.16f, -82);
                        GL(x - 0.22f, 3.36f, 1.6f, 1.6f, 0.55f, true);
                        P("cord", Art.Px, dark, x, 5.6f, 0.05f, 1.6f, -85);
                        P("pendant", Art.Tri, Art.A(warm, 0.9f), x, 4.7f, 0.9f, 0.5f, -84, false, 180);
                        GL(x, 4.3f, 4f, 3.5f, 0.2f);
                        break;
                    case "hall":   // the hall light she always left on for him
                        P("doorFrame", Art.Px, dark, x + 2.5f, 2.5f, 1.6f, 3.0f, -86);
                        P("door", Art.Px, Art.A(mem, 0.45f), x + 2.5f, 2.45f, 1.3f, 2.8f, -85);
                        P("lamp", Art.Round, Art.A(warm, 0.95f), x, 3.6f, 0.5f, 0.35f, -84);
                        P("stem", Art.Px, dark, x, 3.3f, 0.08f, 0.35f, -84);
                        GL(x, 3.4f, 5f, 5f, 0.4f, true);
                        P("switch", Art.Px, mem, x + 1.2f, 2.6f, 0.18f, 0.28f, -84);
                        break;
                    case "roof":   // counting stars: he always lost count at eleven
                        P("moon", Art.Circle, Art.A(mem, 0.95f), x + 1.5f, 7.6f, 0.9f, 0.9f, -88);
                        GL(x + 1.5f, 7.6f, 3.5f, 3.5f, 0.35f);
                        for (int i = 0; i < 11; i++)
                        {
                            float a = i / 11f * Mathf.PI * 2, r = 1.2f + (i % 3) * 0.5f;
                            P("star", Art.Glow, Art.A(warm, 0.9f), x - 1.5f + Mathf.Cos(a) * r, 6.6f + Mathf.Sin(a) * r * 0.6f, 0.35f, 0.35f, -87, true);
                        }
                        P("atticWin", Art.Px, dark, x + 4f, 3.2f, 1.2f, 1.2f, -86);
                        P("atticLit", Art.Px, Art.A(warm, 0.7f), x + 4f, 3.2f, 0.95f, 0.95f, -85);
                        break;
                    case "street":   // walking home in the rain under one umbrella
                        P("pole", Art.Px, dark, x, 3.0f, 0.12f, 4f, -86);
                        P("lampHead", Art.Round, Art.A(warm, 0.95f), x, 5.05f, 0.5f, 0.3f, -85);
                        GL(x, 4.6f, 4f, 4.5f, 0.35f, true);
                        P("umbrella", Art.Tri, Pal.MinaCoat, x + 3f, 2.9f, 1.6f, 0.7f, -84);
                        P("handle", Art.Px, dark, x + 3f, 2.0f, 0.06f, 1.6f, -84);
                        P("puddle", Art.Round, Art.A(warm, 0.45f), x + 2.4f, 1.04f, 1.6f, 0.1f, -83);
                        P("puddle", Art.Round, Art.A(warm, 0.35f), x + 5.2f, 1.04f, 1.0f, 0.08f, -83);
                        break;
                    case "storm":   // the blanket fort: if the thunder comes, don't let go
                        P("fort", Art.Tri, Art.A(eli ? new Color(0.45f, 0.42f, 0.8f) : new Color(0.62f, 0.4f, 0.55f), 0.95f), x, 1.9f, 2.4f, 1.8f, -85);
                        P("fortDoor", Art.Tri, Art.A(warm, 0.6f), x, 1.55f, 0.8f, 1.1f, -84);
                        GL(x, 1.6f, 3f, 2.4f, 0.45f, true);
                        P("winFrame", Art.Px, dark, x + 3.5f, 4.2f, 1.6f, 1.6f, -86);
                        P("winSky", Art.Px, Art.A(mem, 0.55f), x + 3.5f, 4.2f, 1.35f, 1.35f, -85);
                        P("winBar", Art.Px, dark, x + 3.5f, 4.2f, 0.07f, 1.35f, -84);
                        break;
                }
            }
        }

        // The living room on the night of the storm: sofa, rug, lamp, bookshelf, photos, a blanket fort.
        void HomeProps()
        {
            Color wood = new Color(0.36f, 0.22f, 0.14f), woodD = new Color(0.25f, 0.15f, 0.1f), fabric = new Color(0.55f, 0.3f, 0.28f);
            // wainscot and floorboards so it reads as a house, not a hallway
            Q("wainscot", Art.Px, Art.A(woodD, 0.55f), 16f, 1.55f, 40f, 1.1f, -87);
            Q("wainTrim", Art.Px, Art.A(wood, 0.9f), 16f, 2.12f, 40f, 0.07f, -86);
            // rug under the kids
            Q("rug", Art.Round, new Color(0.62f, 0.32f, 0.26f, 0.95f), 8.4f, 1.04f, 4.6f, 0.16f, -79);
            Q("rugEdge", Art.Round, new Color(0.9f, 0.7f, 0.45f, 0.8f), 8.4f, 1.04f, 4.1f, 0.06f, -78);
            // sofa with cushions and a blanket
            Q("sofaBack", Art.Round, fabric, 12.3f, 1.95f, 2.8f, 1.2f, -84);
            Q("sofaSeat", Art.Round, Color.Lerp(fabric, Color.black, 0.15f), 12.3f, 1.45f, 3.1f, 0.55f, -83);
            Q("armL", Art.Round, Color.Lerp(fabric, Color.black, 0.25f), 10.85f, 1.6f, 0.45f, 0.9f, -82);
            Q("armR", Art.Round, Color.Lerp(fabric, Color.black, 0.25f), 13.75f, 1.6f, 0.45f, 0.9f, -82);
            Q("cushion", Art.Round, new Color(0.95f, 0.8f, 0.45f), 11.6f, 1.95f, 0.6f, 0.5f, -82, false, 8);
            Q("cushion", Art.Round, new Color(0.45f, 0.42f, 0.75f), 13.0f, 1.95f, 0.6f, 0.5f, -82, false, -8);
            Q("blanket", Art.Round, new Color(0.85f, 0.6f, 0.5f, 0.9f), 12.6f, 1.55f, 1.3f, 0.35f, -81, false, -4);
            // floor lamp: the warm light in the room
            Q("lampPole", Art.Px, woodD, 14.6f, 2.0f, 0.07f, 2.0f, -83);
            Q("lampBase", Art.Round, woodD, 14.6f, 1.05f, 0.5f, 0.1f, -83);
            Q("lampShade", Art.Tri, new Color(1f, 0.85f, 0.6f), 14.6f, 3.15f, 0.75f, 0.55f, -82);
            Glow(14.6f, 3.0f, 6f, 5f, 0.35f, true);
            // bookshelf left of the window
            Q("shelf", Art.Px, wood, 1.3f, 2.4f, 1.5f, 2.9f, -85);
            for (int r = 0; r < 3; r++)
            {
                Q("board", Art.Px, woodD, 1.3f, 1.3f + r * 0.95f, 1.5f, 0.08f, -84);
                for (int b = 0; b < 5; b++)
                {
                    Color bc = Color.HSVToRGB(((r * 5 + b) * 0.13f) % 1f, 0.45f, 0.75f);
                    Q("book", Art.Px, bc, 0.75f + b * 0.24f + r * 0.03f, 1.62f + r * 0.95f, 0.18f, 0.5f + ((b + r) % 3) * 0.06f, -83);
                }
            }
            // family photos above the sofa
            Frame(11.6f, 3.6f, 0.9f, 0.75f, true);
            Frame(13.0f, 3.75f, 0.7f, 0.9f, false);
            // a little blanket fort and a plant by the window
            Q("fort", Art.Tri, new Color(0.5f, 0.42f, 0.7f, 0.95f), 6.0f, 1.65f, 1.6f, 1.3f, -83);
            Q("fortDoor", Art.Tri, new Color(1f, 0.85f, 0.5f, 0.5f), 6.0f, 1.4f, 0.5f, 0.8f, -82);
            Q("pot", Art.Round, new Color(0.7f, 0.4f, 0.28f), 2.8f, 1.25f, 0.45f, 0.5f, -82);
            Q("leaf", Art.Circle, new Color(0.35f, 0.55f, 0.3f), 2.8f, 1.75f, 0.8f, 0.7f, -83);
        }

        void Sconce(float x, float y, bool flicker = false)
        {
            Q("stem", Art.Px, Ink(0.6f), x, y - 0.25f, 0.08f, 0.4f, -83);
            Q("shade", Art.Round, Art.A(Color.Lerp(light, ink, 0.3f), 0.85f), x, y, 0.5f, 0.35f, -82);
            Glow(x, y, 3.2f, 3.2f, eli ? 0.28f : 0.22f, flicker);
        }

        void Stars(System.Random rnd, int n, float a)
        {
            for (int i = 0; i < n; i++)
            {
                float sx = (float)rnd.NextDouble() * (g.W + 12) - 6, sy = 5f + (float)rnd.NextDouble() * 6.5f;
                float s = 0.05f + (float)rnd.NextDouble() * 0.09f;
                var sr = QA("star", Art.Circle, Art.A(Color.white, a * (0.4f + (float)rnd.NextDouble() * 0.6f)), sx, sy, s, s, -93, true, 0, farT);
                lamps.Add(new Lamp { sr = sr, a = sr.color.a, ph = (float)rnd.NextDouble() * 50f, flicker = false });
            }
        }

        // ---------------------------------------------------------------- scenes
        void FrontDoor()
        {
            float ex = ExitX();
            Color facade = eli ? new Color(0.14f, 0.2f, 0.36f) : new Color(0.66f, 0.38f, 0.29f);
            QA("facade", Art.Px, Art.A(facade, 0.75f), ex, 4.3f, 9f, 6.6f, -86);
            QA("roof", Art.Tri, Art.A(Color.Lerp(facade, Color.black, 0.25f), 0.85f), ex, 8.5f, 10.6f, 2f, -86);
            QA("chimney", Art.Px, Art.A(Color.Lerp(facade, Color.black, 0.25f), 0.85f), ex + 3f, 8.9f, 0.8f, 1.6f, -87);
            foreach (float side in new[] { -2.8f, 2.8f })
            {
                QA("winFrame", Art.Px, Ink(0.7f), ex + side, 5.6f, 1.6f, 1.8f, -85);
                QA("winLit", Art.Px, Art.A(light, 0.75f), ex + side, 5.6f, 1.3f, 1.5f, -84);
                QA("winBar", Art.Px, Ink(0.7f), ex + side, 5.6f, 0.08f, 1.5f, -83);
                Glow(ex + side, 5.6f, 3.4f, 3.4f, 0.25f, false, true);
            }
            // porch light and the doormat with two pairs of shoes
            QA("porch", Art.Round, Art.A(light, 0.9f), ex + 1.0f, 3.1f, 0.26f, 0.32f, -82);
            Glow(ex + 1.0f, 3.1f, 3.6f, 3.6f, 0.35f, false, true);
            QA("mat", Art.Round, Ink(0.5f), ex, 1.07f, 1.8f, 0.14f, -81);
            float[] sx = { -0.55f, -0.33f, 0.3f, 0.52f };
            for (int i = 0; i < 4; i++)
                QA("shoe", Art.Round, i < 2 ? Pal.MinaCoat : Pal.EliCoat, ex + sx[i], 1.17f, 0.2f, 0.12f, -80);
            // picket fence either side of the house
            for (float fx = -4; fx < g.W + 4; fx += 0.55f)
            {
                if (Mathf.Abs(fx - ex) < 5f) continue;
                QA("picket", Art.Round, Ink(0.16f), fx, 1.55f, 0.2f, 1.1f, -85);
            }
            QA("fenceRail", Art.Px, Ink(0.14f), g.W / 2f, 1.75f, g.W + 8, 0.08f, -85);
            // a tree
            float tx = ex > g.W / 2f ? 4f : g.W - 4f;
            QA("trunk", Art.Px, Ink(0.55f), tx, 2.6f, 0.35f, 3.2f, -86);
            QA("leaves", Art.Circle, Art.A(eli ? new Color(0.12f, 0.25f, 0.35f) : new Color(0.55f, 0.45f, 0.22f), 0.7f), tx, 5f, 3.2f, 2.8f, -86);
            QA("leaves2", Art.Circle, Art.A(eli ? new Color(0.15f, 0.3f, 0.42f) : new Color(0.65f, 0.52f, 0.25f), 0.7f), tx + 0.8f, 5.6f, 2.2f, 2f, -86);
        }

        void Stairs()
        {
            if (L.name == "HOME") { Window(4, 3.0f, 1.9f, 1.7f); HomeProps(); }   // prologue: the window at the kids' height, a lived-in living room
            else Window(4, 6.4f, 2f, 2.4f);
            // a staircase climbing the back wall, with a banister
            for (int i = 0; i < 9; i++)
            {
                float h = (i + 1) * 0.72f;
                Q("step", Art.Px, Ink(0.16f), 18f + i * 1.4f, 1 + h / 2, 1.42f, h, -86);
                Q("nose", Art.Px, Ink(0.3f), 18f + i * 1.4f, 1 + h, 1.42f, 0.08f, -85);
                Q("baluster", Art.Px, Ink(0.28f), 17.6f + i * 1.4f, 1 + h + 0.75f, 0.07f, 1.5f, -84);
            }
            float len = Mathf.Sqrt(12.6f * 12.6f + 6.5f * 6.5f), ang = Mathf.Atan2(6.5f, 12.6f) * Mathf.Rad2Deg;
            Q("banister", Art.Px, Ink(0.5f), 23.7f, 5.4f, len, 0.14f, -83, false, ang);
            Frame(20.5f, 6.4f, 1.1f, 1.3f, true);
            Frame(24.5f, 8.1f, 1.0f, 0.8f, false);
            Frame(10f, 6.6f, 1.3f, 1.0f, false);
            Sconce(13.5f, 5.2f);
            Sconce(30.5f, 5.0f);
        }

        void Kitchen()
        {
            // backsplash tiles
            for (float bx = 17.25f; bx < 31; bx += 0.5f)
                for (float by = 2.65f; by < 4.2f; by += 0.5f)
                    Q("tile", Art.Px, Ink(0.1f), bx, by, 0.44f, 0.44f, -86);
            // counters and cupboards
            Q("counter", Art.Px, Ink(0.2f), 24f, 1.65f, 14f, 1.3f, -85);
            Q("top", Art.Px, Ink(0.28f), 24f, 2.35f, 14.4f, 0.16f, -84);
            for (float cx = 18f; cx < 31; cx += 2f)
            {
                Q("cupDoor", Art.Px, Ink(0.1f), cx, 1.62f, 1.7f, 1.05f, -84);
                Q("handle", Art.Px, Art.A(light, 0.6f), cx + 0.55f, 1.85f, 0.06f, 0.3f, -83);
                Q("upper", Art.Px, Ink(0.18f), cx, 5.6f, 1.8f, 1.4f, -85);
                Q("upHandle", Art.Px, Art.A(light, 0.5f), cx + 0.55f, 5.2f, 0.06f, 0.28f, -84);
            }
            // fridge with two drawings on it
            Q("fridge", Art.Round, Ink(0.32f), 3.3f, 3.4f, 2.2f, 4.8f, -85);
            Q("fridgeLine", Art.Px, Ink(0.45f), 3.3f, 4.2f, 2.1f, 0.06f, -84);
            Q("fridgeHandle", Art.Px, Ink(0.6f), 2.5f, 3.4f, 0.08f, 0.8f, -84);
            Q("drawing", Art.Px, Art.A(Pal.MinaCoat, 0.6f), 3.0f, 5f, 0.55f, 0.65f, -83);
            Q("drawing", Art.Px, Art.A(Pal.EliCoat, 0.6f), 3.8f, 4.85f, 0.55f, 0.65f, -83);
            // table with the birthday cake: two candles
            Q("table", Art.Px, Ink(0.26f), 9f, 2.55f, 3.2f, 0.18f, -84);
            Q("leg", Art.Px, Ink(0.26f), 7.7f, 1.75f, 0.14f, 1.5f, -84);
            Q("leg", Art.Px, Ink(0.26f), 10.3f, 1.75f, 0.14f, 1.5f, -84);
            Q("cake", Art.Round, Art.A(eli ? new Color(0.6f, 0.75f, 0.95f) : new Color(1f, 0.92f, 0.85f), 0.85f), 9f, 2.95f, 1.2f, 0.62f, -83);
            Q("icing", Art.Px, Art.A(Pal.MinaCoat, 0.7f), 9f, 3.12f, 1.2f, 0.1f, -82);
            Q("candle", Art.Px, Art.A(Pal.MinaScarf, 0.9f), 8.75f, 3.45f, 0.07f, 0.35f, -82);
            Q("candle", Art.Px, Art.A(Pal.EliScarf, 0.9f), 9.25f, 3.45f, 0.07f, 0.35f, -82);
            Q("flame", Art.Circle, Art.A(light, 1f), eli ? 9.25f : 8.75f, 3.7f, 0.1f, 0.16f, -81);
            Glow(eli ? 9.25f : 8.75f, 3.7f, 1.3f, 1.3f, 0.5f, true);
            // pendant lamp and window
            Q("cord", Art.Px, Ink(0.5f), 9f, 8.4f, 0.05f, 2.2f, -84);
            Q("pendant", Art.Tri, Art.A(Color.Lerp(light, ink, 0.4f), 0.9f), 9f, 7.1f, 1.1f, 0.6f, -83, false, 180);
            Glow(9f, 6.6f, 5f, 4.5f, 0.2f);
            Window(24f, 7.6f, 2.4f, 1.6f);
            // hanging pans
            for (int i = 0; i < 3; i++)
            {
                float px = 13.5f + i * 1.1f;
                Q("hook", Art.Px, Ink(0.4f), px, 7.9f, 0.04f, 0.8f, -84);
                Q("pan", Art.Circle, Ink(0.4f), px, 7.3f, 0.6f, 0.6f, -84);
            }
        }

        void Hallway()
        {
            Door(5f, 1.8f, 3.6f);
            Door(16f, 1.8f, 3.6f);
            Door(27f, 1.8f, 3.6f);
            Sconce(10.5f, 4.7f);
            Sconce(21.5f, 4.7f);
            Frame(10.5f, 6.6f, 1.4f, 1.1f, true);
            Frame(21.5f, 6.4f, 1.0f, 1.2f, false);
            Frame(2f, 6.2f, 0.9f, 0.9f, false);
            Frame(30.5f, 6.5f, 1.1f, 0.9f, false);
            // a long rug runner and a coat rack
            Q("rug", Art.Px, Art.A(eli ? Pal.EliAccent : Pal.MinaCoat, 0.25f), 16f, 1.09f, 26f, 0.14f, -80);
            Q("rack", Art.Px, Ink(0.5f), 13f, 2.6f, 0.1f, 3.2f, -84);
            Q("coatM", Art.Round, Art.A(Pal.MinaCoat, 0.55f), 12.8f, 3.3f, 0.5f, 1.0f, -83);
            Q("coatE", Art.Round, Art.A(Pal.EliCoat, 0.55f), 13.25f, 3.25f, 0.45f, 0.95f, -83);
        }

        void Rooftops()
        {
            // chimneys and antennas on the roofs around them
            float[] cx = { 2.5f, 9.5f, 19f, 27.5f };
            foreach (float x in cx)
            {
                Q("chimney", Art.Px, Ink(0.16f), x, 2.0f, 0.9f, 2f, -85);
                Q("cap", Art.Px, Ink(0.2f), x, 3.05f, 1.15f, 0.18f, -84);
            }
            Q("antenna", Art.Px, Ink(0.4f), 14f, 3.2f, 0.07f, 4.4f, -85);
            Q("bar", Art.Px, Ink(0.4f), 14f, 4.8f, 1.6f, 0.06f, -85);
            Q("bar", Art.Px, Ink(0.4f), 14f, 4.3f, 1.1f, 0.06f, -85);
            // water tower in the distance
            QA("tower", Art.Round, Art.A(ink, 0.13f), MX(23f), 6.6f, 2.2f, 1.8f, -88, false, 0, farT);
            QA("towerLegs", Art.Px, Art.A(ink, 0.1f), MX(23f), 4.6f, 1.6f, 2.4f, -88, false, 0, farT);
            // string lights across the roofs
            for (int i = 0; i <= 26; i++)
            {
                float t = i / 26f, x = 1.5f + t * 29f, y = 8.2f - Mathf.Sin(t * Mathf.PI * 2f) * 0.25f - Mathf.Sin(t * Mathf.PI) * 0.5f;
                Q("wire", Art.Px, Ink(0.3f), x, y + 0.05f, 1.15f, 0.03f, -84);
                Color bc = i % 3 == 0 ? Pal.MinaScarf : i % 3 == 1 ? Pal.EliAccent : Pal.MinaAccent;
                Q("bulb", Art.Circle, Art.A(bc, 0.9f), x, y - 0.1f, 0.14f, 0.18f, -83);
                var gl = Q("bulbGlow", Art.Glow, Art.A(bc, 0.25f), x, y - 0.1f, 0.9f, 0.9f, -82, true);
                lamps.Add(new Lamp { sr = gl, a = 0.25f, ph = i * 0.7f, flicker = false });
            }
        }

        void Street(bool storm)
        {
            float[] posts = { 3f, 12.5f, 21.5f, 30f };
            foreach (float x in posts)
            {
                Q("pole", Art.Px, Ink(0.6f), x, 3.1f, 0.14f, 4.2f, -84);
                Q("arm", Art.Px, Ink(0.6f), x + 0.35f, 5.15f, 0.8f, 0.1f, -84);
                Q("head", Art.Round, Art.A(Color.Lerp(light, Color.white, 0.4f), 0.95f), x + 0.7f, 5.0f, 0.42f, 0.22f, -83);
                Glow(x + 0.7f, 3.6f, 3.4f, 4.6f, storm ? 0.22f : 0.18f, storm);
                Q("puddle", Art.Glow, Art.A(light, 0.12f), x + 0.7f, 1.05f, 2.4f, 0.3f, -80, true);
            }
            // a parked car, a bench, a traffic light, a sign
            Q("carBody", Art.Round, Ink(0.25f), 17f, 1.65f, 3.6f, 1.0f, -84);
            Q("carTop", Art.Round, Ink(0.25f), 16.8f, 2.35f, 2.0f, 0.8f, -84);
            Q("carWin", Art.Round, Art.A(light, 0.25f), 16.8f, 2.35f, 1.6f, 0.5f, -83);
            Q("wheel", Art.Circle, Ink(0.7f), 15.9f, 1.2f, 0.6f, 0.6f, -83);
            Q("wheel", Art.Circle, Ink(0.7f), 18.2f, 1.2f, 0.6f, 0.6f, -83);
            Q("bench", Art.Px, Ink(0.22f), 7.5f, 1.65f, 1.8f, 0.14f, -84);
            Q("benchBack", Art.Px, Ink(0.22f), 7.5f, 2.15f, 1.8f, 0.1f, -84);
            Q("benchLeg", Art.Px, Ink(0.22f), 6.8f, 1.3f, 0.1f, 0.6f, -84);
            Q("benchLeg", Art.Px, Ink(0.22f), 8.2f, 1.3f, 0.1f, 0.6f, -84);
            Q("tlPole", Art.Px, Ink(0.6f), 26f, 2.8f, 0.12f, 3.6f, -84);
            Q("tlBox", Art.Round, Ink(0.7f), 26f, 4.9f, 0.5f, 1.2f, -83);
            Q("tlRed", Art.Circle, Art.A(new Color(1f, 0.3f, 0.25f), 0.9f), 26f, 5.3f, 0.26f, 0.26f, -82);
            Glow(26f, 5.3f, 1.2f, 1.2f, 0.35f, false);
            Q("signPole", Art.Px, Ink(0.5f), 10f, 2.2f, 0.08f, 2.4f, -84);
            Q("sign", Art.Px, Art.A(eli ? Pal.EliAccent : Pal.MinaAccent, 0.25f), 10f, 3.4f, 1.2f, 0.35f, -83);
            if (storm)
            {
                // bare trees bending in the wind
                foreach (float x in new[] { 6f, 24f })
                {
                    var tr = Holder("tree", x, 1f);
                    QL(tr, "trunk", Art.Px, Ink(0.5f), 0, 1.6f, 0.3f, 3.2f, -85);
                    QL(tr, "branch", Art.Px, Ink(0.45f), 0.5f, 2.8f, 1.2f, 0.12f, -85);
                    QL(tr, "branch", Art.Px, Ink(0.45f), -0.45f, 2.2f, 1.0f, 0.1f, -85);
                    floaters.Add(new Floater { t = tr, bp = tr.localPosition, ph = x, rot = 0 });
                }
            }
        }

        void Crack()
        {
            // Between the worlds: pieces of the house drift in the dark.
            Color voidLo = eli ? new Color(0.02f, 0.02f, 0.06f) : new Color(0.16f, 0.07f, 0.22f);
            Color voidHi = eli ? new Color(0.05f, 0.06f, 0.14f) : new Color(0.46f, 0.18f, 0.42f);
            QA("void", Art.Gradient(voidHi, voidLo), Color.white, g.W / 2f, 14f, g.W + 70, 30, -99);
            var w =Holder("fWindow", 5f, 6.3f, -8f);
            QL(w, "f", Art.Px, Ink(0.45f), 0, 0, 1.8f, 2.0f); QL(w, "s", Art.Px, Art.A(light, 0.25f), 0, 0, 1.5f, 1.7f);
            QL(w, "b", Art.Px, Ink(0.45f), 0, 0, 0.08f, 1.7f); QL(w, "b", Art.Px, Ink(0.45f), 0, 0, 1.5f, 0.08f);
            var fr = Holder("fFrame", 10.5f, 7.7f, 6f);
            QL(fr, "f", Art.Px, Ink(0.5f), 0, 0, 1.2f, 1.4f); QL(fr, "p", Art.Px, Art.A(light, 0.3f), 0, 0, 1.0f, 1.2f);
            QL(fr, "k1", Art.Circle, Art.A(Pal.MinaCoat, 0.6f), -0.2f, -0.1f, 0.3f, 0.4f); QL(fr, "k2", Art.Circle, Art.A(Pal.EliCoat, 0.6f), 0.2f, -0.1f, 0.3f, 0.4f);
            var ch = Holder("fChair", 21.5f, 5.6f, 14f);
            QL(ch, "seat", Art.Px, Ink(0.45f), 0, 0, 1.0f, 0.14f); QL(ch, "back", Art.Px, Ink(0.45f), -0.43f, 0.55f, 0.12f, 1.1f);
            QL(ch, "leg", Art.Px, Ink(0.45f), -0.4f, -0.45f, 0.1f, 0.8f); QL(ch, "leg", Art.Px, Ink(0.45f), 0.4f, -0.45f, 0.1f, 0.8f);
            var dr = Holder("fDoor", 27f, 6.2f, -10f);
            QL(dr, "d", Art.Round, Ink(0.4f), 0, 0, 1.3f, 2.5f); QL(dr, "k", Art.Circle, Art.A(light, 0.6f), 0.4f, 0, 0.14f, 0.14f);
            var ck = Holder("fCake", 16f, 8.2f, 4f);
            QL(ck, "c", Art.Round, Art.A(light, 0.35f), 0, 0, 0.9f, 0.45f); QL(ck, "c1", Art.Px, Art.A(Pal.MinaScarf, 0.7f), -0.15f, 0.35f, 0.06f, 0.28f); QL(ck, "c2", Art.Px, Art.A(Pal.EliScarf, 0.7f), 0.15f, 0.35f, 0.06f, 0.28f);
            var sh = Holder("fShoes", 2.5f, 3.6f, 20f);
            QL(sh, "s1", Art.Round, Art.A(Pal.MinaCoat, 0.6f), -0.2f, 0, 0.3f, 0.16f); QL(sh, "s2", Art.Round, Art.A(Pal.EliCoat, 0.6f), 0.2f, 0, 0.3f, 0.16f);
            foreach (var t in new[] { w, fr, ch, dr, ck, sh })
                floaters.Add(new Floater { t = t, bp = t.localPosition, ph = t.localPosition.x * 1.7f, rot = t.localEulerAngles.z });
        }

        // ---------------------------------------------------------------- animate
        void UpdateDressing(float t, float dt)
        {
            foreach (var l in lamps)
            {
                float k;
                if (l.flicker) k = Mathf.PerlinNoise(t * 7f, l.ph) > 0.22f ? 0.9f + 0.1f * Mathf.Sin(t * 30 + l.ph) : 0.25f;
                else k = 0.85f + 0.15f * Mathf.Sin(t * 1.6f + l.ph);
                l.sr.color = Art.A(l.sr.color, l.a * k);
            }
            foreach (var d in drifters)
            {
                var p = d.t.localPosition;
                p.x -= d.speed * dt;
                if (p.x < -10) p.x = g.W + 10;
                d.t.localPosition = p;
            }
            bool storm = L.scene == "storm";
            foreach (var f in floaters)
            {
                if (storm)
                {
                    float gust = Mathf.Sin(t * 1.3f + f.ph) * 4f + Mathf.Sin(t * 3.1f + f.ph) * 2f;
                    f.t.localRotation = Quaternion.Euler(0, 0, 6f + gust); // the wind blows left in both worlds
                }
                else
                {
                    f.t.localPosition = f.bp + new Vector3(0, Mathf.Sin(t * 0.6f + f.ph) * 0.25f, 0);
                    f.t.localRotation = Quaternion.Euler(0, 0, f.rot + Mathf.Sin(t * 0.4f + f.ph) * 6f);
                }
            }
        }
    }
}
