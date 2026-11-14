using UnityEngine;

namespace MirrorRun
{
    // Procedural character: raincoat, scarf, hair, blinking eyes, squash & stretch, walk cycle.
    public class SiblingView : MonoBehaviour
    {
        public Body b;
        public bool eli;
        Transform vis, legL, legR, tail, tail2, hand, pony;
        SpriteRenderer glow, eyeL, eyeR, pupilL, pupilR, shineL, shineR, mouth, shadow;
        Vector2 squash = Vector2.one;
        float phase, flash, blinkT, flinchT;
        public Color accent;

        // Acting: they look for each other, and reach for each other across the seam.
        public SiblingView partner;
        public float near;                 // 0 = far apart, 1 = right on top of each other
        Vector2 handLocal = new Vector2(0.27f, 0.36f);
        Vector2 look;
        // Celeste-style read: the scarf dims while the dash is spent
        readonly System.Collections.Generic.List<SpriteRenderer> scarfParts = new System.Collections.Generic.List<SpriteRenderer>();
        Color scarfC; float dashGlow = 1;

        public static SiblingView Create(Transform worldRoot, Body b, bool eli)
        {
            var go = new GameObject(eli ? "Eli" : "Mina");
            go.transform.SetParent(worldRoot, false);
            var v = go.AddComponent<SiblingView>();
            v.Build(b, eli);
            return v;
        }

        void Build(Body body, bool isEli)
        {
            b = body; eli = isEli;
            accent = eli ? Pal.EliAccent : Pal.MinaAccent;
            Color coat = eli ? Pal.EliCoat : Pal.MinaCoat, scarf = eli ? Pal.EliScarf : Pal.MinaScarf;
            Color hair = eli ? Pal.EliHair : Pal.MinaHair, skin = eli ? Pal.SkinCold : Pal.Skin;
            Color outline = eli ? new Color(0.02f, 0.03f, 0.08f) : new Color(0.2f, 0.08f, 0.06f);
            Color boots = Color.Lerp(hair, Color.black, 0.3f);

            vis = new GameObject("vis").transform;
            vis.SetParent(transform, false);
            vis.localPosition = new Vector3(0, -Body.HH, 0);

            glow = Art.Quad("glow", vis, Art.Glow, Art.A(accent, eli ? 0.35f : 0.25f), new Vector2(0, 0.5f), new Vector2(2f, 2f), 19, true);
            // contact shadow on the ground
            shadow = Art.Quad("shadow", transform, Art.Glow, new Color(0, 0, 0, 0.45f), new Vector2(0, -Body.HH + 0.03f), new Vector2(0.95f, 0.22f), 18);

            legL = Leg(boots, -0.1f); legR = Leg(boots, 0.1f);
            Art.Quad("outBody", vis, Art.Round, outline, new Vector2(0, 0.38f), new Vector2(0.62f, 0.58f), 20);
            Art.Quad("outHead", vis, Art.Circle, outline, new Vector2(0, 0.74f), new Vector2(0.56f, 0.56f), 20);
            Art.Quad("coat", vis, Art.Round, coat, new Vector2(0, 0.38f), new Vector2(0.52f, 0.48f), 22);
            // form shading: darker toward the hem, a soft highlight up top, seams and pockets
            Art.Quad("coatShade", vis, Art.Shade, Art.A(Color.white, 0.38f), new Vector2(0, 0.36f), new Vector2(0.5f, 0.42f), 23);
            Art.Quad("coatLight", vis, Art.Glow, Art.A(Color.Lerp(coat, Color.white, 0.6f), 0.35f), new Vector2(-0.08f, 0.5f), new Vector2(0.4f, 0.32f), 23, true);
            Art.Quad("placket", vis, Art.Px, Art.A(Color.Lerp(coat, Color.black, 0.35f), 0.8f), new Vector2(0.04f, 0.33f), new Vector2(0.025f, 0.36f), 23);
            Art.Quad("button", vis, Art.Circle, Art.A(Color.white, 0.75f), new Vector2(0.08f, 0.4f), new Vector2(0.05f, 0.05f), 24);
            Art.Quad("button", vis, Art.Circle, Art.A(Color.white, 0.75f), new Vector2(0.08f, 0.28f), new Vector2(0.05f, 0.05f), 24);
            Art.Quad("pocket", vis, Art.Round, Art.A(Color.Lerp(coat, Color.black, 0.3f), 0.9f), new Vector2(-0.12f, 0.26f), new Vector2(0.14f, 0.09f), 23);
            Art.Quad("hem", vis, Art.Px, Art.A(Color.Lerp(coat, Color.black, 0.35f), 0.7f), new Vector2(0, 0.16f), new Vector2(0.48f, 0.035f), 23);

            if (!eli)
            {
                pony = Art.Quad("pony", vis, Art.Circle, hair, new Vector2(-0.27f, 0.76f), new Vector2(0.24f, 0.24f), 21).transform;
                Art.Quad("tie", vis, Art.Circle, Pal.MinaScarf, new Vector2(-0.2f, 0.78f), new Vector2(0.08f, 0.08f), 22);
                Art.Quad("hairBack", vis, Art.Circle, hair, new Vector2(-0.02f, 0.77f), new Vector2(0.48f, 0.48f), 22);
            }
            Art.Quad("head", vis, Art.Circle, skin, new Vector2(0.03f, 0.72f), new Vector2(0.44f, 0.44f), 23);
            if (!eli)
                Art.Quad("fringe", vis, Art.Round, hair, new Vector2(0.0f, 0.9f), new Vector2(0.44f, 0.16f), 24);
            else
            {
                Art.Quad("beanie", vis, Art.Round, coat, new Vector2(0.0f, 0.9f), new Vector2(0.48f, 0.2f), 24);
                Art.Quad("pom", vis, Art.Circle, scarf, new Vector2(-0.04f, 1.02f), new Vector2(0.13f, 0.13f), 24);
            }
            // eyes: white, a dark pupil and a catch-light, so they read at any zoom
            eyeL = Art.Quad("eye", vis, Art.Circle, new Color(1f, 0.98f, 0.96f), new Vector2(0.0f, 0.72f), new Vector2(0.1f, 0.12f), 25);
            eyeR = Art.Quad("eye", vis, Art.Circle, new Color(1f, 0.98f, 0.96f), new Vector2(0.15f, 0.72f), new Vector2(0.1f, 0.12f), 25);
            Color iris = eli ? new Color(0.12f, 0.22f, 0.38f) : new Color(0.22f, 0.12f, 0.08f);
            pupilL = Art.Quad("pupil", vis, Art.Circle, iris, new Vector2(0.01f, 0.71f), new Vector2(0.065f, 0.08f), 26);
            pupilR = Art.Quad("pupil", vis, Art.Circle, iris, new Vector2(0.16f, 0.71f), new Vector2(0.065f, 0.08f), 26);
            shineL = Art.Quad("shine", vis, Art.Circle, Color.white, new Vector2(0.025f, 0.735f), new Vector2(0.025f, 0.025f), 27);
            shineR = Art.Quad("shine", vis, Art.Circle, Color.white, new Vector2(0.175f, 0.735f), new Vector2(0.025f, 0.025f), 27);
            Art.Quad("brow", vis, Art.Px, Art.A(hair, 0.8f), new Vector2(0.0f, 0.81f), new Vector2(0.08f, 0.02f), 25);
            Art.Quad("brow", vis, Art.Px, Art.A(hair, 0.8f), new Vector2(0.15f, 0.81f), new Vector2(0.08f, 0.02f), 25);
            mouth = Art.Quad("mouth", vis, Art.Round, new Color(0.45f, 0.15f, 0.15f), new Vector2(0.08f, 0.615f), new Vector2(0.06f, 0.022f), 25);
            Art.Quad("blush", vis, Art.Circle, new Color(1f, 0.45f, 0.45f, 0.4f), new Vector2(0.2f, 0.65f), new Vector2(0.08f, 0.05f), 25);
            Art.Quad("blush", vis, Art.Circle, new Color(1f, 0.45f, 0.45f, 0.3f), new Vector2(-0.07f, 0.65f), new Vector2(0.07f, 0.045f), 25);
            Art.Quad("headShade", vis, Art.Shade, Art.A(Color.white, 0.18f), new Vector2(0.03f, 0.62f), new Vector2(0.42f, 0.22f), 24);

            scarfC = scarf;
            scarfParts.Add(Art.Quad("scarf", vis, Art.Px, scarf, new Vector2(0.02f, 0.55f), new Vector2(0.5f, 0.1f), 26));
            tail = new GameObject("tail").transform; tail.SetParent(vis, false); tail.localPosition = new Vector3(-0.2f, 0.55f, 0);
            scarfParts.Add(Art.Quad("tailPart", tail, Art.Px, scarf, new Vector2(-0.12f, 0), new Vector2(0.26f, 0.09f), 21));
            tail2 = new GameObject("tail2").transform; tail2.SetParent(tail, false); tail2.localPosition = new Vector3(-0.24f, 0, 0);
            scarfParts.Add(Art.Quad("tailEnd", tail2, Art.Px, scarf, new Vector2(-0.1f, 0), new Vector2(0.22f, 0.08f), 21));
            Art.Quad("fringe", tail2, Art.Px, Color.Lerp(scarf, Color.white, 0.3f), new Vector2(-0.22f, 0), new Vector2(0.04f, 0.1f), 21);
            Art.Quad("stripe", vis, Art.Px, Art.A(Color.Lerp(scarf, Color.black, 0.25f), 0.8f), new Vector2(0.02f, 0.55f), new Vector2(0.5f, 0.025f), 27);
            hand = Art.Quad("hand", vis, Art.Circle, skin, new Vector2(0.27f, 0.36f), new Vector2(0.14f, 0.14f), 27).transform;
            blinkT = Random.Range(1f, 4f);
        }

        Transform Leg(Color c, float x)
        {
            var h = new GameObject("leg").transform; h.SetParent(vis, false); h.localPosition = new Vector3(x, 0.24f, 0);
            Art.Quad("boot", h, Art.Round, c, new Vector2(0, -0.12f), new Vector2(0.15f, 0.26f), 21);
            return h;
        }

        public void Squash(float sx, float sy) => squash = new Vector2(sx, sy);
        public void Flash() => flash = 1f;
        // The other one just fell: startle, eyes wide.
        public void Flinch() { flinchT = 0.8f; squash = new Vector2(0.78f, 1.25f); }
        // Back after a fall: pop in.
        public void Spawn() { squash = new Vector2(0.45f, 1.6f); flash = 1f; handLocal = new Vector2(0.27f, 0.36f); }

        // The thread is tied to the hand, so it follows the reach.
        public Vector3 HandWorld =>
            transform.parent.TransformPoint(new Vector3(b.p.x + b.face * handLocal.x, b.p.y - Body.HH + handLocal.y, 0));

        public Vector3 CenterWorld => transform.parent.TransformPoint(new Vector3(b.p.x, b.p.y, 0));

        public void LateUpdate()
        {
            float dt = Time.deltaTime;
            transform.localPosition = new Vector3(b.p.x, b.p.y, 0);
            squash = Vector2.Lerp(squash, Vector2.one, dt * 12f);

            float bob = 0;
            if (b.grounded && Mathf.Abs(b.v.x) > 0.5f)
            {
                phase += Mathf.Abs(b.v.x) * dt * 2.4f;
                float s = Mathf.Sin(phase);
                legL.localRotation = Quaternion.Euler(0, 0, s * 32);
                legR.localRotation = Quaternion.Euler(0, 0, -s * 32);
                bob = Mathf.Abs(Mathf.Cos(phase)) * 0.05f;
            }
            else if (!b.grounded)
            {
                legL.localRotation = Quaternion.Euler(0, 0, 20);
                legR.localRotation = Quaternion.Euler(0, 0, -15);
            }
            else
            {
                legL.localRotation = Quaternion.Slerp(legL.localRotation, Quaternion.identity, dt * 10);
                legR.localRotation = Quaternion.Slerp(legR.localRotation, Quaternion.identity, dt * 10);
                bob = Mathf.Sin(Time.time * 2.2f) * 0.012f; // breathing
            }
            vis.localPosition = new Vector3(0, -Body.HH + bob, 0);
            vis.localScale = new Vector3(b.face * squash.x, squash.y, 1);

            float speed = Mathf.Abs(b.v.x);
            float ang = Mathf.Clamp(speed * 5f, 0, 45) + Mathf.Sin(Time.time * 11f) * (3 + speed) + (b.v.y < -1 ? 25 : 0);
            tail.localRotation = Quaternion.Euler(0, 0, -ang + 10);

            // --- acting ---------------------------------------------------------
            // Local "down" points at the seam in both worlds (Eli's world is flipped), so
            // looking and reaching toward the seam is the same code for both of them.
            float dx = 0; int side = b.face;
            bool partnerHere = partner != null && partner.gameObject.activeInHierarchy;
            if (partnerHere)
            {
                dx = partner.b.p.x - b.p.x;
                if (Mathf.Abs(dx) > 0.05f) side = dx > 0 ? 1 : -1;
                float height = Mathf.Clamp01((b.p.y - 1.5f) / 3f) * 0.7f;
                near = (1 - Mathf.Clamp01((Mathf.Abs(dx) - 0.6f) / 4f)) * (1 - height);
            }
            else near = Mathf.MoveTowards(near, 0, dt * 3);
            bool ahead = side == b.face;

            // hand: swings while running, reaches toward the other when close
            Vector2 rest = new Vector2(0.27f, 0.36f + Mathf.Sin(phase) * (b.grounded ? 0.04f : 0));
            Vector2 reach = new Vector2(ahead ? 0.36f : -0.3f, 0.04f);
            handLocal = Vector2.Lerp(handLocal, Vector2.Lerp(rest, reach, Mathf.SmoothStep(0, 1, near)), dt * 10f);
            hand.localPosition = handLocal;

            // eyes: glance toward the other one when near, wide open when startled
            flinchT = Mathf.MoveTowards(flinchT, 0, dt);
            Vector2 lookT = new Vector2((ahead ? 0.025f : -0.03f) * near, -0.04f * near);
            if (flinchT > 0) lookT = new Vector2(ahead ? 0.03f : -0.03f, -0.05f);
            look = Vector2.Lerp(look, lookT, dt * 8f);
            eyeL.transform.localPosition = new Vector3(0.0f + look.x * 0.4f, 0.72f + look.y * 0.4f, 0);
            eyeR.transform.localPosition = new Vector3(0.15f + look.x * 0.4f, 0.72f + look.y * 0.4f, 0);
            Vector2 pl = new Vector2(0.01f, 0.71f) + look * 1.2f, pr = new Vector2(0.16f, 0.71f) + look * 1.2f;
            pupilL.transform.localPosition = pl; pupilR.transform.localPosition = pr;
            shineL.transform.localPosition = pl + new Vector2(0.015f, 0.025f); shineR.transform.localPosition = pr + new Vector2(0.015f, 0.025f);
            if (flinchT > 0) vis.localPosition += new Vector3(Mathf.Sin(Time.time * 60f) * 0.02f * flinchT, 0, 0);

            blinkT -= dt;
            float eyeH = flinchT > 0 ? 0.15f : 0.12f, eyeW = flinchT > 0 ? 0.12f : 0.1f;
            bool shut = false;
            if (blinkT < 0 && flinchT <= 0) { eyeH = 0.018f; shut = true; if (blinkT < -0.12f) blinkT = Random.Range(2f, 5f); }
            Art.Size(eyeL, new Vector2(eyeW, eyeH)); Art.Size(eyeR, new Vector2(eyeW, eyeH));
            Vector2 ps = shut ? new Vector2(0.065f, 0.012f) : flinchT > 0 ? new Vector2(0.05f, 0.06f) : new Vector2(0.065f, 0.08f);
            Art.Size(pupilL, ps); Art.Size(pupilR, ps);
            shineL.enabled = shineR.enabled = !shut;

            // mouth: a smile when they're close, an "o" when startled
            Vector2 ms = flinchT > 0 ? new Vector2(0.05f, 0.055f) : Vector2.Lerp(new Vector2(0.06f, 0.022f), new Vector2(0.1f, 0.035f), near);
            Art.Size(mouth, ms);

            // scarf follows through, ponytail bounces, shadow stays on the ground
            tail2.localRotation = Quaternion.Euler(0, 0, -Mathf.Clamp(speed * 3f, 0, 30) + Mathf.Sin(Time.time * 13f + 1f) * (4 + speed * 1.5f));
            if (pony) pony.localPosition = new Vector3(-0.27f, 0.76f + Mathf.Abs(Mathf.Sin(phase)) * 0.04f - (b.v.y > 1 ? 0.04f : 0), 0);
            dashGlow = Mathf.MoveTowards(dashGlow, b.dashReady ? 1 : 0, dt * (b.dashReady ? 8f : 20f));
            Color sc = Color.Lerp(Color.Lerp(scarfC, new Color(0.45f, 0.45f, 0.5f), 0.7f), scarfC, dashGlow);
            foreach (var s in scarfParts) s.color = sc;
            shadow.color = new Color(0, 0, 0, b.grounded ? 0.45f : 0.12f);
            Art.Size(shadow, new Vector2(b.grounded ? 0.95f : 0.6f, b.grounded ? 0.22f : 0.14f));

            flash = Mathf.MoveTowards(flash, 0, dt * 2.5f);
            glow.color = Art.A(Color.Lerp(accent, Color.white, flash), (eli ? 0.35f : 0.25f) + flash * 0.6f);
            Art.Size(glow, Vector2.one * (2f + flash * 1.5f));
        }
    }
}
