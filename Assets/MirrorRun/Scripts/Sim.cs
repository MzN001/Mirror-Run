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

    public enum Ev { Jump, Land, HardLand, Lever, Lantern, Rift, Shard, Death, Win, CrumbleStart, CrumbleFall,
                     Dash, WallJump, Spring, Refill, Break }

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
        public readonly float[,] regrow;    // dash crystals come back after a moment
        public Grid other;
        public readonly HashSet<char> open = new HashSet<char>();
        public bool ghostsLit;
        public Vector2 spawn;
        public int shardCount;

        // rows are given exactly as they appear on screen (top line first).
        public Grid(string[] rows, bool isEli, int width)
        {
            W = width; H = rows.Length; this.isEli = isEli;
            t = new char[W, H]; used = new bool[W, H]; crumble = new float[W, H]; fallen = new bool[W, H]; regrow = new float[W, H];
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

        // deep copy (for solvers): layout is shared, state is copied
        Grid(Grid s)
        {
            W = s.W; H = s.H; isEli = s.isEli; t = s.t;
            used = (bool[,])s.used.Clone(); crumble = (float[,])s.crumble.Clone(); fallen = (bool[,])s.fallen.Clone(); regrow = (float[,])s.regrow.Clone();
            open = new HashSet<char>(s.open); ghostsLit = s.ghostsLit; spawn = s.spawn; shardCount = s.shardCount;
        }
        public Grid Clone() => new Grid(this);

        public char At(int x, int r) => (x < 0 || x >= W || r < 0 || r >= H) ? '.' : t[x, r];

        public bool Solid(int x, int r)
        {
            if (x < 0 || x >= W) return true;   // world edges are walls (used for "parking")
            if (r < 0) return false;            // below the floor = the void between worlds
            if (r >= H) return false;
            char c = t[x, r];
            switch (c)
            {
                case '#': return true;
                case '%': return !fallen[x, r];
                case 'x': return !fallen[x, r];   // crate: a dash smashes it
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
        // movement tech
        public float dashT, dashCD, wallLock, springT;
        public int dashDir;
        public bool dashReady = true;
        public int wall;          // -1 / 0 / 1: a wall touching the left / right side
        public bool sliding;      // wall-sliding right now
        public bool Dashing => dashT > 0;
        public Body Clone() => (Body)MemberwiseClone();
    }

    public class Sim
    {
        // Feel constants. Tuned for: ~2.7 tile jump height, ~5 tile jump length.
        public const float Speed = 7.5f, AccGround = 80f, AccAir = 55f, Gravity = 42f, JumpV = 15f,
                           MaxFall = 24f, CoyoteTime = 0.10f, BufferTime = 0.13f, CrumbleTime = 0.5f;
        // Dash (Celeste-style): a short burst that ignores gravity. One per jump, refilled on the ground.
        public const float DashSpeed = 22f, DashTime = 0.15f, DashCooldown = 0.2f;
        public const float WallSlide = 3.2f, WallJumpX = 8.6f, WallJumpLock = 0.16f, SpringV = 23f, RegrowTime = 2.2f;

        public readonly LevelDef L;
        public readonly Grid top, bot;
        public readonly Body mina, eli;
        public bool mirror = true;   // true = opposite directions (default). Rifts toggle it.
        public bool dead, won;
        public readonly List<SimEvent> events = new List<SimEvent>();

        // The storm chase: a wall of storm closes in from the OUTER edge of each world.
        // Mina flees right, Eli flees left (which is the same key, thanks to the mirror).
        public float time, chaseTop = -99, chaseBot = 999;
        public bool Chasing => L.chase > 0;

        public Sim(LevelDef L)
        {
            this.L = L;
            top = new Grid(L.top, false, L.Width);
            bot = new Grid(L.bottom, true, L.Width);
            top.other = bot; bot.other = top;
            mina = new Body { p = top.spawn, face = 1 };
            eli = new Body { p = bot.spawn, face = -1 };
            if (Chasing) { chaseTop = -4f; chaseBot = L.Width + 4f; }
        }

        Sim(Sim s)
        {
            L = s.L; top = s.top.Clone(); bot = s.bot.Clone(); top.other = bot; bot.other = top;
            mina = s.mina.Clone(); eli = s.eli.Clone();
            mirror = s.mirror; dead = s.dead; won = s.won; time = s.time; chaseTop = s.chaseTop; chaseBot = s.chaseBot;
        }
        public Sim Clone() => new Sim(this);

        void Emit(Ev e, bool eliSide, Vector2 p) => events.Add(new SimEvent { type = e, eli = eliSide, pos = p });

        public void Step(float dt, float inputX, bool jumpPressed, bool jumpHeld, bool dashPressed = false)
        {
            if (dead || won) return;
            time += dt;
            if (jumpPressed) { mina.jumpBuf = BufferTime; eli.jumpBuf = BufferTime; }
            float ex = mirror ? -inputX : inputX;

            StepBody(mina, top, inputX, jumpHeld, dashPressed, dt, false);
            StepBody(eli, bot, ex, jumpHeld, dashPressed, dt, true);
            Crumbles(top, dt, false);
            Crumbles(bot, dt, true);
            if (!dead) Triggers(mina, top, false);
            if (!dead) Triggers(eli, bot, true);

            if (Chasing && !dead)
            {
                if (time > L.chaseDelay)
                {
                    // rubber band a little so the storm stays close behind but fair
                    float lag = Mathf.Min(mina.p.x - chaseTop, chaseBot - eli.p.x);
                    float speed = L.chase * (lag > 9f ? 1.6f : 1f);
                    chaseTop += speed * dt; chaseBot -= speed * dt;
                }
                if (mina.p.x - Body.HW < chaseTop) Die(false, mina.p);
                else if (eli.p.x + Body.HW > chaseBot) Die(true, eli.p);
            }

            if (!dead && mina.onExit && eli.onExit && mina.grounded && eli.grounded)
            {
                won = true;
                Emit(Ev.Win, false, mina.p);
            }
        }

        int WallAt(Body b, Grid g)
        {
            int r0 = Mathf.FloorToInt(b.p.y - Body.HH + 0.1f), r1 = Mathf.FloorToInt(b.p.y + Body.HH - 0.1f);
            int cr = Mathf.FloorToInt(b.p.x + Body.HW + 0.08f), cl = Mathf.FloorToInt(b.p.x - Body.HW - 0.08f);
            for (int r = r0; r <= r1; r++)
            {
                if (g.Solid(cr, r)) return 1;
                if (g.Solid(cl, r)) return -1;
            }
            return 0;
        }

        void StepBody(Body b, Grid g, float input, bool held, bool dashPressed, float dt, bool isEli)
        {
            b.coyote = b.grounded ? CoyoteTime : b.coyote - dt;
            b.jumpBuf -= dt;
            b.dashCD -= dt;
            b.wallLock -= dt;
            b.springT -= dt;
            if (b.grounded && !b.Dashing) b.dashReady = true;
            b.wall = WallAt(b, g);

            // --- dash -------------------------------------------------------------
            if (dashPressed && b.dashReady && b.dashCD <= 0)
            {
                b.dashDir = input > 0.01f ? 1 : input < -0.01f ? -1 : b.face;
                b.face = b.dashDir;
                b.dashT = DashTime; b.dashCD = DashCooldown; b.dashReady = false;
                Emit(Ev.Dash, isEli, b.p);
            }
            if (b.Dashing)
            {
                b.dashT -= dt;
                b.v = new Vector2(b.dashDir * DashSpeed, 0);
                // jumping out of a dash on the ground keeps the speed (a "hyper")
                if (b.jumpBuf > 0 && b.coyote > 0)
                {
                    b.dashT = 0; b.v = new Vector2(b.dashDir * Speed * 1.45f, JumpV * 0.85f);
                    b.jumpBuf = 0; b.coyote = 0; b.grounded = false;
                    Emit(Ev.Jump, isEli, b.p);
                }
                else if (b.dashT <= 0) b.v.x = b.dashDir * Speed;
                MoveX(b, g, b.v.x * dt);
                bool was0 = b.grounded;
                b.grounded = false;
                MoveY(b, g, b.v.y * dt);
                if (b.v.y == 0 && was0) b.grounded = true;
                if (b.p.y < -1.0f) Die(isEli, b.p);
                return;
            }

            // --- run ---------------------------------------------------------------
            float target = input * Speed;
            float acc = b.grounded ? AccGround : AccAir;
            if (b.wallLock > 0) acc *= 0.15f;   // a wall jump commits you for a moment
            if (Mathf.Abs(b.v.x) > Speed && Mathf.Sign(b.v.x) == Mathf.Sign(target) && !b.grounded) acc *= 0.25f; // keep momentum
            b.v.x = Mathf.MoveTowards(b.v.x, target, acc * dt);
            if (input > 0.01f) b.face = 1; else if (input < -0.01f) b.face = -1;

            // --- jump / wall jump -----------------------------------------------------
            if (b.jumpBuf > 0 && b.coyote > 0)
            {
                b.v.y = JumpV; b.jumpBuf = 0; b.coyote = 0; b.grounded = false;
                Emit(Ev.Jump, isEli, b.p);
            }
            else if (b.jumpBuf > 0 && !b.grounded && b.wall != 0)
            {
                b.v.y = JumpV * 0.95f; b.v.x = -b.wall * WallJumpX; b.face = -b.wall;
                b.jumpBuf = 0; b.wallLock = WallJumpLock;
                Emit(Ev.WallJump, isEli, b.p);
            }

            float grav = Gravity;
            if (b.v.y > 0 && !held && b.springT <= 0) grav *= 2.6f;     // variable jump height (springs always launch fully)
            if (b.v.y < 0) grav *= 1.15f;             // snappier fall
            b.v.y = Mathf.Max(b.v.y - grav * dt, -MaxFall);

            // wall slide: pressing into a wall while falling holds you on it
            b.sliding = !b.grounded && b.v.y < 0 && b.wall != 0 && Mathf.Sign(input) == b.wall && Mathf.Abs(input) > 0.01f;
            if (b.sliding) b.v.y = Mathf.Max(b.v.y, -WallSlide);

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
            if (b.Dashing)
            {
                // a dash smashes straight through crates
                int fx = Mathf.FloorToInt(b.p.x + (dx > 0 ? Body.HW : -Body.HW));
                for (int r = r0; r <= r1; r++)
                    if (g.At(fx, r) == 'x' && !g.fallen[fx, r])
                    {
                        g.fallen[fx, r] = true;
                        Emit(Ev.Break, g.isEli, new Vector2(fx + 0.5f, r + 0.5f));
                        // the whole stack above goes too
                        for (int up = r + 1; up < g.H && g.At(fx, up) == 'x' && !g.fallen[fx, up]; up++)
                        {
                            g.fallen[fx, up] = true;
                            Emit(Ev.Break, g.isEli, new Vector2(fx + 0.5f, up + 0.5f));
                        }
                    }
            }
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
                {
                    if (g.crumble[x, r] >= 0 && !g.fallen[x, r])
                    {
                        g.crumble[x, r] += dt;
                        if (g.crumble[x, r] >= CrumbleTime)
                        {
                            g.fallen[x, r] = true;
                            Emit(Ev.CrumbleFall, isEli, new Vector2(x + 0.5f, r + 0.5f));
                        }
                    }
                    if (g.regrow[x, r] > 0)
                    {
                        g.regrow[x, r] -= dt;
                        if (g.regrow[x, r] <= 0) g.used[x, r] = false;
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
                        case 'S': // spring pad: launches you high and gives the dash back
                            if (b.v.y <= 0.5f && Overlap(x0, y0, x1, y1, c + 0.1f, r, c + 0.9f, r + 0.4f))
                            {
                                b.v.y = SpringV; b.grounded = false; b.coyote = 0; b.dashReady = true; b.dashT = 0; b.springT = 0.6f;
                                Emit(Ev.Spring, isEli, new Vector2(c + 0.5f, r + 0.2f));
                            }
                            break;
                        case 'r': // dash crystal: refills the dash in mid-air, grows back
                            if (!g.used[c, r] && !b.dashReady && Overlap(x0, y0, x1, y1, c + 0.15f, r + 0.15f, c + 0.85f, r + 0.85f))
                            {
                                g.used[c, r] = true; g.regrow[c, r] = RegrowTime; b.dashReady = true;
                                Emit(Ev.Refill, isEli, new Vector2(c + 0.5f, r + 0.5f));
                            }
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
