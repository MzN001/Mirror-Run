using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // Pure gameplay simulation. No rendering here, so it can be stepped headless (tests, solvers).
    //
    // Coordinates are LOCAL to each world: x = 0..W (left to right on screen),
    // r / y = 0..H measured AWAY from the seam. Row 0 is the floor that touches the seam.
    // Mina's world is drawn as-is above the seam, Eli's world is drawn flipped below it,
    // which is what gives him "reversed gravity" for free.

    public enum Ev { Jump, Land, HardLand, Lever, Lantern, Rift, Shard, Death, Win, CrumbleStart, CrumbleFall }

    public struct SimEvent
    {
        public Ev type;
        public bool eli;      // which sibling / world caused it
        public Vector2 pos;   // local position in that world
    }

    public class Grid
    {
        public readonly int W, H;
        public readonly bool isEli;
        public readonly char[,] t;
        public readonly bool[,] used;
        public readonly float[,] crumble;   // < 0 = untouched
        public readonly bool[,] fallen;
        public Grid other;
        public readonly HashSet<char> open = new HashSet<char>();
        public bool ghostsLit;
        public Vector2 spawn;
        public int shardCount;

        // rows are given exactly as they appear on screen (top line first).
        public Grid(string[] rows, bool isEli, int width)
        {
            W = width; H = rows.Length; this.isEli = isEli;
            t = new char[W, H]; used = new bool[W, H]; crumble = new float[W, H]; fallen = new bool[W, H];
            for (int i = 0; i < H; i++)
            {
                string s = (rows[i] ?? "").PadRight(W, '.');
                int r = isEli ? i : H - 1 - i;
                for (int x = 0; x < W; x++)
                {
                    char c = s[x];
                    if (c == ' ') c = '.';
                    if (c == 'P') { spawn = new Vector2(x + 0.5f, r + Body.HH + 0.001f); c = '.'; }
                    if (c == '&') shardCount++;
                    t[x, r] = c;
                    crumble[x, r] = -1f;
                }
            }
        }

        public char At(int x, int r) => (x < 0 || x >= W || r < 0 || r >= H) ? '.' : t[x, r];

        public bool Solid(int x, int r)
        {
            if (x < 0 || x >= W) return true;   // world edges are walls (used for "parking")
            if (r < 0 || r >= H) return false;  // below the floor = the void between worlds
            char c = t[x, r];
            switch (c)
            {
                case '#': return true;
                case '%': return !fallen[x, r];
                case '+': return ghostsLit;
                case 'A': case 'B': case 'D': return !open.Contains(c);
            }
            return false;
        }

        public static bool IsGate(char c) => c == 'A' || c == 'B' || c == 'D';
        public static bool IsLever(char c) => c == 'a' || c == 'b' || c == 'd';
    }

    public class Body
    {
        public const float HW = 0.30f, HH = 0.45f;
        public Vector2 p, v;
        public bool grounded;
        public float coyote, jumpBuf;
        public int face = 1;
        public bool onExit;
    }

    public class Sim
    {
        // Feel constants. Tuned for: ~2.7 tile jump height, ~5 tile jump length.
        public const float Speed = 7.5f, AccGround = 80f, AccAir = 55f, Gravity = 42f, JumpV = 15f,
                           MaxFall = 24f, CoyoteTime = 0.10f, BufferTime = 0.13f, CrumbleTime = 0.5f;

        public readonly Grid top, bot;
        public readonly Body mina, eli;
        public bool mirror = true;   // true = opposite directions (default). Rifts toggle it.
        public bool dead, won;
        public readonly List<SimEvent> events = new List<SimEvent>();

        public Sim(LevelDef L)
        {
            top = new Grid(L.top, false, LevelDef.W);
            bot = new Grid(L.bottom, true, LevelDef.W);
            top.other = bot; bot.other = top;
            mina = new Body { p = top.spawn, face = 1 };
            eli = new Body { p = bot.spawn, face = -1 };
        }

        void Emit(Ev e, bool eliSide, Vector2 p) => events.Add(new SimEvent { type = e, eli = eliSide, pos = p });

        public void Step(float dt, float inputX, bool jumpPressed, bool jumpHeld)
        {
            if (dead || won) return;
            if (jumpPressed) { mina.jumpBuf = BufferTime; eli.jumpBuf = BufferTime; }
            float ex = mirror ? -inputX : inputX;

            StepBody(mina, top, inputX, jumpHeld, dt, false);
            StepBody(eli, bot, ex, jumpHeld, dt, true);
            Crumbles(top, dt, false);
            Crumbles(bot, dt, true);
            if (!dead) Triggers(mina, top, false);
            if (!dead) Triggers(eli, bot, true);

            if (!dead && mina.onExit && eli.onExit && mina.grounded && eli.grounded)
            {
                won = true;
                Emit(Ev.Win, false, mina.p);
            }
        }

        void StepBody(Body b, Grid g, float input, bool held, float dt, bool isEli)
        {
            float target = input * Speed;
            float acc = b.grounded ? AccGround : AccAir;
            b.v.x = Mathf.MoveTowards(b.v.x, target, acc * dt);
            if (input > 0.01f) b.face = 1; else if (input < -0.01f) b.face = -1;

            b.coyote = b.grounded ? CoyoteTime : b.coyote - dt;
            b.jumpBuf -= dt;
            if (b.jumpBuf > 0 && b.coyote > 0)
            {
                b.v.y = JumpV; b.jumpBuf = 0; b.coyote = 0; b.grounded = false;
                Emit(Ev.Jump, isEli, b.p);
            }

            float grav = Gravity;
            if (b.v.y > 0 && !held) grav *= 2.6f;     // variable jump height
            if (b.v.y < 0) grav *= 1.15f;             // snappier fall
            b.v.y = Mathf.Max(b.v.y - grav * dt, -MaxFall);

            MoveX(b, g, b.v.x * dt);
            bool was = b.grounded; float vy = b.v.y;
            b.grounded = false;
            MoveY(b, g, b.v.y * dt);
            if (b.grounded && !was) Emit(vy < -13f ? Ev.HardLand : Ev.Land, isEli, b.p);

            if (b.grounded)
            {
                int ry = Mathf.FloorToInt(b.p.y - Body.HH - 0.05f);
                int c0 = Mathf.FloorToInt(b.p.x - Body.HW + 0.02f), c1 = Mathf.FloorToInt(b.p.x + Body.HW - 0.02f);
                for (int c = c0; c <= c1; c++)
                    if (g.At(c, ry) == '%' && g.crumble[c, ry] < 0)
                    {
                        g.crumble[c, ry] = 0f;
                        Emit(Ev.CrumbleStart, isEli, new Vector2(c + 0.5f, ry + 0.5f));
                    }
            }

            if (b.p.y < -1.0f) Die(isEli, b.p);
        }

        void MoveX(Body b, Grid g, float dx)
        {
            if (dx == 0) return;
            b.p.x += dx;
            int r0 = Mathf.FloorToInt(b.p.y - Body.HH + 0.01f), r1 = Mathf.FloorToInt(b.p.y + Body.HH - 0.01f);
            if (dx > 0)
            {
                int cx = Mathf.FloorToInt(b.p.x + Body.HW);
                for (int r = r0; r <= r1; r++)
                    if (g.Solid(cx, r)) { b.p.x = cx - Body.HW - 0.0001f; b.v.x = 0; break; }
            }
            else
            {
                int cx = Mathf.FloorToInt(b.p.x - Body.HW);
                for (int r = r0; r <= r1; r++)
                    if (g.Solid(cx, r)) { b.p.x = cx + 1 + Body.HW + 0.0001f; b.v.x = 0; break; }
            }
        }

        void MoveY(Body b, Grid g, float dy)
        {
            if (dy == 0) return;
            b.p.y += dy;
            int c0 = Mathf.FloorToInt(b.p.x - Body.HW + 0.01f), c1 = Mathf.FloorToInt(b.p.x + Body.HW - 0.01f);
            if (dy < 0)
            {
                int ry = Mathf.FloorToInt(b.p.y - Body.HH);
                for (int c = c0; c <= c1; c++)
                    if (g.Solid(c, ry)) { b.p.y = ry + 1 + Body.HH; b.v.y = 0; b.grounded = true; break; }
            }
            else
            {
                int ry = Mathf.FloorToInt(b.p.y + Body.HH);
                for (int c = c0; c <= c1; c++)
                    if (g.Solid(c, ry)) { b.p.y = ry - Body.HH - 0.0001f; b.v.y = 0; break; }
            }
        }

        void Crumbles(Grid g, float dt, bool isEli)
        {
            for (int x = 0; x < g.W; x++)
                for (int r = 0; r < g.H; r++)
                    if (g.crumble[x, r] >= 0 && !g.fallen[x, r])
                    {
                        g.crumble[x, r] += dt;
                        if (g.crumble[x, r] >= CrumbleTime)
                        {
                            g.fallen[x, r] = true;
                            Emit(Ev.CrumbleFall, isEli, new Vector2(x + 0.5f, r + 0.5f));
                        }
                    }
        }

        static bool Overlap(float ax0, float ay0, float ax1, float ay1, float bx0, float by0, float bx1, float by1)
            => ax0 < bx1 && ax1 > bx0 && ay0 < by1 && ay1 > by0;

        void Triggers(Body b, Grid g, bool isEli)
        {
            float hw = Body.HW * 0.8f, hh = Body.HH * 0.85f;
            float x0 = b.p.x - hw, x1 = b.p.x + hw, y0 = b.p.y - hh, y1 = b.p.y + hh;
            b.onExit = false;
            for (int c = Mathf.FloorToInt(x0); c <= Mathf.FloorToInt(x1); c++)
                for (int r = Mathf.FloorToInt(y0); r <= Mathf.FloorToInt(y1); r++)
                {
                    char ch = g.At(c, r);
                    switch (ch)
                    {
                        case '^':
                            if (Overlap(x0, y0, x1, y1, c + 0.12f, r, c + 0.88f, r + 0.45f)) { Die(isEli, b.p); return; }
                            break;
                        case 'v':
                            if (Overlap(x0, y0, x1, y1, c + 0.12f, r + 0.55f, c + 0.88f, r + 1f)) { Die(isEli, b.p); return; }
                            break;
                        case 'E':
                            if (b.p.x >= c && b.p.x < c + 1) b.onExit = true;
                            break;
                        case 'a': case 'b': case 'd':
                            if (!g.used[c, r]) { g.used[c, r] = true; g.other.open.Add(char.ToUpper(ch)); Emit(Ev.Lever, isEli, new Vector2(c + 0.5f, r + 0.5f)); }
                            break;
                        case 'o':
                            if (!g.used[c, r]) { g.used[c, r] = true; g.other.ghostsLit = true; Emit(Ev.Lantern, isEli, new Vector2(c + 0.5f, r + 0.5f)); }
                            break;
                        case '$':
                            if (!g.used[c, r]) { g.used[c, r] = true; mirror = !mirror; Emit(Ev.Rift, isEli, new Vector2(c + 0.5f, r + 0.5f)); }
                            break;
                        case '&':
                            if (!g.used[c, r]) { g.used[c, r] = true; Emit(Ev.Shard, isEli, new Vector2(c + 0.5f, r + 0.5f)); }
                            break;
                    }
                }
        }

        void Die(bool isEli, Vector2 p)
        {
            if (dead) return;
            dead = true;
            Emit(Ev.Death, isEli, p);
        }

        // Marks every memory shard as already collected (used when replaying a level after collecting it).
        public void ConsumeShards()
        {
            foreach (var g in new[] { top, bot })
                for (int x = 0; x < g.W; x++)
                    for (int r = 0; r < g.H; r++)
                        if (g.t[x, r] == '&') g.used[x, r] = true;
        }
    }
}
