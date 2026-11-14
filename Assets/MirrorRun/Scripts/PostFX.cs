using UnityEngine;

namespace MirrorRun
{
    // Cinematic look: HDR bloom, filmic tonemapping, warm/cold grading per world,
    // vignette, film grain and a touch of lens fringing.
    [RequireComponent(typeof(Camera))]
    public class PostFX : MonoBehaviour
    {
        // Threshold above 1: only real highlights (glows stacking in HDR) bloom, not the bright sky.
        public float threshold = 1.05f, knee = 0.35f, intensity = 0.7f, exposure = 0.98f;
        public float vignette = 0.55f, grain = 0.045f, aberration = 0.012f, saturation = 1.1f, contrast = 1.07f;
        public Color topTint = new Color(1.06f, 0.98f, 0.9f), botTint = new Color(0.88f, 0.97f, 1.08f);
        public Color lift = new Color(0.02f, 0.012f, 0.04f);
        public float blend;            // 0 = two worlds, 1 = one world (the ending)
        public float seamY = 0.5f;     // where the seam is on screen (0..1)

        Material mat;
        readonly RenderTexture[] mips = new RenderTexture[8];
        bool failed;

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (mat == null && !failed)
            {
                var sh = Resources.Load<Shader>("MR_Post");
                if (sh == null || !sh.isSupported) failed = true;
                else mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            }
            if (mat == null) { Graphics.Blit(src, dst); return; }

            mat.SetFloat("_Threshold", threshold);
            mat.SetFloat("_Knee", knee);
            mat.SetFloat("_Intensity", intensity);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Vignette", vignette);
            mat.SetFloat("_Grain", grain);
            mat.SetFloat("_Aberration", aberration);
            mat.SetFloat("_Saturation", saturation);
            mat.SetFloat("_Contrast", contrast);
            mat.SetFloat("_Seed", Random.value * 100f);
            mat.SetFloat("_SeamY", seamY);
            mat.SetFloat("_Blend", blend);
            mat.SetColor("_TopTint", topTint);
            mat.SetColor("_BotTint", botTint);
            mat.SetColor("_Lift", lift);

            // bloom: downsample chain, then add back up
            var fmt = src.format;
            int w = src.width / 2, h = src.height / 2;
            var cur = RenderTexture.GetTemporary(w, h, 0, fmt);
            Graphics.Blit(src, cur, mat, 0);
            mips[0] = cur;
            int n = 1;
            for (; n < mips.Length; n++)
            {
                w /= 2; h /= 2;
                if (h < 4) break;
                var next = RenderTexture.GetTemporary(w, h, 0, fmt);
                Graphics.Blit(cur, next, mat, 1);
                mips[n] = next; cur = next;
            }
            for (int i = n - 2; i >= 0; i--)
            {
                Graphics.Blit(cur, mips[i], mat, 2);
                RenderTexture.ReleaseTemporary(cur);
                mips[i + 1] = null;
                cur = mips[i];
            }
            mat.SetTexture("_BloomTex", cur);
            Graphics.Blit(src, dst, mat, 3);
            RenderTexture.ReleaseTemporary(cur);
            mips[0] = null;
        }

        void OnDestroy() { if (mat) Destroy(mat); }
    }
}
