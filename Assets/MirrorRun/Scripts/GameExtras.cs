using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // The stuff that makes the world feel alive and rewarding to move through:
    // light motes with a combo chime, birds that scatter, on-screen tips at tricky spots.
    public partial class Game
    {
        class Mote { public SpriteRenderer core, glow; public Vector2 p; public bool eli, got; public float t, ph; }
        class Bird { public Transform t, wing; public Vector2 p, v; public bool eli, flying; public float flap, life, hop; }

        readonly List<Mote> motes = new List<Mote>();
        readonly List<Bird> birds = new List<Bird>();
        int motesGot, motesTotal, combo, bestCombo;
        float comboT, comboPop;

        // ------------------------------------------------------------------ spawn
        void SpawnExtras()
        {
            motes.Clear(); birds.Clear();
            motesGot = 0; motesTotal = 0; combo = 0; comboT = 0;
            if (L == Levels.Prologue) return;
            PlaceMotes(sim.top, topV.transform, false);
            PlaceMotes(sim.bot, botV.transform, true);
            motesTotal = motes.Count;
            if (L.scene == "door" || L.scene == "roof" || L.scene == "street")
            {
                var rnd = new System.Random(li * 31 + 5);
                PlaceBirds(sim.top, topV.transform, false, rnd);
                PlaceBirds(sim.bot, botV.transform, true, rnd);
            }
        }

        static bool Empty(Grid g, int x, int r) => g.At(x, r) == '.';

        static int Surface(Grid g, int x)
        {
            if (x < 0 || x >= g.W) return -1;
            for (int r = 1; r < g.H - 1; r++)
                if (g.Solid(x, r - 1) && Empty(g, x, r) && Empty(g, x, r + 1)) return r;
            return -1;
        }

        void PlaceMotes(Grid g, Transform parent, bool eli)
        {
            Color c = eli ? new Color(0.6f, 0.9f, 1f) : new Color(1f, 0.88f, 0.55f);
            for (int x = 2; x < g.W - 2; x += 3)
            {
                if (Mathf.Abs(x + 0.5f - g.spawn.x) < 2f) continue;
                int sr = Surface(g, x);
                float y;
                if (sr >= 0) y = sr + 0.7f;
                else
                {
                    // over a gap: an arc of light that pays off the jump
                    int a = Surface(g, x - 2), b = Surface(g, x + 2);
                    if (a < 0 && b < 0) continue;
                    y = Mathf.Max(a, b) + 1.9f;
                    if (y >= g.H - 0.5f) continue;
                }
                var m = new Mote { p = new Vector2(x + 0.5f, y), eli = eli, ph = x * 0.7f };
                m.glow = Art.Quad("mote", parent, Art.Glow, Art.A(c, 0.5f), m.p, new Vector2(0.9f, 0.9f), 12, true);
                m.core = Art.Quad("moteCore", parent, Art.Px, Color.Lerp(c, Color.white, 0.5f), m.p, new Vector2(0.16f, 0.16f), 13, false, 45);
                motes.Add(m);
            }
        }

        void PlaceBirds(Grid g, Transform parent, bool eli, System.Random rnd)
        {
            for (int i = 0; i < 5; i++)
            {
                int x = 3 + rnd.Next(Mathf.Max(1, g.W - 6));
                int sr = Surface(g, x);
                if (sr < 0 || Mathf.Abs(x - g.spawn.x) < 4) continue;
                var b = new Bird { eli = eli, p = new Vector2(x + 0.5f, sr + 0.12f), hop = (float)rnd.NextDouble() * 3f };
                var t = new GameObject("bird").transform; t.SetParent(parent, false); t.localPosition = b.p;
                Color body = eli ? new Color(0.25f, 0.32f, 0.5f) : new Color(0.3f, 0.18f, 0.14f);
                Art.Quad("body", t, Art.Round, body, new Vector2(0, 0.12f), new Vector2(0.34f, 0.22f), 14);
                Art.Quad("head", t, Art.Circle, body, new Vector2(0.15f, 0.24f), new Vector2(0.17f, 0.17f), 14);
                Art.Quad("beak", t, Art.Tri, new Color(1f, 0.7f, 0.3f), new Vector2(0.26f, 0.23f), new Vector2(0.08f, 0.07f), 15, false, -90);
                Art.Quad("eye", t, Art.Circle, Color.white, new Vector2(0.18f, 0.26f), new Vector2(0.04f, 0.04f), 15);
                b.wing = new GameObject("wing").transform; b.wing.SetParent(t, false); b.wing.localPosition = new Vector3(-0.02f, 0.16f, 0);
                Art.Quad("w", b.wing, Art.Tri, Color.Lerp(body, Color.black, 0.25f), new Vector2(0, 0.08f), new Vector2(0.26f, 0.18f), 16);
                if (rnd.NextDouble() < 0.5) t.localScale = new Vector3(-1, 1, 1);
                b.t = t;
                birds.Add(b);
            }
        }

        // ------------------------------------------------------------------ update
        void UpdateExtras(float dt)
        {
            float time = Time.time;
            comboT -= dt; comboPop = Mathf.MoveTowards(comboPop, 0, dt * 3f);
            if (comboT <= 0) combo = 0;
            bool live = st == St.Play && sim != null;

            foreach (var m in motes)
            {
                if (m.got)
                {
                    m.t += dt;
                    float k = Mathf.Clamp01(m.t / 0.3f);
                    m.glow.transform.localScale = Vector3.one * Mathf.Max(0.0001f, (1 + k * 1.5f) * 0.9f / m.glow.sprite.bounds.size.x);
                    m.glow.color = Art.A(m.glow.color, 0.6f * (1 - k));
                    m.core.enabled = false;
                    continue;
                }
                Vector2 bob = new Vector2(0, Mathf.Sin(time * 3f + m.ph) * 0.08f);
                m.glow.transform.localPosition = m.p + bob; m.core.transform.localPosition = m.p + bob;
                m.core.transform.localRotation = Quaternion.Euler(0, 0, 45 + time * 90f);
                if (!live) continue;
                var body = m.eli ? sim.eli : sim.mina;
                if ((body.p - m.p).sqrMagnitude < 0.42f) Collect(m);
            }

            foreach (var b in birds)
            {
                if (!b.t.gameObject.activeSelf) continue;
                if (!b.flying)
                {
                    // hop and peck until someone runs close
                    b.hop -= dt;
                    float y = 0;
                    if (b.hop < 0) { y = Mathf.Sin(Mathf.Clamp01(-b.hop / 0.2f) * Mathf.PI) * 0.12f; if (b.hop < -0.2f) b.hop = Random.Range(0.8f, 3f); }
                    b.t.localPosition = b.p + new Vector2(0, y);
                    b.t.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(time * 2f + b.p.x) > 0.85f ? -20f : 0f);
                    var body = b.eli ? sim?.eli : sim?.mina;
                    if (live && body != null && Mathf.Abs(body.p.x - b.p.x) < 3.2f && Mathf.Abs(body.p.y - b.p.y) < 2.5f)
                    {
                        b.flying = true;
                        float away = Mathf.Sign(b.p.x - body.p.x); if (away == 0) away = 1;
                        b.v = new Vector2(away * Random.Range(3f, 5f), Random.Range(5f, 7f));
                        b.t.localScale = new Vector3(away, 1, 1);
                        Sfx(Synth.Tick, 0.25f, Random.Range(2.2f, 2.9f));
                        Sfx(Synth.Tick, 0.2f, Random.Range(2.6f, 3.2f));
                        var w = (b.eli ? botV : topV).transform.TransformPoint(b.p);
                        fx.Burst(w, b.eli ? new Color(0.6f, 0.75f, 1f) : new Color(0.9f, 0.75f, 0.6f), 5, 2f, 0.06f);
                    }
                }
                else
                {
                    b.life += dt;
                    b.v.y += 2f * dt;
                    b.p += b.v * dt;
                    b.t.localPosition = b.p;
                    b.flap += dt * 28f;
                    b.wing.localScale = new Vector3(1, Mathf.Sin(b.flap) * 1.3f, 1);
                    b.t.localRotation = Quaternion.Euler(0, 0, 10f * Mathf.Sign(b.t.localScale.x));
                    if (b.life > 3f) b.t.gameObject.SetActive(false);
                }
            }
        }

        void Collect(Mote m)
        {
            m.got = true; motesGot++;
            combo = comboT > 0 ? combo + 1 : 1;
            comboT = 0.9f; comboPop = 1f;
            if (combo > bestCombo) bestCombo = combo;
            float pitch = 1f + Mathf.Min(combo - 1, 14) * 0.06f;   // each mote in a row rings a little higher
            Sfx(Synth.Coin ?? Synth.Shard, 0.45f, pitch);
            Sfx(Synth.Tick, 0.18f, pitch * 1.5f);
            var wv = m.eli ? botV : topV;
            fx.Burst(wv.transform.TransformPoint(m.p), m.glow.color, 7, 2.5f, 0.08f);
            if (combo > 0 && combo % 5 == 0)
            {
                Sfx(Synth.Lantern, 0.45f, 1.2f + combo * 0.02f);
                thread.SendPulse(m.eli, Color.white);
                fx.Ring(wv.transform.TransformPoint(m.p), Color.white);
            }
        }

        // ------------------------------------------------------------------ photo tour (dev tool)
        // Launch with -mrtour: visits every level, stands the siblings mid-level and saves a
        // screenshot of each into a "shots" folder next to the game. No input needed.
        public static bool TourRequested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mrtour") >= 0;

        // Launch with -mrvideo: records the opening, a bit of play and the ending as 30 fps JPG frames
        // into vid/<segment>/ next to the game, for cutting a trailer. Game time is locked to the frames.
        public static bool VideoRequested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mrvideo") >= 0;
        string vidSeg; int vidFrame;
        System.Collections.IEnumerator VideoCapture()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                if (vidSeg == null) continue;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                string dir = System.IO.Path.Combine(Application.dataPath, "..", "vid", vidSeg);
                System.IO.Directory.CreateDirectory(dir);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"f{vidFrame++:00000}.jpg"), tex.EncodeToJPG(90));
                Destroy(tex);
            }
        }
        System.Collections.IEnumerator VideoSeq()
        {
            Time.captureFramerate = 30;
            StartCoroutine(VideoCapture());
            // 1. the opening: tug of war, the strike, the split, the title
            vidSeg = "a_opening"; vidFrame = 0;
            StartCoroutine(PrologueSeq());
            while (st == St.Intro) yield return null;
            for (int i = 0; i < 75; i++) yield return null;
            // 2. play: level 1 on autopilot, both siblings moving at once
            vidSeg = null; yield return null;
            st = St.Play; titleA = 0; split = 1; fade = 0; cine = false; camOverride = false;
            LoadLevel(0); timing = false;
            vidSeg = "b_play"; vidFrame = 0;
            for (int i = 0; i < 300; i++)
            {
                autoMove = 1; autoJumpHeld = (i % 26) < 12; autoJump = (i % 26) == 0 && i > 20;
                yield return null;
            }
            autoMove = 0; autoJump = autoJumpHeld = false;
            // 3. the ending: the worlds merge, they walk in and hug
            vidSeg = null; yield return null;
            int fi = System.Array.FindIndex(Levels.All, l => l.final);
            st = St.Play; LoadLevel(fi); timing = false;
            PlaceAt(sim.mina, sim.top, sim.top.W - 4); PlaceAt(sim.eli, sim.bot, sim.bot.W - 4);
            for (int i = 0; i < 20; i++) yield return null;
            vidSeg = "c_ending"; vidFrame = 0;
            StartCoroutine(EndingSeq());
            for (int i = 0; i < 30 * 70 && !(st == St.Results && resultsA >= 1); i++) yield return null;
            for (int i = 0; i < 45; i++) yield return null;
            vidSeg = null; yield return null;
            System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "vid", "done.txt"), "ok");
            Application.Quit();
        }

        public static bool CineRequested => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mrcine") >= 0;

        // Launch with -mrcine: records the opening and the ending as a series of shots.
        System.Collections.IEnumerator CineTour()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots");
            System.IO.Directory.CreateDirectory(dir);
            int n = 0;
            StartCoroutine(PrologueSeq());
            for (float t = 0; t < 70f && st == St.Intro; t += 2f) { yield return new WaitForSecondsRealtime(2f); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"A{n++:00}.png")); }
            yield return new WaitForSecondsRealtime(1.5f); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"A{n++:00}.png"));
            yield return new WaitForSecondsRealtime(2.5f); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"A{n++:00}.png"));
            int fi = System.Array.FindIndex(Levels.All, l => l.final);
            st = St.Play; titleA = 0; split = 1; fade = 0; cine = false; camOverride = false;
            LoadLevel(fi); timing = false;
            PlaceAt(sim.mina, sim.top, sim.top.W - 4); PlaceAt(sim.eli, sim.bot, sim.bot.W - 4);
            yield return new WaitForSecondsRealtime(1f);
            n = 0;
            StartCoroutine(EndingSeq());
            for (float t = 0; t < 90f; t += 2f)
            {
                yield return new WaitForSecondsRealtime(2f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"E{n++:00}.png"));
                if (st == St.Results && resultsA >= 1) break;
            }
            yield return new WaitForSecondsRealtime(3f); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"E{n++:00}.png"));
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "done.txt"), "ok");
            Application.Quit();
        }

        System.Collections.IEnumerator TourSeq()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, "..", "shots");
            System.IO.Directory.CreateDirectory(dir);
            for (int i = 0; i < Levels.All.Length; i++)
            {
                st = St.Play; split = 1; fade = 0; titleA = 0; cine = false; camOverride = false;
                LoadLevel(i);
                timing = false; surveyT = 0;
                float W = sim.top.W;
                foreach (var pick in new[] { 0.3f, 0.47f })
                {
                    PlaceAt(sim.mina, sim.top, Mathf.RoundToInt(W * pick));
                    PlaceAt(sim.eli, sim.bot, Mathf.RoundToInt(W * (1 - pick)));
                    for (int f = 0; f < 90; f++) yield return null;   // let the camera settle
                    ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, $"L{i + 1}_{(int)(pick * 100)}.png"));
                    yield return null; yield return null;
                }
            }
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "done.txt"), "ok");
            Application.Quit();
        }

        static void PlaceAt(Body b, Grid g, int x)
        {
            for (int dx = 0; dx < g.W; dx++)
                foreach (int cx in new[] { x + dx, x - dx })
                {
                    int r = Surface(g, cx);
                    if (r < 0) continue;
                    b.p = new Vector2(cx + 0.5f, r + Body.HH + 0.001f); b.v = Vector2.zero; b.grounded = true;
                    return;
                }
        }

        // ------------------------------------------------------------------ UI
        void DrawExtrasHUD(float W, float H)
        {
            if (!(st == St.Play || st == St.Win || st == St.Dead) || L == null) return;

            // controls bar (top left, under the level name): only the moves learned so far
            {
                string keys = "[← →] move     [SPACE] jump";
                if (li >= 1) keys += "     wall + [SPACE] wall jump";
                if (li >= 2) keys += "     [SHIFT] dash";
                keys += "     [R] restart";
                var ks = new GUIStyle(sSmall) { alignment = TextAnchor.MiddleLeft, fontSize = Mathf.RoundToInt(H / 50f) };
                float kw = ks.CalcSize(new GUIContent(keys)).x + 28;
                Fill(new Rect(12, 16 + H * 0.045f, kw, H * 0.045f), new Color(0.04f, 0.03f, 0.08f, 0.55f));
                Label(new Rect(26, 16 + H * 0.045f, kw, H * 0.045f), keys, ks, new Color(1f, 0.94f, 0.86f, 0.9f), false);
            }

            // wall-jump coach (the stairwell level): reads what Mina is doing and says the next step
            if (L.scene == "stairs" && sim != null && st == St.Play && sim.mina.p.y < 9f)
            {
                var m = sim.mina; string coach = null;
                bool inShaft = m.p.x > 12.5f && m.p.x < 18f;
                if (!m.grounded && m.wall != 0)
                    coach = "[SPACE]  NOW!  leap off the wall " + (m.wall > 0 ? "←" : "→");
                else if (!m.grounded && inShaft && m.wallLock > -0.4f)
                    coach = "hold " + (m.face > 0 ? "→" : "←") + "  toward the other wall";
                else if (m.grounded && inShaft)
                    coach = "[SPACE]  jump at a wall and hold toward it";
                if (coach != null)
                {
                    Vector3 sp = cam.WorldToScreenPoint(minaV.CenterWorld + Vector3.up * 1.4f);
                    var cs = new GUIStyle(sSmall) { fontStyle = FontStyle.Bold };
                    var sz = cs.CalcSize(new GUIContent(coach));
                    float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 8f);
                    Rect box = new Rect(Mathf.Clamp(sp.x - sz.x / 2 - 16, 8, W - sz.x - 40), H - sp.y - sz.y - 12, sz.x + 32, sz.y + 12);
                    Fill(box, new Color(0.06f, 0.04f, 0.1f, 0.8f));
                    Fill(new Rect(box.x, box.yMax - 3, box.width, 3), new Color(1f, 0.82f, 0.4f, pulse));
                    Label(box, coach, cs, new Color(1f, 0.95f, 0.8f, pulse), false);
                }
            }
            // motes counter and the combo pop
            var rs = new GUIStyle(sHud) { alignment = TextAnchor.UpperCenter };
            Color hc = L.scene == "crack" ? new Color(1f, 0.92f, 0.88f, 0.85f) : new Color(0.25f, 0.12f, 0.08f, 0.8f);
            Label(new Rect(W / 2 - 200, 12, 400, 40), "✦ " + motesGot + " / " + motesTotal, rs, hc, false);
            if (combo >= 3)
            {
                var m = GUI.matrix;
                float s = 1f + comboPop * 0.5f;
                GUIUtility.ScaleAroundPivot(new Vector2(s, s), new Vector2(W / 2, H * 0.085f));
                Label(new Rect(0, H * 0.06f, W, H * 0.05f), "x" + combo + (combo >= 10 ? "  !!" : combo >= 5 ? "  !" : ""), sMid,
                      Color.Lerp(new Color(1f, 0.85f, 0.4f), Color.white, comboPop), true);
                GUI.matrix = m;
            }

            // tips pop up right before the tricky spot
            if (L.tips == null || sim == null || st != St.Play) return;
            float half = LW / 2f;
            foreach (var tip in L.tips)
            {
                float dx = tip.x - sim.mina.p.x;
                if (dx > 8f || dx < -1.5f) continue;
                float a = Mathf.Clamp01((8f - dx) / 2.5f) * Mathf.Clamp01((dx + 1.5f) / 1.2f);
                if (levelDeaths >= 2) a = Mathf.Max(a, 0.9f * Mathf.Clamp01((8f - dx) / 2.5f));
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(tip.x + 0.5f - half, tip.r + 2.4f, 0));
                float x = sp.x, y = H - sp.y;
                var size = sSmall.CalcSize(new GUIContent(tip.text));
                float w = size.x + 36, h = size.y + 16;
                float bob = Mathf.Sin(Time.time * 3f) * 4f;
                Rect box = new Rect(Mathf.Clamp(x - w / 2, 8, W - w - 8), y - h + bob, w, h);
                Fill(box, new Color(0.06f, 0.04f, 0.1f, 0.72f * a));
                Fill(new Rect(box.x, box.yMax - 3, box.width, 3), new Color(1f, 0.82f, 0.4f, 0.9f * a));
                Label(box, tip.text, sSmall, new Color(1, 1, 1, a), false);
                Label(new Rect(x - 20, box.yMax - 6, 40, 30), "▼", sSmall, new Color(1f, 0.82f, 0.4f, a), false);
            }
        }
    }
}
