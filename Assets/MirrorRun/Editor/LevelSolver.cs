using System;
using System.Collections.Generic;
using System.Text;
using MirrorRun;
using UnityEngine;

// Best-first search over short held inputs. Proves each level can be finished.
namespace MirrorRun.EditorTools
{
// Run from the menu (Mirror Run/Solve All Levels) or batch mode. Results go to Logs/solver.txt.
public static class LevelSolver
{
    const float Dt = 1f / 120f;
    const int Macro = 9; // 0.075 s per decision

    struct Act { public int x; public int mode; } // mode 0 none, 1 jump+hold, 2 hold, 3 dash, 4 jump tap
    static readonly List<Act> Acts = new List<Act>();

    class Node { public Sim s; public Node parent; public Act a; public int depth; public float h; }

    static Vector2 ExitOf(Grid g)
    {
        for (int x = 0; x < g.W; x++) for (int r = 0; r < g.H; r++) if (g.t[x, r] == 'E') return new Vector2(x + 0.5f, r + 0.5f);
        return Vector2.zero;
    }

    static float H(Sim s, Vector2 em, Vector2 ee)
    {
        float dm = Mathf.Abs(s.mina.p.x - em.x) + 0.4f * Mathf.Abs(s.mina.p.y - em.y);
        float de = Mathf.Abs(s.eli.p.x - ee.x) + 0.4f * Mathf.Abs(s.eli.p.y - ee.y);
        float bonus = 45f * (s.top.open.Count + s.bot.open.Count) + 14f * ((s.top.ghostsLit ? 1 : 0) + (s.bot.ghostsLit ? 1 : 0)) + (s.mirror ? 0 : 12f);
        return dm + de - bonus;
    }

    static string Key(Sim s)
    {
        var b = new StringBuilder();
        void Bd(Body o)
        {
            b.Append((int)Mathf.Round(o.p.x * 3)).Append(',').Append((int)Mathf.Round(o.p.y * 3)).Append(',')
             .Append((int)Mathf.Round(o.v.x / 5)).Append(',').Append((int)Mathf.Round(o.v.y / 6)).Append(',')
             .Append(o.dashReady ? 1 : 0).Append(o.grounded ? 1 : 0).Append(';');
        }
        Bd(s.mina); Bd(s.eli);
        b.Append(s.mirror ? 1 : 0).Append(s.top.open.Count).Append(s.bot.open.Count).Append(s.top.ghostsLit ? 1 : 0).Append(s.bot.ghostsLit ? 1 : 0);
        if (s.Chasing) b.Append('t').Append((int)(s.time * 4));
        return b.ToString();
    }

    static Sim Apply(Sim s, Act a)
    {
        var n = s.Clone();
        for (int i = 0; i < Macro && !n.dead && !n.won; i++)
        {
            bool press = i == 0 && (a.mode == 1 || a.mode == 4);
            bool held = a.mode == 1 || a.mode == 2 || (a.mode == 4 && i < 2);
            bool dash = i == 0 && a.mode == 3;
            n.Step(Dt, a.x, press, held, dash);
            n.events.Clear();
        }
        return n;
    }

    static int Solve(LevelDef L, int maxNodes, out string plan)
    {
        var root = new Sim(L);
        var em = ExitOf(root.top); var ee = ExitOf(root.bot);
        var open = new SortedSet<(float, int)>();
        var nodes = new List<Node>();
        var seen = new HashSet<string>();
        var start = new Node { s = root, depth = 0, h = H(root, em, ee) };
        nodes.Add(start); open.Add((start.h, 0)); seen.Add(Key(root));
        int expanded = 0; Node best = start;
        while (open.Count > 0 && expanded < maxNodes)
        {
            var top = open.Min; open.Remove(top);
            var cur = nodes[top.Item2];
            if (H(cur.s, em, ee) < H(best.s, em, ee)) best = cur;
            expanded++;
            foreach (var a in Acts)
            {
                var ns = Apply(cur.s, a);
                if (ns.dead) continue;
                var node = new Node { s = ns, parent = cur, a = a, depth = cur.depth + 1 };
                if (ns.won)
                {
                    var sb = new StringBuilder();
                    var list = new List<Act>();
                    for (var k = node; k.parent != null; k = k.parent) list.Add(k.a);
                    list.Reverse();
                    foreach (var x in list) sb.Append(x.x < 0 ? 'L' : x.x > 0 ? 'R' : '.').Append("_JHDT"[x.mode]);
                    plan = sb.ToString();
                    return node.depth;
                }
                var key = Key(ns);
                if (!seen.Add(key)) continue;
                node.h = H(ns, em, ee) + node.depth * 0.25f;
                nodes.Add(node);
                open.Add((node.h, nodes.Count - 1));
            }
        }
        plan = $"stuck: Mina ({best.s.mina.p.x:0.0},{best.s.mina.p.y:0.0})  Eli ({best.s.eli.p.x:0.0},{best.s.eli.p.y:0.0})";
        return -expanded;
    }

    // Scripted run: hold a direction for given seconds, log what happens. MR_PROBE="4:L1.0,R6" (level:dir seconds,...)
    public static void Probe()
    {
        log.Clear();
        var spec = System.Environment.GetEnvironmentVariable("MR_PROBE") ?? "4:L1.0,R6";
        var parts = spec.Split(':');
        var s = new Sim(Levels.All[int.Parse(parts[0]) - 1]);
        float t = 0;
        foreach (var seg in parts[1].Split(','))
        {
            int dir = seg[0] == 'L' ? -1 : seg[0] == 'R' ? 1 : 0;
            bool jump = seg.Contains("J"); bool dsh = seg.Contains("D");
            float dur = float.Parse(seg.Substring(1).Replace("J", "").Replace("D", ""), System.Globalization.CultureInfo.InvariantCulture);
            for (float k = 0; k < dur && !s.dead && !s.won; k += Dt)
            {
                s.Step(Dt, dir, jump && k == 0, jump, dsh && k == 0);
                foreach (var e in s.events) Log($"  t={t:0.00} {e.type} {(e.eli ? "Eli" : "Mina")} at {e.pos.x:0.0},{e.pos.y:0.0}");
                s.events.Clear();
                t += Dt;
                if (((int)(t * 120)) % 30 == 0) Log($"t={t:0.00} Mina {s.mina.p.x:0.0},{s.mina.p.y:0.0}  Eli {s.eli.p.x:0.0},{s.eli.p.y:0.0}  openTop={string.Join("", s.top.open)} openBot={string.Join("", s.bot.open)}");
            }
        }
        Log($"END dead={s.dead} won={s.won}");
    }

    [UnityEditor.MenuItem("Mirror Run/Solve All Levels")]
    public static void RunAll() { Run(new[] { System.Environment.GetEnvironmentVariable("MR_LEVEL") ?? "all", System.Environment.GetEnvironmentVariable("MR_NODES") ?? "250000" }); }

    public static void Run(string[] args)
    {
        log.Clear(); Acts.Clear();
        foreach (int x in new[] { -1, 0, 1 }) for (int m = 0; m < 5; m++) Acts.Add(new Act { x = x, mode = m });
        int max = args.Length > 1 ? int.Parse(args[1]) : 120000;
        for (int i = 0; i < Levels.All.Length; i++)
        {
            if (args.Length > 0 && args[0] != "all" && System.Array.IndexOf(args[0].Split(','), (i + 1).ToString()) < 0) continue;
            var L = Levels.All[i];
            var t0 = DateTime.Now;
            int d = Solve(L, max, out var plan);
            double sec = (DateTime.Now - t0).TotalSeconds;
            if (d > 0) Log($"L{i + 1} {L.name,-11} SOLVED in {d * Macro * Dt:0.0}s of play  ({sec:0.0}s search)");
            else Log($"L{i + 1} {L.name,-11} NOT SOLVED after {-d} nodes ({sec:0.0}s)");
            if (plan != null && (d <= 0 || args.Length > 2)) Log("   " + plan);
        }
    }

    static readonly StringBuilder log = new StringBuilder();
    static void Log(string s) { log.AppendLine(s); System.IO.File.WriteAllText("Logs/solver.txt", log.ToString()); UnityEngine.Debug.Log("[Solver] " + s); }
}
}
