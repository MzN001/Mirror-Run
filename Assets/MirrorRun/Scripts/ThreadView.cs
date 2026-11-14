using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // The thread: the last connection between the siblings.
    // Brighter and thicker when they are close, trembling when far, beats with the heart,
    // carries visible pulses from one sibling to the other.
    public class ThreadView : MonoBehaviour
    {
        const int N = 48;
        LineRenderer core, glow;
        public SiblingView a, b;
        public float closeness, beat, whiten, alphaMul = 1f, extraWidth;
        public float touch; // 1 while their hands meet at the seam
        public bool synced;
        readonly Vector3[] pts = new Vector3[N];

        class Pulse { public SpriteRenderer sr; public float t; public bool fromEli; public Color c; }
        readonly List<Pulse> pulses = new List<Pulse>();

        public static ThreadView Create(Transform parent)
        {
            var go = new GameObject("Thread");
            go.transform.SetParent(parent, false);
            var v = go.AddComponent<ThreadView>();
            v.core = v.MakeLine("core", 31);
            v.glow = v.MakeLine("glow", 30);
            return v;
        }

        LineRenderer MakeLine(string n, int order)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = N; lr.useWorldSpace = true; lr.sharedMaterial = Art.AddMat;
            lr.numCapVertices = 4; lr.sortingOrder = order;
            lr.textureMode = LineTextureMode.Stretch;
            return lr;
        }

        public void Bind(SiblingView mina, SiblingView eli) { a = mina; b = eli; }

        public void SendPulse(bool fromEli, Color c)
        {
            var sr = Art.Quad("pulse", transform, Art.Glow, c, Vector2.zero, new Vector2(1.1f, 1.1f), 33, true);
            pulses.Add(new Pulse { sr = sr, t = 0, fromEli = fromEli, c = c });
        }

        public Vector3 Eval(float t)
        {
            Vector3 p0 = a.HandWorld, p3 = b.HandWorld;
            Vector3 p1 = new Vector3(p0.x, p0.y * 0.2f, 0), p2 = new Vector3(p3.x, p3.y * 0.2f, 0);
            float u = 1 - t;
            return u * u * u * p0 + 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t * p3;
        }

        public void LateUpdate()
        {
            if (a == null || b == null) return;
            float dt = Time.deltaTime, time = Time.time;
            beat = Mathf.MoveTowards(beat, 0, dt * 3f);

            float wob = 0.06f + 0.3f * (1 - closeness);
            for (int i = 0; i < N; i++)
            {
                float t = i / (float)(N - 1);
                Vector3 p = Eval(t);
                Vector3 tan = Eval(Mathf.Min(1, t + 0.01f)) - Eval(Mathf.Max(0, t - 0.01f));
                Vector3 nrm = new Vector3(-tan.y, tan.x, 0).normalized;
                p += nrm * Mathf.Sin(t * Mathf.PI) * wob * Mathf.Sin(time * 2.3f + t * 9f);
                p.z = 0;
                pts[i] = p;
            }
            core.SetPositions(pts);
            glow.SetPositions(pts);

            float bright = Mathf.Lerp(0.35f, 1f, Mathf.Max(closeness, touch)) * alphaMul;
            float wh = Mathf.Max(whiten, synced ? 0.6f : 0, touch * 0.7f);
            Color ca = Color.Lerp(new Color(1f, 0.72f, 0.38f), Color.white, wh);
            Color cb = Color.Lerp(new Color(0.42f, 0.86f, 1f), Color.white, wh);
            Color mid = Color.Lerp(Color.Lerp(ca, cb, .5f), Color.white, 0.4f);
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(ca, 0), new GradientColorKey(mid, 0.5f), new GradientColorKey(cb, 1) },
                new[] { new GradientAlphaKey(bright, 0), new GradientAlphaKey(bright * 0.85f, 0.5f), new GradientAlphaKey(bright, 1) });
            core.colorGradient = grad;
            var g2 = new Gradient();
            g2.SetKeys(grad.colorKeys, new[] { new GradientAlphaKey(bright * 0.35f, 0), new GradientAlphaKey(bright * 0.25f, 0.5f), new GradientAlphaKey(bright * 0.35f, 1) });
            glow.colorGradient = g2;

            float w = (0.04f + 0.06f * closeness) * (1 + beat * 0.8f) + extraWidth + touch * 0.04f;
            core.widthMultiplier = w;
            glow.widthMultiplier = w * 6f + 0.1f;

            for (int i = pulses.Count - 1; i >= 0; i--)
            {
                var p = pulses[i];
                p.t += dt / 0.55f;
                float tt = p.fromEli ? 1 - p.t : p.t;
                p.sr.transform.position = Eval(Mathf.Clamp01(tt));
                p.sr.color = Art.A(p.c, Mathf.Sin(Mathf.Clamp01(p.t) * Mathf.PI) * 0.9f + 0.1f);
                if (p.t >= 1)
                {
                    (p.fromEli ? a : b).Flash();
                    Destroy(p.sr.gameObject);
                    pulses.RemoveAt(i);
                }
            }
        }

        public void ClearPulses()
        {
            foreach (var p in pulses) if (p.sr) Destroy(p.sr.gameObject);
            pulses.Clear();
        }
    }
}
