using UnityEngine;

namespace MirrorRun
{
    // All audio is synthesised at startup.
    // Musical idea: Eli's theme is Mina's melody played BACKWARDS (a mirror in time),
    // lower and softer. Both loops always play in sync. A third "together" layer
    // fades in the closer the siblings are, and fully at the ending.
    public static class Synth
    {
        public const int SR = 44100;
        public static AudioClip JumpM, JumpE, Land, Lever, Lantern, Gate, Death, Pulse, Win, Rift, Shard, Crumble,
                                Thunder, Rain, Heart, Tick, MusicTop, MusicBot, MusicTog;
        public static AudioClip[] BlipM, BlipE;
        // Recorded sound effects (Kenney, CC0). Null if missing; callers fall back to the synth.
        public static AudioClip Coin, Gem, Hurt, Magic, Disappear, Bump, Throw, JumpHigh, Select;
        static System.Random R = new System.Random(11);
        static bool done;
        const float TAU = Mathf.PI * 2f;

        static float N() => (float)(R.NextDouble() * 2 - 1);
        static float Mtof(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);
        static float[] B(float s) => new float[Mathf.CeilToInt(s * SR)];

        static AudioClip Mk(string n, float[] d, float peak = 0.85f)
        {
            float m = 0;
            for (int i = 0; i < d.Length; i++) m = Mathf.Max(m, Mathf.Abs(d[i]));
            if (m > 0) for (int i = 0; i < d.Length; i++) d[i] *= peak / m;
            var c = AudioClip.Create(n, d.Length, 1, SR, false);
            c.SetData(d, 0);
            return c;
        }

        // kind: 0 pluck, 1 pad, 2 soft sine, 3 pure sine
        static void Tone(float[] d, float start, float dur, float f, float amp, float attack, float decay, int kind, bool wrap = false)
        {
            int s = (int)(start * SR), n = (int)(dur * SR), rel = (int)(0.06f * SR);
            for (int i = 0; i < n; i++)
            {
                int idx = s + i;
                if (idx >= d.Length) { if (wrap) idx %= d.Length; else break; }
                float t = i / (float)SR;
                float env = Mathf.Min(1f, t / attack) * Mathf.Exp(-t * decay) * Mathf.Clamp01((n - i) / (float)rel);
                float ph = TAU * f * t, w;
                switch (kind)
                {
                    case 0: w = Mathf.Sin(ph) + .35f * Mathf.Sin(2 * ph) * Mathf.Exp(-t * 6) + .12f * Mathf.Sin(3 * ph) * Mathf.Exp(-t * 9); break;
                    case 1: w = Mathf.Sin(ph) + .5f * Mathf.Sin(ph * 1.004f) + .22f * Mathf.Sin(ph * 2.003f); break;
                    case 2: w = Mathf.Sin(ph) + .08f * Mathf.Sin(ph * 3); break;
                    default: w = Mathf.Sin(ph); break;
                }
                d[idx] += w * amp * env;
            }
        }

        // A tiny vowel-like syllable: a few harmonics shaped like a voice, a soft attack and a quick fade.
        static float[] Babble(float f, float dur, float bright)
        {
            var d = B(dur + 0.02f);
            for (int i = 0; i < d.Length; i++)
            {
                float t = i / (float)SR;
                float vib = 1 + 0.012f * Mathf.Sin(TAU * 7f * t);
                float ph = TAU * f * vib * t;
                float w = Mathf.Sin(ph) + 0.55f * bright * Mathf.Sin(2 * ph) + 0.3f * bright * Mathf.Sin(3 * ph) + 0.12f * Mathf.Sin(5 * ph);
                float env = Mathf.Min(1, t / 0.006f) * Mathf.Exp(-t * 22f) * Mathf.Clamp01((d.Length - i) / (0.01f * SR));
                d[i] = w * env;
            }
            return d;
        }

        static void Sweep(float[] d, float start, float dur, float f0, float f1, float amp, float decay, bool harm = false)
        {
            int s = (int)(start * SR), n = (int)(dur * SR);
            float ph = 0;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)SR, k = i / (float)n;
                ph += TAU * Mathf.Lerp(f0, f1, k) / SR;
                float env = Mathf.Min(1, t / 0.004f) * Mathf.Exp(-t * decay) * (1 - k);
                float w = Mathf.Sin(ph);
                if (harm) w += .3f * Mathf.Sin(ph * 2) + .15f * Mathf.Sin(ph * 3);
                d[s + i] += w * amp * env;
            }
        }

        // lp: 0..1 one-pole lowpass coefficient (small = darker). hp: subtract low end.
        static void Noise(float[] d, float start, float dur, float amp, float attack, float decay, float lp, bool hp = false)
        {
            int s = (int)(start * SR), n = (int)(dur * SR);
            float y = 0, prev = 0;
            for (int i = 0; i < n && s + i < d.Length; i++)
            {
                float t = i / (float)SR;
                y += lp * (N() - y);
                float o = hp ? y - prev : y; prev = y;
                float env = Mathf.Min(1, t / attack) * Mathf.Exp(-t * decay) * Mathf.Clamp01((n - i) / (0.02f * SR));
                d[s + i] += o * amp * env;
            }
        }

        static void Echo(float[] d, float delay, float fb)
        {
            int D = (int)(delay * SR), n = d.Length;
            for (int i = 0; i < n; i++) d[i] += d[(i - D + n) % n] * fb;
        }

        public static void Init()
        {
            if (done && JumpM != null) return;   // clips can be destroyed between editor play sessions
            for (int i = 0; i < cache.Length; i++) cache[i] = null;
            CurrentTheme = -1;
            done = true;

            float[] d;
            d = B(0.25f); Sweep(d, 0, 0.22f, 520, 900, 1, 9, true); JumpM = Mk("jumpM", d, 0.5f);
            d = B(0.25f); Sweep(d, 0, 0.22f, 260, 450, 1, 9, true); JumpE = Mk("jumpE", d, 0.5f);
            d = B(0.2f); Noise(d, 0, 0.15f, 1, 0.002f, 30, 0.25f); Sweep(d, 0, 0.12f, 120, 60, 0.8f, 25); Land = Mk("land", d, 0.5f);
            d = B(0.8f); Tone(d, 0, 0.5f, 880, 1, 0.003f, 6, 0); Tone(d, 0.09f, 0.6f, 1320, 0.9f, 0.003f, 5, 0); Lever = Mk("lever", d, 0.6f);
            d = B(1.8f);
            float[] lan = { 1046.5f, 1318.5f, 1568f, 2093f, 2637f };
            for (int i = 0; i < lan.Length; i++) Tone(d, i * 0.06f, 1.6f, lan[i] * (1 + N() * 0.003f), 0.5f, 0.01f, 2.2f, 3);
            Lantern = Mk("lantern", d, 0.55f);
            d = B(0.7f); Noise(d, 0, 0.6f, 1, 0.05f, 5, 0.04f); Sweep(d, 0, 0.6f, 75, 55, 0.8f, 4); Gate = Mk("gate", d, 0.6f);
            d = B(0.9f); Noise(d, 0, 0.12f, 1, 0.001f, 25, 0.9f, true); Sweep(d, 0, 0.6f, 700, 110, 0.9f, 4, true); Tone(d, 0, 0.5f, 1760, 0.5f, 0.001f, 14, 0);
            Death = Mk("death", d, 0.7f);
            d = B(0.6f); Noise(d, 0, 0.5f, 0.6f, 0.15f, 6, 0.3f, true); Sweep(d, 0, 0.5f, 660, 990, 0.5f, 5); Pulse = Mk("pulse", d, 0.35f);
            d = B(2.2f);
            float[] win = { 72, 76, 79, 84, 88 };
            for (int i = 0; i < win.Length; i++) Tone(d, i * 0.09f, 1.9f, Mtof(win[i]), 0.6f, 0.003f, 1.8f, 0);
            Win = Mk("win", d, 0.65f);
            d = B(1.4f);
            { int n = (int)(0.9f * SR); for (int i = 0; i < n; i++) { float k = i / (float)n; d[i] += N() * k * k * 0.6f; } }
            Sweep(d, 0, 1.2f, 200, 900, 0.6f, 0.5f); Tone(d, 0.9f, 0.5f, 1568, 0.5f, 0.002f, 6, 0);
            Rift = Mk("rift", d, 0.6f);
            d = B(1.4f); Tone(d, 0, 1.3f, 1568, 1, 0.002f, 3, 0); Tone(d, 0.05f, 1.3f, 2349, 0.6f, 0.002f, 3.5f, 3); Shard = Mk("shard", d, 0.5f);
            d = B(0.5f);
            for (int k = 0; k < 14; k++) Noise(d, (float)R.NextDouble() * 0.4f, 0.04f, 1, 0.001f, 60, 0.5f, true);
            Crumble = Mk("crumble", d, 0.5f);
            d = B(4f);
            {
                float y = 0;
                for (int i = 0; i < d.Length; i++)
                {
                    float t = i / (float)SR;
                    y = y * 0.996f + N() * 0.06f;
                    float env = Mathf.Min(1, t / 0.06f) * Mathf.Exp(-t * 1.0f) * (1 + 0.6f * Mathf.Sin(t * 9 + Mathf.Sin(t * 3) * 2));
                    d[i] += y * env;
                }
                Noise(d, 0, 0.25f, 0.5f, 0.001f, 12, 0.8f, true);
            }
            Thunder = Mk("thunder", d, 0.9f);
            d = B(4f);
            Noise(d, 0, 4f, 0.5f, 0.001f, 0, 0.5f, true);
            Noise(d, 0, 4f, 0.25f, 0.001f, 0, 0.05f);
            for (int k = 0; k < 160; k++) Tone(d, (float)R.NextDouble() * 3.9f, 0.03f, 2000 + (float)R.NextDouble() * 3000, 0.08f, 0.001f, 150, 3);
            Rain = Mk("rain", d, 0.5f);
            d = B(0.6f); Sweep(d, 0, 0.18f, 72, 42, 1, 16); Sweep(d, 0.2f, 0.18f, 64, 38, 0.7f, 16); Heart = Mk("heart", d, 0.9f);
            d = B(0.08f); Tone(d, 0, 0.06f, 1800, 1, 0.001f, 60, 3); Tick = Mk("tick", d, 0.3f);

            Coin = Resources.Load<AudioClip>("Sfx/sfx_coin"); Gem = Resources.Load<AudioClip>("Sfx/sfx_gem");
            Hurt = Resources.Load<AudioClip>("Sfx/sfx_hurt"); Magic = Resources.Load<AudioClip>("Sfx/sfx_magic");
            Disappear = Resources.Load<AudioClip>("Sfx/sfx_disappear"); Bump = Resources.Load<AudioClip>("Sfx/sfx_bump");
            Throw = Resources.Load<AudioClip>("Sfx/sfx_throw"); JumpHigh = Resources.Load<AudioClip>("Sfx/sfx_jump-high");
            Select = Resources.Load<AudioClip>("Sfx/sfx_select");
            var kj = Resources.Load<AudioClip>("Sfx/sfx_jump"); if (kj != null) { JumpM = kj; JumpE = kj; }

            // Character "voice blips" (Celeste / Animal Crossing style babble): Mina bright, Eli softer and lower.
            BlipM = new AudioClip[5]; BlipE = new AudioClip[5];
            for (int v = 0; v < 5; v++)
            {
                BlipM[v] = Mk("blipM" + v, Babble(560f * Mathf.Pow(1.06f, v), 0.065f, 1.0f), 0.55f);
                BlipE[v] = Mk("blipE" + v, Babble(380f * Mathf.Pow(1.06f, v), 0.075f, 0.7f), 0.55f);
            }

            SetTheme(0);
        }

        // ---------------------------------------------------------------- music themes
        // Every chapter has its own song. In each one, Eli's track is Mina's melody reversed.
        class Theme
        {
            public string name; public float bpm; public int baseNote; public int[] mel; public int[][] ch; public int[] bass;
            public int arp;        // arpeggio notes per beat in Mina's track
            public int drums;      // 0 none, 1 soft (kick+hat), 2 driving (kick, snare, hats, pulse bass)
            public float melDecay = 2.2f;
        }

        static readonly int[] HomeMel = { 4, 7, 9, 7, 4, 2, 0, -99, 0, 2, 4, 9, 7, -99, 2, 4, 4, 7, 12, 9, 7, 4, 9, 7, 4, 2, 0, 2, 2, -99, -99, -99 };

        static readonly Theme[] Themes =
        {
            new Theme { name = "home", bpm = 80, baseNote = 72, mel = HomeMel,
                ch = new[] { new[] { 60, 64, 67 }, new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 59, 62 } },
                bass = new[] { 48, 45, 41, 43 }, arp = 2, drums = 0 },
            new Theme { name = "play", bpm = 100, baseNote = 67,
                mel = new[] { 0, 4, 7, 4, 9, 7, 4, 2, 0, 2, 4, 7, 9, -99, 7, -99, 12, 9, 7, 9, 7, 4, 2, 4, 0, 2, 4, 2, 0, -99, -99, -99 },
                ch = new[] { new[] { 55, 59, 62 }, new[] { 52, 55, 59 }, new[] { 52, 55, 60 }, new[] { 54, 57, 62 } },
                bass = new[] { 43, 40, 36, 38 }, arp = 2, drums = 1, melDecay = 3.5f },
            new Theme { name = "night", bpm = 88, baseNote = 69,
                mel = new[] { 0, 3, 5, 7, 10, 7, 5, 3, 5, 7, 3, 0, -99, 0, 3, 5, 7, 10, 12, 10, 7, 5, 3, 5, 3, 0, -2, 0, 0, -99, -99, -99 },
                ch = new[] { new[] { 57, 60, 64 }, new[] { 53, 57, 60 }, new[] { 55, 60, 64 }, new[] { 55, 59, 62 } },
                bass = new[] { 45, 41, 48, 43 }, arp = 4, drums = 0, melDecay = 1.8f },
            new Theme { name = "storm", bpm = 124, baseNote = 62,
                mel = new[] { 0, -99, 3, 5, 7, -99, 5, 3, 0, -99, -2, 0, 3, -99, -99, -99, 7, -99, 10, 7, 5, -99, 3, 5, 7, -99, 5, 3, 2, -99, -99, -99 },
                ch = new[] { new[] { 50, 53, 57 }, new[] { 50, 53, 58 }, new[] { 53, 57, 60 }, new[] { 52, 55, 60 } },
                bass = new[] { 38, 34, 41, 36 }, arp = 2, drums = 2, melDecay = 1.2f },
            new Theme { name = "final", bpm = 66, baseNote = 65, mel = HomeMel,
                ch = new[] { new[] { 53, 57, 60 }, new[] { 50, 53, 57 }, new[] { 50, 53, 58 }, new[] { 52, 55, 60 } },
                bass = new[] { 41, 38, 34, 36 }, arp = 1, drums = 0, melDecay = 1.2f },
        };

        static readonly AudioClip[][] cache = new AudioClip[Themes.Length][];
        public static int CurrentTheme = -1;

        // Level index -> theme index.
        public static int ThemeForLevel(int li) => li <= 1 ? 0 : li <= 3 ? 1 : li <= 5 ? 2 : li == 6 ? 3 : 4;

        public static void SetTheme(int i)
        {
            if (cache[i] == null)
            {
                var th = Themes[i];
                cache[i] = new[] { Mk(th.name + "Top", BuildTop(th), 0.8f), Mk(th.name + "Bot", BuildBot(th), 0.8f), Mk(th.name + "Tog", BuildTog(th), 0.8f) };
            }
            MusicTop = cache[i][0]; MusicBot = cache[i][1]; MusicTog = cache[i][2];
            CurrentTheme = i;
        }

        static void Drums(float[] d, Theme th, float beat, bool soft)
        {
            for (int b = 0; b < 32; b++)
            {
                float t = b * beat;
                if (th.drums == 2 || b % 2 == 0) Sweep(d, t, 0.25f, 130, 45, soft ? 0.35f : 0.8f, 16);
                if (th.drums == 2 && b % 2 == 1) { Noise(d, t, 0.18f, 0.35f, 0.001f, 22, 0.7f, true); Sweep(d, t, 0.1f, 220, 160, 0.25f, 30); }
                Noise(d, t + beat * 0.5f, 0.05f, soft ? 0.08f : 0.14f, 0.001f, 70, 0.95f, true);
                if (th.drums == 2) Noise(d, t + beat * 0.25f, 0.03f, 0.06f, 0.001f, 90, 0.95f, true);
            }
        }

        static float[] BuildTop(Theme th)
        {
            float beat = 60f / th.bpm, bar = beat * 4;
            var d = B(32 * beat);
            for (int i = 0; i < 32; i++)
                if (th.mel[i] > -50) Tone(d, i * beat, beat * 2.1f, Mtof(th.baseNote + th.mel[i]), 0.5f, 0.005f, th.melDecay, 0, true);
            for (int b = 0; b < 8; b++)
            {
                var c = th.ch[b % 4];
                foreach (var nn in c) Tone(d, b * bar, bar * 1.1f, Mtof(nn), 0.11f, 0.35f, 0.4f, 1, true);
                if (th.drums == 2)
                    for (int k = 0; k < 8; k++) Tone(d, b * bar + k * beat * 0.5f, beat * 0.45f, Mtof(th.bass[b % 4] - 12), 0.3f, 0.005f, 6, 2, true);
                else
                    Tone(d, b * bar, bar * 0.95f, Mtof(th.bass[b % 4] - 12), 0.28f, 0.02f, 0.9f, 2, true);
                int n = 4 * th.arp;
                for (int j = 0; j < n; j++) Tone(d, b * bar + j * (beat / th.arp), 0.5f, Mtof(c[j % 3] + 12 + (j % 6 >= 3 ? 12 : 0)), 0.05f, 0.003f, 6, 0, true);
            }
            if (th.drums > 0) Drums(d, th, beat, th.drums == 1);
            return d;
        }

        static float[] BuildBot(Theme th)
        {
            float beat = 60f / th.bpm, bar = beat * 4;
            var d = B(32 * beat);
            for (int i = 0; i < 32; i++)
            {
                int m = th.mel[31 - i];
                if (m > -50) Tone(d, i * beat, beat * 2.9f, Mtof(th.baseNote - 12 + m), 0.45f, 0.03f, 1.1f, 2, true);
            }
            for (int b = 0; b < 8; b++)
            {
                var c = th.ch[3 - b % 4];
                foreach (var nn in c) Tone(d, b * bar, bar * 1.1f, Mtof(nn - 12), 0.12f, 0.8f, 0.3f, 1, true);
                Tone(d, b * bar, bar, Mtof(th.bass[3 - b % 4] - 12), 0.3f, 0.05f, 0.6f, 2, true);
            }
            if (th.drums == 2) for (int b = 0; b < 32; b += 2) Sweep(d, b * beat, 0.4f, 80, 40, 0.5f, 8);
            Echo(d, beat * 0.75f, 0.35f);
            return d;
        }

        static float[] BuildTog(Theme th)
        {
            float beat = 60f / th.bpm, bar = beat * 4;
            var d = B(32 * beat);
            for (int b = 0; b < 8; b++)
                foreach (var nn in th.ch[b % 4]) Tone(d, b * bar, bar * 1.15f, Mtof(nn + 12), 0.10f, 1.0f, 0.2f, 1, true);
            for (int i = 0; i < 32; i++)
            {
                int m = th.mel[31 - i];
                if (m > -50) Tone(d, i * beat + beat * 0.5f, beat * 1.6f, Mtof(th.baseNote + 12 + m), 0.12f, 0.01f, 2.5f, 3, true);
            }
            Echo(d, beat * 0.5f, 0.3f);
            return d;
        }
    }
}
