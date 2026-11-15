using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    // The siblings, drawn with hand-made cartoon sprites (Kenney "Toon Characters", CC0):
    // Mina = the girl with the headband, Eli = the boy with the spiky hair.
    // A small pose state machine picks idle / walk / run / jump / fall / dash / wall / hurt / cheer / talk.
    public class SiblingView : MonoBehaviour
    {
        public Body b;
        public bool eli;
        public Color accent;
        public SiblingView partner;
        public float near;          // 0 = far apart, 1 = right across the seam from each other
        public bool talking;        // set by Game while this sibling's line is on screen
        public bool celebrate;      // set by Game on a win
        public int pullFrame = -1;  // >= 0: show that frame of the pull animation

        Transform vis;
        SpriteRenderer body, glow, shadow, outline;
        readonly SpriteRenderer[] outlines = new SpriteRenderer[4];
        Vector2 squash = Vector2.one;
        float phase, flash, flinchT, idleT, talkT;
        Vector2 handLocal = new Vector2(0.28f, 0.4f);

        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        const float SpriteH = 1.5f;   // matches the collision box (0.9 tall) so heads never sink into ceilings   // world units for the full 96x128 pose image

        public static SiblingView Create(Transform worldRoot, Body b, bool eli)
        {
            var go = new GameObject(eli ? "Eli" : "Mina");
            go.transform.SetParent(worldRoot, false);
            var v = go.AddComponent<SiblingView>();
            v.Build(b, eli);
            return v;
        }

        Sprite Pose(string name)
        {
            string key = (eli ? "Eli/" : "Mina/") + name;
            if (cache.TryGetValue(key, out var s) && s != null) return s;
            s = Resources.Load<Sprite>("Sprites/" + key);
            if (s == null)
            {
                var tex = Resources.Load<Texture2D>("Sprites/" + key);
                if (tex != null) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            cache[key] = s;
            return s;
        }

        void Build(Body bd, bool isEli)
        {
            b = bd; eli = isEli;
            accent = eli ? Pal.EliAccent : Pal.MinaAccent;
            vis = new GameObject("vis").transform;
            vis.SetParent(transform, false);
            vis.localPosition = new Vector3(0, -Body.HH, 0);

            glow = Art.Quad("glow", vis, Art.Glow, Art.A(accent, 0.15f), new Vector2(0, 0.55f), new Vector2(2.2f, 2.2f), 19, true);
            shadow = Art.Quad("shadow", transform, Art.Glow, new Color(0, 0, 0, 0.45f), new Vector2(0, -Body.HH + 0.03f), new Vector2(0.95f, 0.22f), 18);

            var go = new GameObject("body"); go.transform.SetParent(vis, false);
            body = go.AddComponent<SpriteRenderer>();
            body.sharedMaterial = Art.SpriteMat; body.sortingOrder = 24;
            // a thin, even outline (four offset copies) so they read on the painted backdrops without a halo
            Color oc = eli ? new Color(0.85f, 0.8f, 1f, 0.55f) : new Color(0.1f, 0.05f, 0.03f, 0.7f);
            for (int i = 0; i < 4; i++)
            {
                var og = new GameObject("outline"); og.transform.SetParent(go.transform, false);
                outlines[i] = og.AddComponent<SpriteRenderer>(); outlines[i].sharedMaterial = Art.SpriteMat; outlines[i].sortingOrder = 23;
                outlines[i].color = oc;
            }
            outline = outlines[0];
            SetPose("idle");
        }

        void SetPose(string name)
        {
            var s = Pose(name) ?? Pose("idle");
            if (s == null || body.sprite == s) return;
            body.sprite = s;
            // fit the pose so the whole image is SpriteH tall, feet on the ground
            var bs = s.bounds.size;
            float k = SpriteH / bs.y;
            body.transform.localScale = new Vector3(k, k, 1);
            float d = 0.022f / k;   // outline thickness in world units
            Vector2[] dirs = { new Vector2(d, 0), new Vector2(-d, 0), new Vector2(0, d), new Vector2(0, -d) };
            for (int i = 0; i < 4; i++) if (outlines[i]) { outlines[i].sprite = s; outlines[i].transform.localPosition = dirs[i]; }
            body.transform.localPosition = new Vector3(0, SpriteH / 2f - 0.05f, 0);
        }

        public void Squash(float sx, float sy) => squash = new Vector2(sx, sy);
        public void Flash() => flash = 1f;
        public void Flinch() { flinchT = 0.8f; squash = new Vector2(0.85f, 1.15f); }
        public void Spawn() { squash = new Vector2(0.5f, 1.5f); flash = 1f; }
        public void SetHidden(bool h) { if (vis) vis.gameObject.SetActive(!h); if (shadow) shadow.enabled = !h; }

        // The thread is tied to the hand.
        public Vector3 HandWorld =>
            transform.parent.TransformPoint(new Vector3(b.p.x + b.face * handLocal.x, b.p.y - Body.HH + handLocal.y, 0));
        public Vector3 CenterWorld => transform.parent.TransformPoint(new Vector3(b.p.x, b.p.y, 0));

        public void LateUpdate()
        {
            float dt = Time.deltaTime;
            transform.localPosition = new Vector3(b.p.x, b.p.y, 0);
            squash = Vector2.Lerp(squash, Vector2.one, dt * 12f);
            flinchT = Mathf.MoveTowards(flinchT, 0, dt);
            float speed = Mathf.Abs(b.v.x);

            // closeness to the other sibling (drives the reach)
            bool partnerHere = partner != null && partner.gameObject.activeInHierarchy;
            if (partnerHere)
            {
                float dx = Mathf.Abs(partner.b.p.x - b.p.x);
                float height = Mathf.Clamp01((b.p.y - 1.5f) / 3f) * 0.7f;
                near = (1 - Mathf.Clamp01((dx - 0.6f) / 4f)) * (1 - height);
            }
            else near = Mathf.MoveTowards(near, 0, dt * 3);

            // --- pose state machine --------------------------------------------
            string pose;
            float bob = 0;
            if (flinchT > 0) pose = "hurt";
            else if (celebrate) pose = (Time.time * 4f % 2f) < 1f ? "cheer0" : "cheer1";
            else if (b.Dashing) pose = "slide";
            else if (b.sliding) pose = (Time.time * 6f % 2f) < 1f ? "climb0" : "climb1";
            else if (!b.grounded) pose = b.v.y > 1.5f ? "jump" : "fall";
            else if (speed > 5.2f)
            {
                phase += speed * dt * 1.9f;
                bob = 0f;
                pose = "run" + (Mathf.FloorToInt(phase) % 8);
                idleT = 0;
            }
            else if (speed > 0.5f)
            {
                phase += speed * dt * 1.9f;
                bob = 0f;
                pose = "walk" + (Mathf.FloorToInt(phase) % 8);
                idleT = 0;
            }
            else
            {
                idleT += dt;
                bob = Mathf.Sin(Time.time * 2.4f) * 0.012f;
                if (talking) { talkT += dt * 9f; pose = Mathf.FloorToInt(talkT) % 2 == 0 ? "talk" : "idle"; }
                else if (near > 0.75f) pose = "hold";       // reaching for the other across the seam
                else if (idleT > 6f) pose = "think";
                else pose = "idle";
            }
            if (talking && pose != "talk" && b.grounded && speed < 0.5f) pose = "talk";
            if (pullFrame >= 0) pose = "pull" + Mathf.Clamp(pullFrame, 0, 7);   // set by the prologue's tug of war
            SetPose(pose);

            vis.localPosition = new Vector3(flinchT > 0 ? Mathf.Sin(Time.time * 60f) * 0.02f * flinchT : 0, -Body.HH + bob, 0);
            vis.localScale = new Vector3(b.face * squash.x, squash.y, 1);
            // painted art has no walk frames: lean into the run and sway with each step
            float lean = !b.grounded ? -b.face * 3f : 0f;   // the frames carry the run; just a touch of tilt in the air
            vis.localRotation = Quaternion.Slerp(vis.localRotation, Quaternion.Euler(0, 0, lean), dt * 12f);

            // hand: reach toward the seam when close
            Vector2 rest = new Vector2(0.3f, 0.45f), reach = new Vector2(0.38f, 0.2f);
            handLocal = Vector2.Lerp(handLocal, Vector2.Lerp(rest, reach, Mathf.SmoothStep(0, 1, near)), dt * 10f);

            // Celeste-style read: the character goes a little grey-blue while the dash is spent
            Color tint = b.dashReady ? Color.white : new Color(0.72f, 0.78f, 0.95f);
            body.color = Color.Lerp(body.color, tint, dt * 14f);

            shadow.color = new Color(0, 0, 0, b.grounded ? 0.45f : 0.12f);
            Art.Size(shadow, new Vector2(b.grounded ? 0.95f : 0.6f, b.grounded ? 0.22f : 0.14f));

            flash = Mathf.MoveTowards(flash, 0, dt * 2.5f);
            glow.color = Art.A(Color.Lerp(eli ? new Color(0.8f, 0.65f, 1f) : accent, Color.white, flash), (eli ? 0.22f : 0.1f) + flash * 0.6f);
            Art.Size(glow, Vector2.one * ((eli ? 2.4f : 2.0f) + flash * 1.5f));
        }
    }
}
