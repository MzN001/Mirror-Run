using UnityEngine;

namespace MirrorRun
{
    // Procedural character: raincoat, scarf, hair, blinking eyes, squash & stretch, walk cycle.
    public class SiblingView : MonoBehaviour
    {
        public Body b;
        public bool eli;
        Transform vis, legL, legR, tail;
        SpriteRenderer glow, eyeL, eyeR;
        Vector2 squash = Vector2.one;
        float phase, flash, blinkT;
        public Color accent;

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

            legL = Leg(boots, -0.1f); legR = Leg(boots, 0.1f);
            Art.Quad("outBody", vis, Art.Round, outline, new Vector2(0, 0.38f), new Vector2(0.62f, 0.58f), 20);
            Art.Quad("outHead", vis, Art.Circle, outline, new Vector2(0, 0.74f), new Vector2(0.56f, 0.56f), 20);
            Art.Quad("coat", vis, Art.Round, coat, new Vector2(0, 0.38f), new Vector2(0.52f, 0.48f), 22);
            Art.Quad("buttons", vis, Art.Px, Art.A(Color.white, 0.5f), new Vector2(0.06f, 0.32f), new Vector2(0.05f, 0.05f), 23);

            if (!eli)
            {
                Art.Quad("pony", vis, Art.Circle, hair, new Vector2(-0.27f, 0.76f), new Vector2(0.24f, 0.24f), 21);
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
            eyeL = Art.Quad("eye", vis, Art.Px, new Color(0.1f, 0.06f, 0.08f), new Vector2(0.0f, 0.72f), new Vector2(0.055f, 0.1f), 25);
            eyeR = Art.Quad("eye", vis, Art.Px, new Color(0.1f, 0.06f, 0.08f), new Vector2(0.15f, 0.72f), new Vector2(0.055f, 0.1f), 25);
            Art.Quad("blush", vis, Art.Circle, new Color(1f, 0.45f, 0.45f, 0.35f), new Vector2(0.17f, 0.63f), new Vector2(0.09f, 0.06f), 25);

            Art.Quad("scarf", vis, Art.Px, scarf, new Vector2(0.02f, 0.55f), new Vector2(0.5f, 0.1f), 26);
            tail = new GameObject("tail").transform; tail.SetParent(vis, false); tail.localPosition = new Vector3(-0.2f, 0.55f, 0);
            Art.Quad("tailPart", tail, Art.Px, scarf, new Vector2(-0.15f, 0), new Vector2(0.32f, 0.09f), 21);
            Art.Quad("hand", vis, Art.Circle, skin, new Vector2(0.27f, 0.36f), new Vector2(0.14f, 0.14f), 27);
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

        public Vector3 HandWorld =>
            transform.parent.TransformPoint(new Vector3(b.p.x + b.face * 0.27f, b.p.y - Body.HH + 0.36f, 0));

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

            blinkT -= dt;
            float eyeH = 0.1f;
            if (blinkT < 0) { eyeH = 0.015f; if (blinkT < -0.12f) blinkT = Random.Range(2f, 5f); }
            Art.Size(eyeL, new Vector2(0.055f, eyeH)); Art.Size(eyeR, new Vector2(0.055f, eyeH));

            flash = Mathf.MoveTowards(flash, 0, dt * 2.5f);
            glow.color = Art.A(Color.Lerp(accent, Color.white, flash), (eli ? 0.35f : 0.25f) + flash * 0.6f);
            Art.Size(glow, Vector2.one * (2f + flash * 1.5f));
        }
    }
}
