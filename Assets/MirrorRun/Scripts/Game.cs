using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MirrorRun
{
    public partial class Game : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<Game>() == null) new GameObject("MirrorRun").AddComponent<Game>();
        }

        enum St { Intro, Title, Play, Dead, Win, Interlude, Ending, Results }
        St st;
        bool paused;

        Camera cam; float baseSize; Vector3 camBase;
        // Camera frames both siblings: wide when they are apart, close when they are together.
        Vector2 camPos; float camSize = 9.7f;
        const float CamMinSize = 5.6f;
        float surveyT; // establishing shot: show the whole level for a moment before following
        // The near-touch moment at the seam
        bool touching; float touchCool; SpriteRenderer touchGlow;
        float dustM, dustE, afterT;
        // the storm chase: two walls of storm closing in from the outer edges
        SpriteRenderer stormTop, stormBot, stormEdgeTop, stormEdgeBot;
        AudioLowPassFilter musicLP;
        PostFX post;
        int li; LevelDef L; Sim sim; Transform root;
        WorldView topV, botV; SiblingView minaV, eliV; ThreadView thread;
        Fx fx;
        SpriteRenderer seamLine, seamGlow, vignette;
        LineRenderer bolt; float boltA;

        AudioSource mTop, mBot, mTog, rain; readonly List<AudioSource> pool = new List<AudioSource>(); int poolI;
        float heartT, togVol, rainTarget;

        float runTime, finalTime, bestTime; int deaths, levelDeaths; bool timing;
        readonly HashSet<int> shardsGot = new HashSet<int>();
        int totalShards;

        float shake, flash; Color flashCol = Color.white;
        float fade = 1f, split = 0f, titleA, bannerT = 99, hintA;
        string bannerText = "";
        float acc; bool jumpLatch, dashLatch;
        int LW => L != null ? L.Width : 32;
        int LH => L != null ? L.Height : 9;
        float stormT = 3f;

        string[] interLines; float interT; int interIdx;
        float endA1, endA2, endA3, resultsA;
        float endCard, endWalk, endHands, creditsA, bars, endE1, endE4;
        int endHug = -1; Texture2D[] hugTex;
        GUIStyle sSerif, sSerifBig;
        Texture2D[] minaWalk, eliWalk; Texture2D minaIdle, eliIdle;

        GUIStyle sBig, sMid, sSmall, sHud;
        Texture2D white;

        // dialogue
        AudioSource voiceM, voiceE;
        Line subLine; float subA, subTarget; int subChars = 999;
        Coroutine sayCo; bool speaking; float lastCall = -99; int callAlt;
        readonly Dictionary<string, AudioClip> voiceCache = new Dictionary<string, AudioClip>();

        // prologue
        bool prologue; float proA, proTug, proFlash, proT, proLook;

        // ------------------------------------------------------------------ setup
        void Start()
        {
            Application.targetFrameRate = 120;
            Art.Init();
            Synth.Init();
            white = Texture2D.whiteTexture;

            cam = Camera.main;
            if (cam == null) { var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera"; cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>(); }
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
            cam.transform.position = camBase = new Vector3(0, 0, -10);
            cam.transform.rotation = Quaternion.identity;
            if (FindAnyObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

            vignette = Art.Quad("vignette", cam.transform, Art.Vignette, Color.white, Vector2.zero, Vector2.one, 90);
            vignette.transform.localPosition = new Vector3(0, 0, 5);

            // HDR + cinematic post-processing. The old sprite vignette stays as a fallback.
            cam.allowHDR = true; cam.allowMSAA = false;
            post = cam.GetComponent<PostFX>();
            if (post == null) post = cam.gameObject.AddComponent<PostFX>();
            vignette.enabled = !SystemInfo.supportsImageEffects;

            seamGlow = Art.Quad("seamGlow", transform, Art.Glow, new Color(0.9f, 0.8f, 1f, 0.3f), Vector2.zero, new Vector2(46, 0.9f), 15, true);
            seamLine = Art.Quad("seam", transform, Art.Px, new Color(1f, 0.95f, 1f, 0.6f), Vector2.zero, new Vector2(46, 0.05f), 16, true);

            var bgo = new GameObject("Bolt"); bgo.transform.SetParent(transform, false);
            bolt = bgo.AddComponent<LineRenderer>(); bolt.sharedMaterial = Art.AddMat; bolt.sortingOrder = 40;
            bolt.positionCount = 0; bolt.widthMultiplier = 0.16f; bolt.useWorldSpace = true;

            fx = new Fx(transform);
            thread = ThreadView.Create(transform);

            touchGlow = Art.Quad("touchGlow", transform, Art.Glow, new Color(1, 1, 1, 0), Vector2.zero, new Vector2(4f, 2.2f), 32, true);

            // Music lives on its own object so it can be muffled when the siblings are apart.
            var mgo = new GameObject("Music"); mgo.transform.SetParent(transform, false);
            mTop = Src(Synth.MusicTop, true, mgo); mBot = Src(Synth.MusicBot, true, mgo); mTog = Src(Synth.MusicTog, true, mgo);
#if !UNITY_WEBGL
            musicLP = mgo.AddComponent<AudioLowPassFilter>(); musicLP.cutoffFrequency = 22000;
#endif
            rain = Src(Synth.Rain, true);
            for (int i = 0; i < 14; i++) pool.Add(Src(null, false));

            // Voices: Mina dry and close; Eli far away, with a cold reverb.
            voiceM = gameObject.AddComponent<AudioSource>(); voiceM.playOnAwake = false;
            var eg = new GameObject("EliVoice"); eg.transform.SetParent(transform, false);
            voiceE = eg.AddComponent<AudioSource>(); voiceE.playOnAwake = false;
#if !UNITY_WEBGL
            var rev = eg.AddComponent<AudioReverbFilter>(); rev.reverbPreset = AudioReverbPreset.Hallway;
#endif

            foreach (var lv in Levels.All) totalShards += new Sim(lv).top.shardCount + new Sim(lv).bot.shardCount;
            bestTime = PlayerPrefs.GetFloat("mr_best", 0);

            if (VideoRequested) StartCoroutine(VideoSeq());
            else if (CineRequested) StartCoroutine(CineTour());
            else if (TourRequested) StartCoroutine(TourSeq());
            else StartCoroutine(PrologueSeq());
        }

        // ------------------------------------------------------------------ dialogue
        AudioClip Voice(string id)
        {
            if (!voiceCache.TryGetValue(id, out var c)) { c = Resources.Load<AudioClip>("Voice/" + id); voiceCache[id] = c; }
            return c;
        }

        void Say(string scene, float delay = 0f)
        {
            if (!Story.Scenes.ContainsKey(scene)) return;
            if (sayCo != null) StopCoroutine(sayCo);
            voiceM.Stop(); voiceE.Stop();
            sayCo = StartCoroutine(SayRoutine(Story.Scenes[scene], delay));
        }

        IEnumerator SayAndWait(string scene)
        {
            Say(scene);
            yield return null;
            while (speaking) yield return null;
        }

        IEnumerator SayRoutine(Line[] lines, float delay)
        {
            speaking = true;
            if (delay > 0) yield return Wait(delay);
            foreach (var l in lines)
            {
                subLine = l; subTarget = 1; subChars = 0;
                var clip = Voice(l.id);
                if (clip != null)
                {
                    // a recorded line (drop WAVs named after the line id into Resources/Voice)
                    subChars = l.text.Length;
                    (l.eli ? voiceE : voiceM).PlayOneShot(clip, 1f);
                    yield return Wait(clip.length + 0.15f);
                }
                else
                {
                    // voice blips: the text types out with a little babble per syllable
                    var src = l.eli ? voiceE : voiceM;
                    AudioClip[] blips = null; // the beep voices are gone: lines type out silently until recorded voices exist
                    bool question = l.text.TrimEnd().EndsWith("?"), shout = l.text.Contains("!");
                    for (int i = 0; i < l.text.Length; i++)
                    {
                        char ch = l.text[i];
                        subChars = i + 1;
                        if (char.IsLetter(ch) && i % 2 == 0 && blips != null)
                        {
                            float k = i / (float)Mathf.Max(1, l.text.Length);
                            float pitch = 0.92f + 0.16f * Mathf.PerlinNoise(i * 0.37f, l.id.Length) + (question && k > 0.7f ? (k - 0.7f) * 0.9f : 0);
                            src.pitch = pitch;
                            src.PlayOneShot(blips[(ch * 7 + i) % blips.Length], shout ? 0.75f : 0.55f);
                        }
                        float w = ch == '.' || ch == '!' || ch == '?' ? 0.16f : ch == ',' ? 0.1f : ch == ' ' ? 0.02f : 0.032f;
                        yield return Wait(w);
                    }
                    src.pitch = 1f;
                    subChars = l.text.Length;
                    yield return Wait(0.7f + l.text.Length * 0.012f);
                }
                subTarget = 0;
                yield return Wait(l.pause);
            }
            speaking = false;
            sayCo = null;
        }

        void CallOut(bool eliFell)
        {
            if (Time.time - lastCall < 7f) return;
            lastCall = Time.time; callAlt++;
            Say(eliFell ? (callAlt % 2 == 0 ? "eli_fell" : "eli_fell2") : (callAlt % 2 == 0 ? "mina_fell" : "mina_fell2"), 0.15f);
        }

        // ------------------------------------------------------------------ prologue
        // How they were separated: a storm, a window, and two kids pulling opposite ways.
        // ------------------------------------------------------------------ cold open
        // In-engine: their house at night, lightning in the window. Eli pulls toward the storm,
        // Mina holds on, the floor cracks, and Eli falls through into the mirror world.
        bool cine, camOverride; Vector2 camOvPos; float camOvSize = 4f;
        float titleSlam, bloomBoost;
        LineRenderer crackLR;

        IEnumerator PrologueSeq()
        {
            st = St.Intro; cine = true; prologue = false;
            FitCamera();
            LoadLevel(0, Levels.Prologue);
            eliV.transform.SetParent(topV.transform, false);   // tonight, they are in the same world
            float half = LW / 2f;
            sim.mina.p = new Vector2(9.0f, 1.45f); sim.eli.p = new Vector2(8.0f, 1.45f);
            sim.mina.face = -1; sim.eli.face = -1;
            sim.mina.grounded = sim.eli.grounded = true;
            thread.alphaMul = 0;
            split = 1; fade = 1; titleA = 0;
            camOverride = true; camOvPos = new Vector2(7.6f - half, 3.0f); camOvSize = 3.6f;
            camPos = camOvPos; camSize = camOvSize; cam.orthographicSize = camSize;
            rain.volume = 0; rain.Stop();   // no rain hiss in the opening: just the room, the thunder and their voices
            bool skip = false;

            IEnumerator Beat(string scene, System.Action<float> act)
            {
                Say(scene);
                yield return null;
                for (float t = 0; speaking && !skip; t += Time.deltaTime)
                {
                    act?.Invoke(t);
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) skip = true;
                    yield return null;
                }
            }
            IEnumerator Lightning(float power)
            {
                flash = 0.5f * power; flashCol = new Color(0.85f, 0.9f, 1f);
                Bolt(new Vector3(4f - half + Random.Range(-0.4f, 0.4f), 3.75f), new Vector3(4f - half + Random.Range(-0.5f, 0.5f), 2.3f), 0.35f, false);
                yield return Wait(Random.Range(0.12f, 0.3f));
                Sfx(Synth.Thunder, 0.5f * power, Random.Range(0.85f, 1.05f));
            }

            for (float t = 0; t < 1.6f && !skip; t += Time.deltaTime)
            {
                fade = 1 - t / 1.6f;
                camOvSize = Mathf.Lerp(3.6f, 3.3f, t / 1.6f);
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) skip = true;
                yield return null;
            }
            fade = 0;
            if (!skip) yield return Beat("pro1", t => camOvSize = Mathf.Lerp(3.3f, 3.0f, t / 4f));
            if (!skip) yield return Lightning(0.8f);
            // Eli lets go a little and steps toward the window
            if (!skip) yield return Beat("pro2", t =>
            {
                float k = Mathf.SmoothStep(0, 1, t / 1.2f);
                sim.eli.p.x = Mathf.Lerp(8.0f, 6.6f, k); sim.eli.v.x = k < 1 ? -3f : 0;
                sim.mina.p.x = Mathf.Lerp(9.0f, 8.2f, k); sim.mina.v.x = k < 1 ? -2f : 0;
                camOvPos.x = Mathf.Lerp(7.6f, 6.9f, k) - half;
            });
            sim.eli.v.x = sim.mina.v.x = 0;
            if (!skip) yield return Lightning(1f);
            // PULL BACK (save from danger): one two-person animation. Eli leans toward the window,
            // Mina runs in, grabs his cloak and pulls him home. The single sprites hide while it plays.
            var duoFrames = new Sprite[8];
            for (int i = 0; i < 8; i++)
            {
                var tex = Resources.Load<Texture2D>("Sprites/Duo/pb" + i);
                if (tex != null) duoFrames[i] = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 128.7f);
            }
            var duoGo = new GameObject("PullBack"); duoGo.transform.SetParent(topV.transform, false);
            var duo = duoGo.AddComponent<SpriteRenderer>(); duo.sharedMaterial = Art.SpriteMat; duo.sortingOrder = 24;
            const float duoX = 7.0f, duoY = 1.0f;
            void ShowDuo(int f, float dx = 0)
            {
                duo.sprite = duoFrames[Mathf.Clamp(f, 0, 7)];
                duoGo.transform.localPosition = new Vector3(duoX + dx, duoY, 0);
            }
            bool duoOn = duoFrames[0] != null;
            if (duoOn) { minaV.SetHidden(true); eliV.SetHidden(true); ShowDuo(0); }
            else duoGo.SetActive(false);

            // "Eli, get away from the window! Come back!": approach, grab his cloak, start pulling
            if (!skip) yield return Beat("pro3", t =>
            {
                if (!duoOn) return;
                ShowDuo(t < 0.35f ? 0 : t < 0.8f ? 1 : 2, Mathf.Lerp(0.25f, 0f, Mathf.SmoothStep(0, 1, t / 0.4f)));
                if (t > 0.35f && t < 0.4f) minaV.Squash(0.9f, 1.1f);
            });
            // "Let go! I just want to see!": the tug of war, Pull A, B, C
            if (!skip) yield return Beat("pro4", t =>
            {
                if (!duoOn) return;
                int f = 3 + (int)(t * 6f) % 3;
                ShowDuo(f, Mathf.Sin(t * 12f) * 0.05f);
                shake = Mathf.Max(shake, 0.06f);
            });
            // "I'm not letting go!": she digs in and pulls harder
            if (!skip) yield return Beat("pro5", t =>
            {
                if (!duoOn) return;
                ShowDuo(4 + (int)(t * 9f) % 2, 0.06f + Mathf.Sin(t * 20f) * 0.04f);
                shake = Mathf.Max(shake, 0.12f); camOvSize = Mathf.Lerp(3.0f, 2.6f, t / 1.2f);
            });
            // the strike tears them apart: back to the two single sprites, where the duo left them
            Destroy(duoGo);
            sim.eli.p.x = 6.6f; sim.mina.p.x = 7.7f; sim.eli.face = -1; sim.mina.face = -1;
            minaV.SetHidden(false); eliV.SetHidden(false);

            if (!skip)
            {
                // THE STRIKE: slow motion, white-out, the floor cracks, Eli falls through the mirror
                Time.timeScale = 0.25f;
                flash = 1f; flashCol = Color.white; shake = 0.9f; bloomBoost = 2.5f;
                if (post) post.aberration = 0.12f;
                Sfx(Synth.Thunder, 1f, 0.7f); Sfx(Synth.Rift, 0.9f, 0.6f); Sfx(Synth.Death, 0.6f, 0.5f);
                Bolt(new Vector3(4f - half, 3.75f), new Vector3(sim.eli.p.x - half, 1.2f), 0.6f, false);
                var cgo = new GameObject("Crack"); cgo.transform.SetParent(root, false);
                crackLR = cgo.AddComponent<LineRenderer>();
                crackLR.sharedMaterial = Art.AddMat; crackLR.sortingOrder = 41; crackLR.useWorldSpace = true; crackLR.widthMultiplier = 0.09f;
                crackLR.startColor = crackLR.endColor = new Color(0.95f, 0.85f, 1f, 1f);
                float cx = sim.eli.p.x - half;
                float fall = 0;
                for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
                {
                    // the crack races out along the floor in both directions
                    float reach = Mathf.Min(1, t / 0.5f) * 14f;
                    int n = 24; crackLR.positionCount = n;
                    var rnd = new System.Random(7);
                    for (int i = 0; i < n; i++)
                    {
                        float u = i / (n - 1f) * 2 - 1;
                        crackLR.SetPosition(i, new Vector3(cx + u * reach, 1.0f + (float)(rnd.NextDouble() - 0.5) * 0.25f, 0));
                    }
                    if (t > 0.35f && fall == 0)
                    {
                        fall = 0.0001f;
                        fx.Burst(new Vector3(cx, 1f), Color.white, 50, 6f, 0.15f);
                        for (int i = 0; i < 10; i++) fx.Debris(new Vector3(cx + Random.Range(-1.5f, 1.5f), 1f), Pal.MinaTile, false);
                        sim.eli.grounded = false;
                    }
                    if (fall > 0)
                    {
                        // fall through the floor, then out the other side, upside down
                        fall += Time.unscaledDeltaTime;
                        float k = Mathf.Clamp01(fall / 0.9f);
                        if (k < 0.5f) sim.eli.p.y = Mathf.Lerp(1.45f, -0.2f, k * 2);
                        else
                        {
                            if (eliV.transform.parent != botV.transform)
                            {
                                eliV.transform.SetParent(botV.transform, false);
                                sim.eli.face = -1;
                                thread.alphaMul = 1; thread.SendPulse(false, Color.white); thread.SendPulse(true, Color.white);
                                fx.Ring(new Vector3(cx, 0), Pal.Rift);
                            }
                            sim.eli.p.y = Mathf.Lerp(-0.2f, 1.45f, (k - 0.5f) * 2);
                        }
                    }
                    flash = Mathf.Max(flash, 0.15f);
                    yield return null;
                }
                sim.eli.grounded = true; eliV.Squash(1.4f, 0.7f); minaV.Flinch();
                Time.timeScale = 1f;
                // pull out: two worlds
                for (float t = 0; t < 1.4f; t += Time.deltaTime)
                {
                    float k = Mathf.SmoothStep(0, 1, t / 1.4f);
                    camOvSize = Mathf.Lerp(2.6f, 7.5f, k);
                    float hw = camOvSize * cam.aspect, mid = Mathf.Clamp((sim.mina.p.x + sim.eli.p.x) / 2f, hw, Mathf.Max(hw, LW - hw));   // never show past the edge of the house
                    camOvPos = Vector2.Lerp(camOvPos, new Vector2(mid - half, 0), k);
                    crackLR.startColor = crackLR.endColor = new Color(0.95f, 0.85f, 1f, 1 - k);
                    yield return null;
                }
                yield return SayAndWait("intro");
            }
            if (sayCo != null) StopCoroutine(sayCo);
            speaking = false; subTarget = 0;
            Time.timeScale = 1f;
            yield return TitleDrop();
        }

        // The title slams in over the first level.
        IEnumerator TitleDrop()
        {
            flash = 1f; flashCol = Color.white;
            camOverride = false; cine = false;
            deaths = 0; levelDeaths = 0; runTime = 0; timing = false; shardsGot.Clear();
            endA1 = endA2 = endA3 = resultsA = 0; endCard = endWalk = endHands = creditsA = endE1 = endE4 = 0; endHug = -1; interIdx = 0;
            LoadLevel(0);
            FitCamera(); camSize = baseSize; camPos = Vector2.zero; cam.orthographicSize = camSize;
            split = 1; fade = 0;
            StartMusic();
            st = St.Title;
            titleA = 1; titleSlam = 1;
            shake = 0.7f; bloomBoost = 1.6f;
            if (post) post.aberration = 0.08f;
            Sfx(Synth.Thunder, 0.9f, 0.6f); Sfx(Synth.Win, 0.8f, 0.5f); Sfx(Synth.Rift, 0.7f, 0.8f);
            fx.Ring(Vector3.zero, Color.white); fx.Burst(Vector3.zero, Color.white, 40, 9f, 0.18f);
            minaV.Squash(1.3f, 0.75f); eliV.Squash(1.3f, 0.75f);
            rainTarget = 0.12f;
            yield break;
        }

        IEnumerator OldPrologueSeq()
        {
            prologue = true; st = St.Intro;
            FitCamera(); cam.orthographicSize = camSize = baseSize; camPos = Vector2.zero;
            LoadLevel(0);
            split = 0; fade = 0; proA = 0; proTug = 0; proLook = 0;
            rain.volume = 0; rain.Play();
            bool skip = false;
            IEnumerator Beat(string scene, float tug, float look)
            {
                Say(scene);
                yield return null;
                float t0 = proTug, l0 = proLook;
                for (float t = 0; speaking && !skip; t += Time.deltaTime)
                {
                    proTug = Mathf.Lerp(t0, tug, Mathf.SmoothStep(0, 1, t / 0.8f));
                    proLook = Mathf.Lerp(l0, look, Mathf.SmoothStep(0, 1, t / 0.5f));
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Escape)) skip = true;
                    yield return null;
                }
            }
            for (float t = 0; t < 1.2f; t += Time.deltaTime) { proA = t / 1.2f; rain.volume = t * 0.4f; yield return null; }
            yield return Beat("pro1", 0f, 0f);
            if (!skip) { proFlash = 0.6f; Sfx(Synth.Thunder, 0.35f, 1.2f); yield return Wait(0.6f); }
            if (!skip) yield return Beat("pro2", 0.35f, 1f);
            if (!skip) yield return Beat("pro3", 0.65f, 0f);
            if (!skip) yield return Beat("pro4", 0.9f, 1f);
            if (!skip) yield return Beat("pro5", 1.0f, 0f);
            if (sayCo != null) StopCoroutine(sayCo);
            speaking = false; subTarget = 0;
            prologue = false; proA = 0;
            yield return IntroSeq(true);
        }

        AudioSource Src(AudioClip c, bool loop, GameObject host = null)
        {
            var s = (host ? host : gameObject).AddComponent<AudioSource>();
            s.clip = c; s.loop = loop; s.playOnAwake = false; s.volume = 0;
            return s;
        }

        void Sfx(AudioClip c, float vol = 1f, float pitch = 1f)
        {
            if (c == null) return;
            var s = pool[poolI]; poolI = (poolI + 1) % pool.Count;
            s.pitch = pitch; s.PlayOneShot(c, vol); s.volume = 1;
        }

        void StartMusic()
        {
            double t = AudioSettings.dspTime + 0.1;
            foreach (var s in new[] { mTop, mBot, mTog }) { s.volume = 0; s.PlayScheduled(t); }
        }

        void FitCamera()
        {
            float aspect = Mathf.Max(0.5f, (float)Screen.width / Mathf.Max(1, Screen.height));
            baseSize = Mathf.Clamp(Mathf.Max((LW / 2f + 0.6f) / aspect, LH + 0.6f), 9.7f, 12.6f);
        }

        // ------------------------------------------------------------------ levels
        void LoadLevel(int i, LevelDef def = null)
        {
            li = i; L = def ?? Levels.All[i];
            Art.Init();
            if (root) { root.gameObject.SetActive(false); Destroy(root.gameObject); }
            thread.ClearPulses();
            root = new GameObject("Level " + (i + 1)).transform;
            sim = new Sim(L);
            if (shardsGot.Contains(i)) sim.ConsumeShards();
            topV = WorldView.Create(root, sim.top, false, L, 1000 + i * 7);
            botV = WorldView.Create(root, sim.bot, true, L, 1000 + i * 7);
            minaV = SiblingView.Create(topV.transform, sim.mina, false);
            eliV = SiblingView.Create(botV.transform, sim.eli, true);
            thread.Bind(minaV, eliV);
            minaV.partner = eliV; eliV.partner = minaV;
            stormTop = stormBot = stormEdgeTop = stormEdgeBot = null;
            if (sim.Chasing)
            {
                Color wall = new Color(0.05f, 0.03f, 0.1f, 0.96f);
                stormTop = Art.Quad("stormWall", topV.transform, Art.Px, wall, Vector2.zero, new Vector2(80, 40), 45);
                stormBot = Art.Quad("stormWall", botV.transform, Art.Px, wall, Vector2.zero, new Vector2(80, 40), 45);
                stormEdgeTop = Art.Quad("stormEdge", topV.transform, Art.Glow, new Color(0.75f, 0.6f, 1f, 0.9f), Vector2.zero, new Vector2(3.5f, 40), 46, true);
                stormEdgeBot = Art.Quad("stormEdge", botV.transform, Art.Glow, new Color(0.6f, 0.8f, 1f, 0.9f), Vector2.zero, new Vector2(3.5f, 40), 46, true);
            }
            thread.alphaMul = 1; thread.whiten = 0; thread.extraWidth = 0; thread.touch = 0;
            SpawnExtras();
            touching = false;
            acc = 0; jumpLatch = false; dashLatch = false;
            rainTarget = L.storm ? 0.45f : 0f;

            int th = Synth.ThemeForLevel(i);
            if (th != Synth.CurrentTheme)
            {
                foreach (var s in new[] { mTop, mBot, mTog }) s.Stop();
                Synth.SetTheme(th);
                mTop.clip = Synth.MusicTop; mBot.clip = Synth.MusicBot; mTog.clip = Synth.MusicTog;
                if (st != St.Intro) StartMusic();
            }
        }

        // Photo mode: poses a level for store-page screenshots (used by editor tooling).
        public void PosePhoto(int level, float minaX, float eliX, bool lanternsLit, bool synced, Vector2 minaPos = default, Vector2 eliPos = default)
        {
            StopAllCoroutines();
            prologue = false; split = 1; fade = 0; titleA = 0; flash = 0; interLines = null; subA = 0;
            st = St.Play; paused = false;
            LoadLevel(level);
            sim.mina.p.x = minaX; sim.eli.p.x = eliX; sim.mina.face = 1; sim.eli.face = -1;
            if (minaPos != default) sim.mina.p = minaPos;
            if (eliPos != default) sim.eli.p = eliPos;
            sim.mina.grounded = sim.eli.grounded = true;
            if (lanternsLit) { sim.top.ghostsLit = sim.bot.ghostsLit = true; for (int x = 0; x < sim.top.W; x++) for (int r = 0; r < sim.top.H; r++) { if (sim.top.t[x, r] == 'o') sim.top.used[x, r] = true; if (sim.bot.t[x, r] == 'o') sim.bot.used[x, r] = true; } }
            sim.mirror = !synced;
            thread.closeness = 1 - Mathf.Clamp01(Mathf.Abs(minaX - eliX) / 24f);
            thread.synced = synced;
            timing = false;
            foreach (var wv in new[] { topV, botV }) wv.Update();
            for (int k = 0; k < 3; k++) { minaV.LateUpdate(); eliV.LateUpdate(); }
            thread.LateUpdate();
        }

        // Editor-only: drop a file named Temp/mr_photo.req to capture store-page images into Builds/itch.
        float photoCheck;
        void CheckPhotoRequest()
        {
            if (!Application.isEditor || (photoCheck -= Time.unscaledDeltaTime) > 0) return;
            photoCheck = 0.5f;
            if (!System.IO.File.Exists("Temp/mr_photo.req")) return;
            System.IO.File.Delete("Temp/mr_photo.req");
            try { TakePhotos(); }
            catch (System.Exception e) { System.IO.File.WriteAllText("Temp/mr_photo.err", e.ToString()); }
        }

        void TakePhotos()
        {
            string dir = "Builds/itch/";
            System.IO.Directory.CreateDirectory(dir);
            PosePhoto(0, 9.5f, 21.5f, false, false); Photo(1280, 720, baseSize, dir + "shot1_frontdoor.png");
            PosePhoto(4, 8.5f, 23.5f, true, false, new Vector2(8.5f, 3.45f), new Vector2(23.5f, 3.45f)); Photo(1280, 720, baseSize, dir + "shot2_rooftops.png");
            PosePhoto(5, 12.5f, 15.5f, false, true); Photo(1280, 720, baseSize, dir + "shot3_streets.png");
            PosePhoto(6, 9f, 23f, false, false); Photo(1280, 720, baseSize, dir + "shot4_storm.png");
            PosePhoto(7, 14.2f, 17.8f, false, false); Photo(630, 500, 4.6f, dir + "cover.png");
            System.IO.File.WriteAllText("Temp/mr_photo.done", "ok");
        }

        void Photo(int w, int h, float size, string path)
        {
            var rt = new RenderTexture(w, h, 24);
            float old = cam.orthographicSize;
            cam.orthographicSize = size; cam.transform.position = camBase;
            vignette.enabled = false;
            cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
            vignette.enabled = true;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            cam.orthographicSize = old;
            Destroy(rt); Destroy(tex);
        }

        void ShowBanner()
        {
            bannerText = (li + 1) + "  ·  " + L.name;
            bannerT = 0; hintA = 1;
            surveyT = L.Width <= 48 && !L.final ? 2.4f : 0f;
        }

        // ------------------------------------------------------------------ sequences
        IEnumerator IntroSeq(bool fromPrologue = false)
        {
            st = St.Intro;
            FitCamera(); cam.orthographicSize = camSize = baseSize; camPos = Vector2.zero;
            deaths = 0; levelDeaths = 0; runTime = 0; timing = false; shardsGot.Clear();
            endA1 = endA2 = endA3 = resultsA = 0; endCard = endWalk = endHands = creditsA = endE1 = endE4 = 0; endHug = -1; interIdx = 0;
            LoadLevel(0);
            Vector2 ms = sim.mina.p, es = sim.eli.p;
            sim.mina.p.x = LW / 2f - 0.28f; sim.eli.p.x = LW / 2f + 0.28f; sim.mina.face = 1; sim.eli.face = -1;
            fade = 0; split = 0; titleA = 0;
            if (!fromPrologue)
            {
                rain.volume = 0; rain.Stop();
                for (float t = 0; t < 1.1f; t += Time.deltaTime) { yield return null; }
            }

            // lightning splits the world
            Sfx(Synth.Thunder, 1f); flash = 1f; shake = 0.7f; Bolt(new Vector3(-20, 0), new Vector3(20, 0), 0.5f, true);
            StartMusic();
            for (float t = 0; t < 1f; t += Time.deltaTime)
            {
                float k = 1 - Mathf.Pow(1 - Mathf.Clamp01(t / 1f), 3);
                split = k;
                sim.mina.p.x = Mathf.Lerp(LW / 2f - 0.28f, ms.x, k);
                sim.eli.p.x = Mathf.Lerp(LW / 2f + 0.28f, es.x, k);
                yield return null;
            }
            split = 1;
            sim.mina.p = ms; sim.eli.p = es;
            minaV.Squash(1.3f, 0.75f); eliV.Squash(1.3f, 0.75f);
            st = St.Title;
            rainTarget = 0.12f;
            Say("intro", 0.6f);
        }

        void BeginPlay()
        {
            st = St.Play;
            timing = true;
            ShowBanner();
            rainTarget = 0f;
            if (!speaking) Say("L1", 1.0f);
            else StartCoroutine(SayAfterCurrent("L1"));
        }

        IEnumerator SayAfterCurrent(string scene)
        {
            while (speaking) yield return null;
            Say(scene, 0.4f);
        }

        IEnumerator DeathSeq(SimEvent e)
        {
            st = St.Dead; deaths++; levelDeaths++;
            var v = e.eli ? eliV : minaV;
            Vector3 wp = v.CenterWorld;
            Sfx(Synth.Death, 0.6f, e.eli ? 0.8f : 1.1f);
            Sfx(Synth.Hurt, 0.9f, e.eli ? 0.85f : 1.05f);
            shake = 0.45f; flash = 0.45f; flashCol = new Color(1f, 0.9f, 0.9f);
            fx.Burst(wp, v.accent, 30, 7f, 0.15f);
            StartCoroutine(HitStop(0.11f, 0.04f));
            v.gameObject.SetActive(false);
            (e.eli ? minaV : eliV).Flinch();
            CallOut(e.eli);
            for (int i = 0; i < 24; i++) fx.Spark(thread.Eval(i / 23f), Color.Lerp(new Color(1, .75f, .4f), new Color(.4f, .85f, 1f), i / 23f));
            thread.alphaMul = 0;
            yield return Wait(0.6f);
            flash = 0.25f; flashCol = Color.white;
            LoadLevel(li);
            minaV.Spawn(); eliV.Spawn();
            Sfx(Synth.Pulse, 0.35f, 1.4f);
            st = St.Play;
        }

        // A tiny freeze on impact makes hits feel heavy.
        IEnumerator HitStop(float seconds, float scale)
        {
            Time.timeScale = scale;
            yield return new WaitForSecondsRealtime(seconds);
            Time.timeScale = 1f;
        }

        IEnumerator WinSeq()
        {
            st = St.Win;
            if (minaV) minaV.celebrate = true;
            if (eliV) eliV.celebrate = true;
            StartCoroutine(HitStop(0.35f, 0.35f));
            Sfx(Synth.Win, 0.9f);
            thread.SendPulse(false, Color.white); thread.SendPulse(true, Color.white);
            fx.Burst(minaV.CenterWorld, Pal.MinaAccent, 18, 4f, 0.12f);
            fx.Burst(eliV.CenterWorld, Pal.EliAccent, 18, 4f, 0.12f);
            topV.exitGlow = botV.exitGlow = 1;
            if (L.final) { yield return EndingSeq(); yield break; }
            if (li == 0) { Say("L1_win", 0.3f); yield return Wait(0.4f); while (speaking) yield return null; }
            yield return Wait(1.0f);
            yield return Fade(1, 0.45f);
            var prev = L;
            if (prev.memory != null) yield return InterludeSeq(prev.memory, prev.memScene);
            levelDeaths = 0;
            LoadLevel(li + 1);
            ShowBanner();
            st = St.Play;
            Say(L.talk ?? "L" + (li + 1), 0.9f);
            yield return Fade(0, 0.45f);
        }

        IEnumerator InterludeSeq(string[] lines, string scene = null)
        {
            st = St.Interlude;
            interLines = lines; interT = 0; interIdx++;
            Say(scene ?? Story.MemoryScene(interIdx), 2.6f);
            float done = 99f;
            while (true)
            {
                interT += Time.deltaTime;
                if (interT > 3f && !speaking && done > 50) done = interT;
                if (interT > done + 1.5f || (interT > 1.6f && AnyPress())) break;
                yield return null;
            }
            interT = Mathf.Min(interT, 7f);
            for (float t = 0; t < 0.5f; t += Time.deltaTime) { interT = Mathf.Max(interT, 7f) + Time.deltaTime; yield return null; }
            interLines = null;
        }

        IEnumerator EndingSeq()
        {
            st = St.Ending;
            timing = false; finalTime = runTime;
            float s0 = cam.orthographicSize;
            for (float t = 0; t < 2f; t += Time.deltaTime)
            {
                cam.orthographicSize = Mathf.Lerp(s0, 4.4f, Mathf.SmoothStep(0, 1, t / 2f));
                yield return null;
            }
            topV.OpenCrack(); botV.OpenCrack();
            Sfx(Synth.Lantern, 0.9f, 0.8f);
            Vector2 m0 = sim.mina.p, e0 = sim.eli.p;
            sim.mina.face = 1; sim.eli.face = -1;
            for (float t = 0; t < 2.4f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 2.4f);
                sim.mina.p = new Vector2(Mathf.Lerp(m0.x, LW / 2f - 0.25f, k), Mathf.Lerp(m0.y, 0.62f, k));
                sim.eli.p = new Vector2(Mathf.Lerp(e0.x, LW / 2f + 0.25f, k), Mathf.Lerp(e0.y, 0.62f, k));
                thread.whiten = k; thread.extraWidth = k * 0.06f;
                yield return null;
            }
            // the thread is no longer needed
            for (int i = 0; i < 3; i++) { thread.SendPulse(i % 2 == 0, Color.white); Sfx(Synth.Pulse, 0.7f, 1 + i * 0.2f); yield return Wait(0.35f); }
            Sfx(Synth.Win, 1f, 0.75f);
            flash = 1f; flashCol = Color.white; shake = 0.2f;
            for (int i = 0; i < 40; i++) fx.Spark(thread.Eval(i / 39f), Color.white);
            fx.Burst(new Vector3(0, 0), Color.white, 50, 6f, 0.18f);
            thread.alphaMul = 0;
            minaV.Flash(); eliV.Flash();
            for (float t = 0; t < 2.5f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0, 1, t / 2.5f);
                topV.blend = botV.blend = k;
                yield return null;
            }
            // the end card: one world, one horizon. They walk in from either side and take hands.
            yield return FadeVal(v => endCard = v, 1.6f);
            for (float t = 0; t < 4f; t += Time.deltaTime) { endWalk = Mathf.SmoothStep(0, 1, t / 4f); yield return null; }
            endWalk = 1;
            // the reunion: notice, step closer, reach, and hold on
            float[] beat = { 0.9f, 0.8f, 0.55f, 0.5f, 0.45f, 0.35f, 0.35f, 0.55f };
            for (int i = 0; i < beat.Length; i++)
            {
                endHug = i;
                if (i == 1) Sfx(Synth.Pulse, 0.6f, 1.3f);
                if (i == 5) { Sfx(Synth.Lantern, 0.9f, 1f); StartCoroutine(FadeVal(v => endHands = v, 1.2f)); }
                yield return Wait(beat[i]);
            }
            endHug = 8;
            yield return Wait(0.6f);
            StartCoroutine(FadeVal(v => endE1 = v, 0.8f)); yield return SayAndWait("end1");

            StartCoroutine(FadeVal(v => endA1 = v, 0.8f)); yield return SayAndWait("end2");

            StartCoroutine(FadeVal(v => endA2 = v, 0.8f)); yield return SayAndWait("end3");
            StartCoroutine(FadeVal(v => endE4 = v, 0.8f)); yield return SayAndWait("end4");
            yield return Wait(1.2f);
            if (shardsGot.Count >= totalShards)
            {
                StartCoroutine(FadeVal(v => endA3 = v, 1.2f));
                yield return SayAndWait("secret");
                yield return Wait(1.5f);
            }
            // let go a little, look out together, and settle
            endHug = 12; yield return Wait(0.8f);
            endHug = 13; yield return Wait(1.0f);
            endHug = 14; yield return Wait(0.6f);
            yield return FadeVal(v => creditsA = v, 1.5f);
            yield return Wait(3.5f);
            if (bestTime <= 0 || finalTime < bestTime) { bestTime = finalTime; PlayerPrefs.SetFloat("mr_best", bestTime); PlayerPrefs.Save(); }
            st = St.Results;
            for (float t = 0; t < 1f; t += Time.deltaTime) { resultsA = t; yield return null; }
            resultsA = 1;
        }

        IEnumerator Wait(float s) { for (float t = 0; t < s; t += Time.deltaTime) yield return null; }
        IEnumerator FadeVal(System.Action<float> set, float s)
        {
            for (float t = 0; t < s; t += Time.deltaTime) { set(t / s); yield return null; }
            set(1);
        }
        IEnumerator Fade(float to, float s)
        {
            float from = fade;
            for (float t = 0; t < s; t += Time.deltaTime) { fade = Mathf.Lerp(from, to, t / s); yield return null; }
            fade = to;
        }

        // ------------------------------------------------------------------ input
        public static int autoMove; public static bool autoJump, autoJumpHeld;   // video autopilot
        static bool Left() => autoMove < 0 || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A) || Input.GetAxisRaw("Horizontal") < -0.4f;
        static bool Right() => autoMove > 0 || Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D) || Input.GetAxisRaw("Horizontal") > 0.4f;
        static bool DashDown() => Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.X) || Input.GetKeyDown(KeyCode.K) || Input.GetKeyDown(KeyCode.C) || Input.GetKeyDown(KeyCode.JoystickButton2);
        static bool JumpDown() => autoJump || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.JoystickButton0);
        static bool JumpHeld() => autoJumpHeld || Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.Z) || Input.GetKey(KeyCode.JoystickButton0);
        static bool AnyPress() => Input.anyKeyDown;

        // ------------------------------------------------------------------ frame
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            CheckPhotoRequest();
            FitCamera();

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (st == St.Play || st == St.Title) paused = !paused;
                else if (st == St.Results) Application.Quit();
            }
            if (paused)
            {
                if (Input.GetKeyDown(KeyCode.Q)) Application.Quit();
                if (Input.GetKeyDown(KeyCode.R) && st == St.Play) { paused = false; LoadLevel(li); }
                Feedback(dt);
                return;
            }

            switch (st)
            {
                case St.Title:
                    titleA = Mathf.MoveTowards(titleA, 1, dt * 1.5f);
                    titleSlam = Mathf.MoveTowards(titleSlam, 0, Time.unscaledDeltaTime * 2.8f);
                    if (AnyPress() && !Input.GetKeyDown(KeyCode.Escape)) BeginPlay();
                    break;
                case St.Play:
                    titleA = Mathf.MoveTowards(titleA, 0, dt * 2f);
                    if (timing) runTime += dt;
                    if (JumpDown()) jumpLatch = true;
                    if (DashDown()) dashLatch = true;
                    if (Input.GetKeyDown(KeyCode.R)) { LoadLevel(li); break; }
                    if (Input.GetKeyDown(KeyCode.F2) && !L.final) { StartCoroutine(WinSeq()); break; } // demo safety: skip level
                    float x = (Right() ? 1 : 0) - (Left() ? 1 : 0);
                    if (Mathf.Abs(x) > 0.1f || jumpLatch) hintA = Mathf.MoveTowards(hintA, 0, dt * 0.12f);
                    acc += dt;
                    const float step = 1f / 120f;
                    while (acc >= step && st == St.Play)
                    {
                        sim.Step(step, x, jumpLatch, JumpHeld(), dashLatch);
                        dashLatch = false;
                        jumpLatch = false;
                        acc -= step;
                        HandleEvents();
                    }
                    break;
                case St.Results:
                    if (resultsA >= 1 && Input.GetKeyDown(KeyCode.R)) StartCoroutine(IntroSeq());
                    break;
            }
            bannerT += dt;
            Feedback(dt);
        }

        void HandleEvents()
        {
            foreach (var e in sim.events)
            {
                var v = e.eli ? eliV : minaV;
                var wv = e.eli ? botV : topV;
                Vector3 wp = wv.transform.TransformPoint(e.pos);
                Vector3 feet = wv.transform.TransformPoint(new Vector3(e.pos.x, e.pos.y - Body.HH, 0));
                switch (e.type)
                {
                    case Ev.Jump:
                        Sfx(e.eli ? Synth.JumpE : Synth.JumpM, 0.45f, Random.Range(0.95f, 1.05f));
                        v.Squash(0.75f, 1.3f);
                        fx.Dust(feet, e.eli, 4);
                        break;
                    case Ev.Land:
                        Sfx(Synth.Land, 0.25f, e.eli ? 0.8f : 1.1f);
                        v.Squash(1.25f, 0.8f);
                        fx.Dust(feet, e.eli, 3);
                        break;
                    case Ev.HardLand:
                        Sfx(Synth.Land, 0.5f, e.eli ? 0.75f : 1f);
                        v.Squash(1.45f, 0.65f);
                        fx.Dust(feet, e.eli, 8);
                        shake = Mathf.Max(shake, 0.12f);
                        thread.SendPulse(e.eli, e.eli ? Pal.EliAccent : Pal.MinaAccent);
                        break;
                    case Ev.Lever:
                        Sfx(Synth.Lever, 0.6f);
                        Sfx(Synth.Select, 0.7f);
                        Sfx(Synth.Gate, 0.7f);
                        Sfx(Synth.Pulse, 0.5f);
                        thread.SendPulse(e.eli, e.eli ? Pal.EliAccent : Pal.MinaAccent);
                        fx.Burst(wp, e.eli ? Pal.EliAccent : Pal.MinaAccent, 12, 3f, 0.1f);
                        shake = Mathf.Max(shake, 0.15f);
                        break;
                    case Ev.Lantern:
                        Sfx(Synth.Lantern, 0.6f);
                        Sfx(Synth.Magic, 0.8f, 1.1f);
                        Sfx(Synth.Pulse, 0.5f);
                        thread.SendPulse(e.eli, e.eli ? Pal.EliAccent : Pal.MinaAccent);
                        fx.Burst(wp, e.eli ? Pal.EliAccent : Pal.MinaAccent, 20, 3f, 0.14f);
                        break;
                    case Ev.Rift:
                        Sfx(Synth.Rift, 0.8f);
                        Sfx(Synth.Magic, 0.9f, 0.8f);
                        flash = 0.8f; flashCol = Pal.Rift; shake = 0.35f;
                        thread.synced = !sim.mirror;
                        fx.Burst(wp, Pal.Rift, 40, 6f, 0.16f);
                        thread.SendPulse(false, Color.white); thread.SendPulse(true, Color.white);
                        bannerText = sim.mirror ? "the mirror returns" : "the worlds align"; bannerT = 0;
                        if (!sim.mirror) Say("rift", 0.5f);
                        break;
                    case Ev.Shard:
                        Sfx(Synth.Gem ?? Synth.Shard, 0.9f);
                        shardsGot.Add(li);
                        fx.Burst(wp, Color.white, 16, 3f, 0.1f);
                        thread.SendPulse(e.eli, Color.white);
                        break;
                    case Ev.Dash:
                        // Celeste-style: a tiny freeze, a kick of shake, a burst, then afterimages
                        Sfx(Synth.Throw ?? Synth.Crumble, 0.6f, e.eli ? 0.9f : 1.05f);
                        Sfx(Synth.Pulse, 0.3f, e.eli ? 1.5f : 1.8f);
                        if (!e.eli) { StartCoroutine(HitStop(0.035f, 0.05f)); shake = Mathf.Max(shake, 0.22f); }
                        v.Squash(1.45f, 0.7f);
                        fx.Burst(wp, e.eli ? Pal.EliAccent : Pal.MinaAccent, 14, 5f, 0.1f);
                        fx.Ring(wp, e.eli ? Pal.EliAccent : Pal.MinaAccent);
                        break;
                    case Ev.WallJump:
                        Sfx(e.eli ? Synth.JumpE : Synth.JumpM, 0.5f, 1.15f);
                        v.Squash(0.7f, 1.35f);
                        fx.Dust(wp, e.eli, 6);
                        break;
                    case Ev.Spring:
                        wv.PopSpring(e.pos);
                        Sfx(Synth.JumpHigh ?? Synth.JumpM, 0.8f, e.eli ? 0.9f : 1f);
                        Sfx(Synth.Lantern, 0.35f, 1.6f);
                        v.Squash(0.55f, 1.6f);
                        fx.Burst(wp, Color.Lerp(e.eli ? Pal.EliAccent : Pal.MinaAccent, Color.white, 0.4f), 22, 6f, 0.12f);
                        fx.Ring(wp, Color.white);
                        shake = Mathf.Max(shake, 0.18f);
                        break;
                    case Ev.Break:
                        // SMASH: splinters, a crunch, a kick of shake and a micro-freeze
                        Sfx(Synth.Disappear ?? Synth.Crumble, 0.8f, Random.Range(0.85f, 1f));
                        Sfx(Synth.Bump, 0.6f, 0.8f);
                        Sfx(Synth.Land, 0.6f, 0.7f);
                        if (!e.eli) StartCoroutine(HitStop(0.05f, 0.05f));
                        shake = Mathf.Max(shake, 0.3f);
                        fx.Debris(wp, e.eli ? new Color(0.42f, 0.5f, 0.68f) : new Color(0.72f, 0.5f, 0.3f), e.eli);
                        fx.Debris(wp, e.eli ? new Color(0.3f, 0.36f, 0.52f) : new Color(0.5f, 0.32f, 0.18f), e.eli);
                        fx.Burst(wp, Color.Lerp(e.eli ? Pal.EliAccent : Pal.MinaAccent, Color.white, 0.4f), 14, 5f, 0.1f);
                        break;
                    case Ev.Refill:
                        Sfx(Synth.Gem ?? Synth.Shard, 0.6f, e.eli ? 1.1f : 1.25f);
                        fx.Burst(wp, Color.white, 16, 4f, 0.1f);
                        fx.Ring(wp, e.eli ? Pal.EliAccent : Pal.MinaAccent);
                        v.Flash();
                        break;
                    case Ev.CrumbleStart:
                        Sfx(Synth.Crumble, 0.15f, Random.Range(1.2f, 1.5f));
                        break;
                    case Ev.CrumbleFall:
                        Sfx(Synth.Crumble, 0.35f, Random.Range(0.8f, 1f));
                        fx.Debris(wp, e.eli ? Pal.EliTile : Pal.MinaTile, e.eli);
                        break;
                    case Ev.Death:
                        StartCoroutine(DeathSeq(e));
                        break;
                    case Ev.Win:
                        StartCoroutine(WinSeq());
                        break;
                }
            }
            sim.events.Clear();
            if (topV) topV.exitGlow = Mathf.MoveTowards(topV.exitGlow, sim.mina.onExit ? 1 : 0, 0.05f);
            if (botV) botV.exitGlow = Mathf.MoveTowards(botV.exitGlow, sim.eli.onExit ? 1 : 0, 0.05f);
        }

        void Feedback(float dt)
        {
            // mouths move while their line is on screen
            bool talk = speaking && subLine != null && subA > 0.5f && subChars < (subLine.text.Length);
            if (minaV) minaV.talking = talk && !subLine.eli;
            if (eliV) eliV.talking = talk && subLine.eli;
            // closeness drives the thread, heartbeat and the "together" music layer
            float dist = sim != null ? Mathf.Abs(sim.mina.p.x - sim.eli.p.x) : 30;
            float close = 1 - Mathf.Clamp01(dist / 24f);
            thread.closeness = Mathf.Lerp(thread.closeness, close, dt * 6);
            thread.synced = sim != null && !sim.mirror;

            bool playing = st == St.Play || st == St.Title || st == St.Win || st == St.Dead;
            heartT -= dt;
            if (heartT <= 0 && (playing || st == St.Ending))
            {
                heartT = Mathf.Lerp(1.15f, 0.55f, thread.closeness);
                if (st == St.Ending) heartT = 0.6f;
                Sfx(Synth.Heart, Mathf.Lerp(0.12f, 0.55f, thread.closeness));
                thread.beat = 1;
            }

            float musicMul = (st == St.Interlude ? 0.45f : 1f) * (speaking ? 0.6f : 1f);
            subA = Mathf.MoveTowards(subA, subTarget, dt * 4f);
            proFlash = Mathf.MoveTowards(proFlash, 0, dt * 2f);
            proT += dt;
            float tg = 0.04f + 0.45f * thread.closeness * thread.closeness + (thread.synced ? 0.25f : 0);
            if (st == St.Ending || st == St.Results) tg = 0.9f;
            togVol = Mathf.Lerp(togVol, tg, dt * 1.5f);
            float topVol = (st == St.Ending || st == St.Results) ? 0.5f : 0.34f, botVol = (st == St.Ending || st == St.Results) ? 0.5f : 0.3f;
            if (st == St.Intro) { topVol = botVol = 0; }
            mTop.volume = Mathf.Lerp(mTop.volume, topVol * musicMul, dt * 2);
            mBot.volume = Mathf.Lerp(mBot.volume, botVol * musicMul, dt * 2);
            mTog.volume = togVol * musicMul * (st == St.Intro ? 0 : 1);
            if (st != St.Intro && rain.isPlaying) rain.volume = Mathf.Lerp(rain.volume, rainTarget, dt * 1.5f);

            // storm: lightning
            if (L != null && L.storm && st == St.Play)
            {
                stormT -= dt;
                if (stormT <= 0)
                {
                    stormT = Random.Range(3.5f, 7f);
                    float bx = Random.Range(-14f, 14f);
                    Bolt(new Vector3(bx, 10.5f), new Vector3(bx + Random.Range(-3f, 3f), 2f), 0.35f, false);
                    flash = 0.55f; flashCol = new Color(0.9f, 0.9f, 1f); shake = Mathf.Max(shake, 0.2f);
                    StartCoroutine(DelayedThunder());
                }
            }

            // seam
            float sp = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.7f);
            seamGlow.color = new Color(0.9f, 0.8f, 1f, 0.18f + 0.12f * sp + thread.beat * 0.15f);

            // camera
            UpdateCamera(dt);
            shake = Mathf.MoveTowards(shake, 0, dt * 1.6f);
            cam.transform.position = camBase + (Vector3)camPos + (Vector3)(Random.insideUnitCircle * shake * shake * 1.2f);
            if (topV) topV.Parallax(camPos.x);
            if (botV) botV.Parallax(camPos.x);
            if (post)
            {
                post.seamY = cam.WorldToViewportPoint(Vector3.zero).y;
                post.blend = topV ? topV.blend : 0;
                bloomBoost = Mathf.MoveTowards(bloomBoost, 0, Time.unscaledDeltaTime * 1.5f);
                post.intensity = (L != null && L.storm ? 0.7f : 0.55f) + bloomBoost;
                post.aberration = Mathf.Lerp(post.aberration, 0.002f, Time.unscaledDeltaTime * 1.8f);
                // the cold open happens at night: dark and cold, until the lightning
                float expT = cine ? 0.5f + flash * 0.9f : 0.95f;
                post.exposure = Mathf.Lerp(post.exposure, expT, Time.unscaledDeltaTime * (flash > 0.3f ? 20f : 3f));
                post.topTint = Color.Lerp(post.topTint, cine ? new Color(0.8f, 0.85f, 1.12f) : new Color(1.06f, 0.98f, 0.9f), Time.unscaledDeltaTime * 3f);
            }

            TouchMoment(dt);
            RunDust(dt);
            StormWall(dt);
            UpdateExtras(dt);

            // Music is muffled while they are apart and opens up as they get closer.
            if (musicLP)
            {
                bool open = st != St.Play && st != St.Dead && st != St.Win || thread.synced;
                float cut = open ? 22000f : Mathf.Lerp(1600f, 22000f, Mathf.Pow(Mathf.Max(thread.closeness, thread.touch), 1.6f));
                musicLP.cutoffFrequency = Mathf.Lerp(musicLP.cutoffFrequency, cut, dt * 3f);
            }
            float h = cam.orthographicSize * 2, w = h * cam.aspect;
            Art.Size(vignette, new Vector2(w * 1.02f, h * 1.02f));

            flash = Mathf.MoveTowards(flash, 0, dt * 2.2f);
            boltA = Mathf.MoveTowards(boltA, 0, dt * 3f);
            bolt.startColor = bolt.endColor = new Color(1, 1, 1, boltA);

            // ambience particles
            if (st != St.Interlude && st != St.Results)
            {
                if (Random.value < dt * 10) fx.Mote(new Vector3(Random.Range(-17f, 17f), Random.Range(1.5f, 9f)), false);
                if (Random.value < dt * 10) fx.Mote(new Vector3(Random.Range(-17f, 17f), -Random.Range(1.5f, 9f)), true);
                if (L != null && L.storm && st != St.Ending)
                    for (int i = 0; i < 3; i++)
                    {
                        fx.Rain(new Vector3(Random.Range(-19f, 21f), 10.5f), false);
                        fx.Rain(new Vector3(Random.Range(-21f, 19f), -10.5f), true);
                    }
            }
            fx.Update(dt);
        }

        // Wide when the siblings are apart, close when they are together. Never loses either of them.
        void UpdateCamera(float dt)
        {
            if (camOverride)
            {
                camSize = Mathf.Lerp(camSize, camOvSize, 1 - Mathf.Exp(-3f * Time.unscaledDeltaTime));
                camPos = Vector2.Lerp(camPos, camOvPos, 1 - Mathf.Exp(-3f * Time.unscaledDeltaTime));
                cam.orthographicSize = camSize;
                return;
            }
            if (st == St.Ending || st == St.Results)
            {
                camPos = Vector2.Lerp(camPos, Vector2.zero, dt * 1.5f);
                return; // EndingSeq drives the zoom itself
            }
            if (paused) return;
            Vector2 tp = Vector2.zero; float ts = baseSize;
            surveyT -= dt;
            bool follow = sim != null && (st == St.Play || st == St.Dead || st == St.Win) && surveyT <= 0;
            if (follow)
            {
                float half = LW / 2f;
                Vector2 m = new Vector2(sim.mina.p.x - half + Mathf.Clamp(sim.mina.v.x * 0.2f, -1.2f, 1.2f), sim.mina.p.y);
                Vector2 e = new Vector2(sim.eli.p.x - half + Mathf.Clamp(sim.eli.v.x * 0.2f, -1.2f, 1.2f), -sim.eli.p.y);
                float minX = Mathf.Min(m.x, e.x) - 4.6f, maxX = Mathf.Max(m.x, e.x) + 4.6f;
                float top = Mathf.Max(m.y + 2.4f, 3.4f), bot = Mathf.Min(e.y - 2.4f, -3.4f);
                float aspect = Mathf.Max(0.5f, cam.aspect);
                // never lose a sibling: wide levels may pull the camera far out when they are apart
                ts = Mathf.Clamp(Mathf.Max((maxX - minX) / 2f / aspect, (top - bot) / 2f), CamMinSize, 22f);
                tp = new Vector2((minX + maxX) / 2f, (top + bot) / 2f);
                float xLim = Mathf.Max(0, half + 0.6f - ts * aspect);
                float yLim = Mathf.Max(0, LH + 0.6f - ts);
                tp.x = Mathf.Clamp(tp.x, -xLim, xLim);
                tp.y = Mathf.Clamp(tp.y, -yLim, yLim);
            }
            // zoom out quickly (never lose a sibling), zoom in gently
            float zr = ts > camSize ? 6f : 1.4f;
            camSize = Mathf.Lerp(camSize, ts, 1 - Mathf.Exp(-zr * dt));
            camPos = Vector2.Lerp(camPos, tp, 1 - Mathf.Exp(-4.5f * dt));
            cam.orthographicSize = camSize;
        }

        // When they line up across the seam, their hands almost meet: the thread flares and a chime rings.
        void TouchMoment(float dt)
        {
            touchCool -= dt;
            bool can = sim != null && st == St.Play && minaV && eliV && minaV.gameObject.activeSelf && eliV.gameObject.activeSelf;
            float dx = can ? Mathf.Abs(sim.mina.p.x - sim.eli.p.x) : 99;
            bool low = can && sim.mina.p.y < 1.9f && sim.eli.p.y < 1.9f;
            if (can && low && dx < 0.9f && !touching)
            {
                touching = true;
                if (touchCool <= 0)
                {
                    touchCool = 3f;
                    Sfx(Synth.Shard, 0.45f, 0.7f);
                    Sfx(Synth.Pulse, 0.4f, 1.2f);
                    Vector3 sp = new Vector3((sim.mina.p.x + sim.eli.p.x) / 2f - LW / 2f, 0);
                    fx.Burst(sp, Color.white, 18, 2.5f, 0.1f);
                    minaV.Flash(); eliV.Flash();
                    thread.beat = 1;
                }
            }
            if (!can || !low || dx > 2.0f) touching = false;
            thread.touch = Mathf.MoveTowards(thread.touch, touching ? 1 : 0, dt * (touching ? 4f : 1.5f));
            if (sim != null)
            {
                touchGlow.transform.position = new Vector3((sim.mina.p.x + sim.eli.p.x) / 2f - LW / 2f, 0, 0);
                touchGlow.color = new Color(1f, 0.95f, 0.9f, thread.touch * (0.55f + 0.15f * Mathf.Sin(Time.time * 6f)));
            }
        }

        // The storm front: it eats the level from the outside in. Closer = louder, shakier.
        void StormWall(float dt)
        {
            if (!stormTop || sim == null) return;
            float flick = 0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 9f, 0);
            stormTop.transform.localPosition = new Vector3(sim.chaseTop - 40f, 20f, 0);
            stormBot.transform.localPosition = new Vector3(sim.chaseBot + 40f, 20f, 0);
            stormEdgeTop.transform.localPosition = new Vector3(sim.chaseTop, 20f, 0);
            stormEdgeBot.transform.localPosition = new Vector3(sim.chaseBot, 20f, 0);
            Art.Size(stormEdgeTop, new Vector2(3f + flick * 1.5f, 40));
            Art.Size(stormEdgeBot, new Vector2(3f + flick * 1.5f, 40));
            stormEdgeTop.color = new Color(0.8f, 0.6f, 1f, 0.6f + 0.4f * flick);
            stormEdgeBot.color = new Color(0.6f, 0.8f, 1f, 0.6f + 0.4f * flick);
            if (st != St.Play) return;
            float near = Mathf.Min(sim.mina.p.x - sim.chaseTop, sim.chaseBot - sim.eli.p.x);
            if (near < 4f) shake = Mathf.Max(shake, (4f - near) * 0.05f);
            if (Random.value < dt * 6f)
            {
                float half = LW / 2f;
                fx.Spark(new Vector3(sim.chaseTop - half, Random.Range(1f, 8f)), new Color(0.85f, 0.7f, 1f));
                fx.Spark(new Vector3(sim.chaseBot - half, -Random.Range(1f, 8f)), new Color(0.7f, 0.85f, 1f));
            }
        }

        // Little puffs behind their boots while running.
        void RunDust(float dt)
        {
            if (sim == null || st != St.Play) return;
            float half = LW / 2f;
            dustM -= dt; dustE -= dt;
            if (sim.mina.grounded && Mathf.Abs(sim.mina.v.x) > 5f && dustM <= 0)
            {
                dustM = 0.11f;
                fx.Dust(new Vector3(sim.mina.p.x - half, sim.mina.p.y - Body.HH), false, 1);
            }
            if (sim.eli.grounded && Mathf.Abs(sim.eli.v.x) > 5f && dustE <= 0)
            {
                dustE = 0.11f;
                fx.Dust(new Vector3(sim.eli.p.x - half, -(sim.eli.p.y - Body.HH)), true, 1);
            }
            // dash afterimages and wall-slide sparks
            afterT -= dt;
            if (afterT <= 0)
            {
                afterT = 0.025f;
                if (sim.mina.Dashing) fx.Afterimage(new Vector3(sim.mina.p.x - half, sim.mina.p.y), Pal.MinaAccent);
                if (sim.eli.Dashing) fx.Afterimage(new Vector3(sim.eli.p.x - half, -sim.eli.p.y), Pal.EliAccent);
            }
            if (sim.mina.sliding && Random.value < dt * 25)
                fx.Dust(new Vector3(sim.mina.p.x - half + sim.mina.wall * Body.HW, sim.mina.p.y + 0.2f), false, 1);
            if (sim.eli.sliding && Random.value < dt * 25)
                fx.Dust(new Vector3(sim.eli.p.x - half + sim.eli.wall * Body.HW, -(sim.eli.p.y + 0.2f)), true, 1);
        }

        IEnumerator DelayedThunder()
        {
            yield return Wait(Random.Range(0.15f, 0.5f));
            Sfx(Synth.Thunder, 0.7f, Random.Range(0.85f, 1.1f));
        }

        void Bolt(Vector3 a, Vector3 b, float jag, bool horizontal)
        {
            int n = 22;
            bolt.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                Vector3 p = Vector3.Lerp(a, b, t);
                if (i > 0 && i < n - 1)
                {
                    if (horizontal) p.y += Random.Range(-jag, jag); else p.x += Random.Range(-jag * 2, jag * 2);
                }
                bolt.SetPosition(i, p);
            }
            boltA = 1;
        }

        // ------------------------------------------------------------------ UI
        void Styles()
        {
            if (sBig != null && sBig.fontSize == Mathf.RoundToInt(Screen.height / 9f)) return;
            sBig = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height / 9f), fontStyle = FontStyle.Bold };
            sMid = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height / 26f) };
            sSmall = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height / 42f) };
            sHud = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperLeft, fontSize = Mathf.RoundToInt(Screen.height / 46f), fontStyle = FontStyle.Bold };
            foreach (var s in new[] { sBig, sMid, sSmall, sHud }) s.wordWrap = false;
            sMid.richText = true;
            var serif = Font.CreateDynamicFontFromOSFont(new[] { "Georgia", "Palatino Linotype", "Times New Roman" }, 32);
            // one storybook serif for the whole game: italic for spoken and story text, upright for UI
            sBig.font = serif;
            sMid.font = serif; sMid.fontStyle = FontStyle.Italic; sMid.fontSize = Mathf.RoundToInt(Screen.height / 24f);
            sSmall.font = serif; sSmall.fontSize = Mathf.RoundToInt(Screen.height / 38f);
            sHud.font = serif;
            sSerif = new GUIStyle(sMid) { font = serif, fontStyle = FontStyle.Italic, fontSize = Mathf.RoundToInt(Screen.height / 20f) };
            sSerifBig = new GUIStyle(sBig) { font = serif, fontStyle = FontStyle.Normal, fontSize = Mathf.RoundToInt(Screen.height / 9f) };
            sHudC = new GUIStyle(sHud) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(Screen.height / 34f) };
        }
        GUIStyle sHudC;

        void Label(Rect r, string text, GUIStyle s, Color c, bool shadow = true)
        {
            if (c.a <= 0.001f) return;
            var old = GUI.color;
            if (shadow) { GUI.color = new Color(0, 0, 0, c.a * 0.45f); GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), text, s); }
            GUI.color = c; GUI.Label(r, text, s);
            GUI.color = old;
        }

        void Fill(Rect r, Color c)
        {
            if (c.a <= 0.001f) return;
            var old = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = old;
        }

        // Mina speaks from the top world, Eli from the bottom world. On black screens, both centre-bottom.
        void DrawSubtitle(float W, float H)
        {
            if (subLine == null || subA <= 0.01f) return;
            if (st == St.Ending && endCard > 0.01f || st == St.Results) return;   // the ending writes its lines in the sky instead
            bool black = prologue || interLines != null || st == St.Ending;
            Color c = subLine.eli ? new Color(0.78f, 0.88f, 1f) : new Color(1f, 0.94f, 0.86f);   // same cream / moonlight as the ending text
            float y = black ? H * 0.82f : (subLine.eli ? H * 0.70f : H * 0.24f);
            bool inBar = bars > 0.5f;
            if (inBar) y = H * 0.905f;   // cinematic: subtitles live in the bottom letterbox bar
            float w = Mathf.Min(W * 0.8f, sMid.CalcSize(new GUIContent(subLine.text)).x + 60);
            if (!inBar) Fill(new Rect(W / 2 - w / 2, y - 6, w, H * 0.085f), new Color(0, 0, 0, 0.45f * subA));
            var name = new GUIStyle(sSmall) { fontStyle = FontStyle.Bold, fontSize = Mathf.RoundToInt(Screen.height / 52f) };
            Label(new Rect(0, y - H * 0.005f, W, H * 0.03f), subLine.eli ? "ELI" : "MINA", name, Art.A(c, subA * 0.8f), false);
            // typewriter: the unrevealed part is drawn invisible so the line never shifts
            int shown = Mathf.Clamp(subChars, 0, subLine.text.Length);
            string typed = subLine.text.Substring(0, shown) + (shown < subLine.text.Length ? "<color=#00000000>" + subLine.text.Substring(shown) + "</color>" : "");
            Label(new Rect(0, y + H * 0.02f, W, H * 0.06f), typed, sMid, Art.A(c, subA));
        }

        // The prologue: a dark living room, a window full of lightning, two kids holding hands.
        void DrawSprite(Rect r, Sprite s, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, s.texture); GUI.color = o; }

        void DrawKid(float cx, float gy, float u, bool eli, int face, float lean)
        {
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot(lean, new Vector2(cx, gy));
            Color coat = eli ? Pal.EliCoat : Pal.MinaCoat, scarf = eli ? Pal.EliScarf : Pal.MinaScarf, hair = eli ? Pal.EliHair : Pal.MinaHair;
            Color skin = Color.Lerp(Pal.Skin, new Color(0.6f, 0.7f, 1f), 0.25f);
            Color boots = Color.Lerp(hair, Color.black, 0.3f);
            DrawSprite(new Rect(cx - u * 0.2f, gy - u * 0.26f, u * 0.15f, u * 0.26f), Art.Round, boots);
            DrawSprite(new Rect(cx + u * 0.05f, gy - u * 0.26f, u * 0.15f, u * 0.26f), Art.Round, boots);
            DrawSprite(new Rect(cx - u * 0.28f, gy - u * 0.72f, u * 0.56f, u * 0.52f), Art.Round, coat);
            if (!eli) DrawSprite(new Rect(cx - face * u * 0.36f - u * 0.12f, gy - u * 1.05f, u * 0.24f, u * 0.24f), Art.Circle, hair);
            DrawSprite(new Rect(cx - u * 0.25f, gy - u * 1.2f, u * 0.5f, u * 0.5f), Art.Circle, eli ? skin : hair);
            DrawSprite(new Rect(cx - u * 0.22f + face * u * 0.03f, gy - u * 1.16f, u * 0.44f, u * 0.44f), Art.Circle, skin);
            if (eli)
            {
                DrawSprite(new Rect(cx - u * 0.25f, gy - u * 1.26f, u * 0.5f, u * 0.2f), Art.Round, coat);
                DrawSprite(new Rect(cx - u * 0.07f, gy - u * 1.36f, u * 0.14f, u * 0.14f), Art.Circle, scarf);
            }
            else DrawSprite(new Rect(cx - u * 0.22f, gy - u * 1.22f, u * 0.44f, u * 0.15f), Art.Round, hair);
            float ex = cx + face * u * 0.06f;
            Fill(new Rect(ex - u * 0.09f, gy - u * 0.98f, u * 0.05f, u * 0.09f), new Color(0.1f, 0.06f, 0.08f));
            Fill(new Rect(ex + u * 0.06f, gy - u * 0.98f, u * 0.05f, u * 0.09f), new Color(0.1f, 0.06f, 0.08f));
            Fill(new Rect(cx - u * 0.26f, gy - u * 0.72f, u * 0.52f, u * 0.09f), scarf);
            GUI.matrix = m;
        }

        void DrawPrologue(float W, float H)
        {
            float a = proA;
            if (a <= 0.001f) return;
            Fill(new Rect(0, 0, W, H), Color.black);
            float fl = Mathf.Max(proFlash, flash);
            Color wall = Color.Lerp(new Color(0.09f, 0.09f, 0.15f), new Color(0.55f, 0.6f, 0.8f), fl * 0.6f);
            Fill(new Rect(0, 0, W, H), Art.A(wall, a));
            Fill(new Rect(0, H * 0.74f, W, H * 0.26f), Art.A(new Color(0.06f, 0.05f, 0.09f), a));

            // window with rain and lightning
            Rect win = new Rect(W * 0.64f, H * 0.16f, W * 0.24f, H * 0.42f);
            Fill(win, Art.A(Color.Lerp(new Color(0.03f, 0.05f, 0.12f), new Color(0.85f, 0.9f, 1f), fl), a));
            var rnd = new System.Random((int)(proT * 30));
            for (int i = 0; i < 26; i++)
            {
                float rx = win.x + (float)rnd.NextDouble() * win.width, ry = win.y + (float)rnd.NextDouble() * win.height * 0.9f;
                Fill(new Rect(rx, ry, 2, H * 0.03f), new Color(0.6f, 0.7f, 0.9f, 0.35f * a));
            }
            Color frame = Art.A(new Color(0.18f, 0.16f, 0.24f), a);
            Fill(new Rect(win.x - 8, win.y - 8, win.width + 16, 10), frame);
            Fill(new Rect(win.x - 8, win.yMax - 2, win.width + 16, 12), frame);
            Fill(new Rect(win.x - 8, win.y - 8, 10, win.height + 16), frame);
            Fill(new Rect(win.xMax - 2, win.y - 8, 10, win.height + 16), frame);
            Fill(new Rect(win.center.x - 4, win.y, 8, win.height), frame);
            Fill(new Rect(win.x, win.center.y - 4, win.width, 8), frame);
            // light from the window on the floor
            DrawSprite(new Rect(win.x - W * 0.1f, H * 0.62f, win.width + W * 0.2f, H * 0.3f), Art.Glow, new Color(0.5f, 0.6f, 1f, (0.12f + fl * 0.5f) * a));

            // blanket fort on the left
            DrawSprite(new Rect(W * 0.08f, H * 0.5f, W * 0.22f, H * 0.26f), Art.Tri, Art.A(new Color(0.35f, 0.22f, 0.3f), a));
            DrawSprite(new Rect(W * 0.17f, H * 0.6f, W * 0.04f, H * 0.15f), Art.Tri, Art.A(new Color(1f, 0.8f, 0.4f, 0.35f), a));

            // the kids: Eli pulls toward the window, Mina pulls back toward the fort
            float u = H * 0.2f, gy = H * 0.8f, tug = proTug;
            float mx = W * 0.44f - tug * W * 0.04f, ex2 = W * 0.53f + tug * W * 0.07f;
            float wob = Mathf.Sin(proT * 9f) * tug * 2f;
            DrawKid(mx, gy, u, false, 1, -tug * 10f + wob);
            DrawKid(ex2, gy, u * 0.92f, true, proLook > 0.5f ? 1 : -1, tug * 14f - wob);
            // their hands, and the light already growing between them
            Vector2 hm = new Vector2(mx + u * 0.3f, gy - u * 0.45f), he = new Vector2(ex2 - u * 0.28f, gy - u * 0.45f);
            float steps = 10;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(hm, he, i / steps);
                Fill(new Rect(p.x - 3, p.y - 3 + Mathf.Sin(i * 0.9f + proT * 6) * tug * 3, 6, 6), Art.A(Pal.Skin, a));
            }
            Vector2 mid = (hm + he) / 2;
            float g = (0.25f + 0.25f * Mathf.Sin(proT * 4)) * (0.4f + tug);
            DrawSprite(new Rect(mid.x - u * 0.6f, mid.y - u * 0.6f, u * 1.2f, u * 1.2f), Art.Glow, new Color(1f, 0.9f, 0.8f, g * a));
            Label(new Rect(0, H * 0.04f, W, H * 0.05f), "press ENTER to skip", sSmall, new Color(1, 1, 1, 0.25f * a), false);
        }

        // ------------------------------------------------------------------ ending: the end card
        Texture2D endSky;
        static Texture2D MakeSky()
        {
            var t = new Texture2D(1, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Color ground = new Color(0.07f, 0.05f, 0.1f), dawn = new Color(1f, 0.72f, 0.48f), dusk = new Color(0.42f, 0.24f, 0.5f), night = new Color(0.05f, 0.04f, 0.13f);
            for (int y = 0; y < 256; y++)
            {
                float v = y / 255f;   // 0 = bottom of the screen
                Color c = v < 0.3f ? Color.Lerp(ground, Color.Lerp(ground, dawn, 0.25f), v / 0.3f)
                        : v < 0.32f ? dawn
                        : v < 0.6f ? Color.Lerp(dawn, dusk, (v - 0.32f) / 0.28f)
                        : Color.Lerp(dusk, night, (v - 0.6f) / 0.4f);
                t.SetPixel(0, y, c);
            }
            t.Apply();
            return t;
        }

        void LoadEndArt()
        {
            if (minaWalk != null) return;
            minaWalk = new Texture2D[8]; eliWalk = new Texture2D[8];
            for (int i = 0; i < 8; i++)
            {
                minaWalk[i] = Resources.Load<Texture2D>("Sprites/Mina/walk" + i);
                eliWalk[i] = Resources.Load<Texture2D>("Sprites/Eli/walk" + i);
            }
            minaIdle = Resources.Load<Texture2D>("Sprites/Mina/idle"); eliIdle = Resources.Load<Texture2D>("Sprites/Eli/idle");
        }

        static void DrawKidTex(Texture2D tex, float cx, float footY, float h, bool flip, Color c, bool reflect = false)
        {
            if (tex == null || c.a <= 0.001f) return;
            float w = h * tex.width / tex.height;
            var o = GUI.color; GUI.color = c;
            if (!reflect) GUI.DrawTextureWithTexCoords(new Rect(cx - w / 2, footY - h, w, h), tex, flip ? new Rect(1, 0, -1, 1) : new Rect(0, 0, 1, 1));
            else GUI.DrawTextureWithTexCoords(new Rect(cx - w / 2, footY, w, h), tex, flip ? new Rect(1, 1, -1, -1) : new Rect(0, 1, 1, -1));
            GUI.color = o;
        }

        void DrawEndCard(float W, float H)
        {
            LoadEndArt();
            if (endSky == null) endSky = MakeSky();
            float a = endCard, horizon = H * 0.68f;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, a); GUI.DrawTexture(new Rect(0, 0, W, H), endSky); GUI.color = old;
            // stars, twinkling
            var rnd = new System.Random(7);
            for (int i = 0; i < 90; i++)
            {
                float sx = (float)rnd.NextDouble() * W, sy = (float)rnd.NextDouble() * horizon * 0.75f;
                float tw = 0.35f + 0.65f * Mathf.Abs(Mathf.Sin(Time.time * (0.6f + (float)rnd.NextDouble() * 1.5f) + i));
                float s = 1 + (float)rnd.NextDouble() * 2f;
                Fill(new Rect(sx, sy, s, s), new Color(1, 0.95f, 0.9f, a * tw * (1 - sy / horizon) * 0.9f));
            }
            // the sun coming up where the two worlds met
            DrawSprite(new Rect(W / 2 - H * 0.6f, horizon - H * 0.45f, H * 1.2f, H * 0.9f), Art.Glow, new Color(1f, 0.78f, 0.55f, a * 0.55f));
            Fill(new Rect(0, horizon, W, Mathf.Max(1, H / 540f)), new Color(1f, 0.9f, 0.75f, a * 0.7f));

            // the two of them walk in from either side and meet in the middle
            float h = H * 0.32f, foot = horizon + H * 0.07f;
            Color kc = new Color(1, 1, 1, a), rc = new Color(0.85f, 0.75f, 1f, a * 0.22f);
            float hugH = h * 1.05f;
            // warm light behind them once they are together
            if (endHands > 0)
            {
                float p = 0.85f + 0.15f * Mathf.Sin(Time.time * 2.2f);
                DrawSprite(new Rect(W / 2 - h * 0.6f * p, foot - h * 0.55f - h * 0.6f * p, h * 1.2f * p, h * 1.2f * p), Art.Glow, new Color(1f, 0.9f, 0.75f, a * endHands * 0.45f));
            }
            if (endHug < 0)
            {
                // Eli walks in from the left, Mina from the right, and they stop where the reunion begins
                float k = endWalk, wh = hugH * 0.92f;
                float ex = Mathf.Lerp(W * 0.08f, W / 2 - hugH * 0.35f, k), mx = Mathf.Lerp(W * 0.92f, W / 2 + hugH * 0.36f, k);
                int f = Mathf.FloorToInt(Time.time * 9f) % 8;
                var mt = k < 1 ? minaWalk[f] : minaIdle; var et = k < 1 ? eliWalk[(f + 4) % 8] : eliIdle;
                DrawKidTex(et, ex, foot, wh, false, rc, true);
                DrawKidTex(mt, mx, foot, wh, true, rc, true);
                DrawKidTex(et, ex, foot, wh, false, kc);
                DrawKidTex(mt, mx, foot, wh, true, kc);
            }
            else
            {
                if (hugTex == null) { hugTex = new Texture2D[15]; for (int i = 0; i < 15; i++) hugTex[i] = Resources.Load<Texture2D>("Sprites/Hug/hug" + i.ToString("00")); }
                int fr = endHug == 8 ? 8 + Mathf.FloorToInt(Time.time / 0.32f) % 4 : Mathf.Clamp(endHug, 0, 14);   // 8..11 is the held hug, looping
                DrawKidTex(hugTex[fr], W / 2, foot, hugH, false, rc, true);
                DrawKidTex(hugTex[fr], W / 2, foot, hugH, false, kc);
            }

            // the last lines, then the title
            float la = 1 - creditsA;
            Color ink = new Color(1f, 0.94f, 0.86f);
            // the whole last conversation, written in the sky as it is spoken (no subtitles below)
            Color inkE = new Color(0.78f, 0.88f, 1f);
            Label(new Rect(0, H * 0.12f, W, H * 0.075f), "I thought you let go.", sSerif, Art.A(inkE, endE1 * la), true);
            Label(new Rect(0, H * 0.195f, W, H * 0.075f), "I didn't let go.", sSerif, Art.A(ink, endA1 * la), true);
            Label(new Rect(0, H * 0.27f, W, H * 0.075f), "I just moved the other way.", sSerif, Art.A(ink, endA2 * la), true);
            Label(new Rect(0, H * 0.345f, W, H * 0.075f), "...So did I.", sSerif, Art.A(inkE, endE4 * la), true);
            Label(new Rect(0, H * 0.43f, W, H * 0.06f), "Two pairs of shoes by the front door. Both of them dry.", sSmall, Art.A(ink, endA3 * la * 0.85f), true);
            if (creditsA > 0)
            {
                float ty = Mathf.Lerp(H * 0.2f, H * 0.13f, resultsA);
                Label(new Rect(0, ty - H * 0.07f, W, H * 0.14f), "MIRROR RUN", sSerifBig, Art.A(ink, creditsA), true);
                Label(new Rect(0, ty + H * 0.06f, W, H * 0.05f), "thank you for playing", sSerif, Art.A(ink, creditsA * 0.8f * Mathf.Clamp01(1 - resultsA * 4f)), true);
            }
        }

        void DrawResults(float W, float H)
        {
            float a = resultsA;
            float pw = Mathf.Min(W * 0.62f, H * 1.1f), ph = H * 0.24f;
            Rect p = new Rect(W / 2 - pw / 2, H * 0.21f, pw, ph);
            Fill(p, new Color(0.04f, 0.03f, 0.08f, 0.6f * a));
            Fill(new Rect(p.x, p.y, pw, 2), new Color(1f, 0.82f, 0.55f, 0.8f * a));
            Fill(new Rect(p.x, p.yMax - 2, pw, 2), new Color(0.7f, 0.6f, 1f, 0.8f * a));
            Label(new Rect(p.x, p.y + ph * 0.06f, pw, ph * 0.18f), "TOGETHER AGAIN", sHudC, new Color(1f, 0.85f, 0.6f, a), false);
            string[] k = { "TIME", "FALLS", "MEMORIES" };
            string[] v = { Time2(finalTime), deaths.ToString(), shardsGot.Count + " / " + totalShards };
            for (int i = 0; i < 3; i++)
            {
                float cx = p.x + pw * (i + 0.5f) / 3f;
                Label(new Rect(cx - pw / 6, p.y + ph * 0.3f, pw / 3, ph * 0.14f), k[i], sSmall, new Color(1, 1, 1, 0.55f * a), false);
                Label(new Rect(cx - pw / 6, p.y + ph * 0.44f, pw / 3, ph * 0.24f), v[i], sMid, new Color(1, 1, 1, a), false);
            }
            string best = "best  " + Time2(bestTime) + (shardsGot.Count < totalShards ? "      ·      find every memory to see what they kept" : "");
            Label(new Rect(p.x, p.y + ph * 0.74f, pw, ph * 0.18f), best, sSmall, new Color(0.85f, 0.8f, 1f, 0.8f * a), false);
            float blink = 0.6f + 0.4f * Mathf.Sin(Time.time * 2.5f);
            Label(new Rect(0, H * 0.93f, W, H * 0.05f), "R   play again          ESC   quit", sSmall, new Color(1, 1, 1, a * blink), true);
        }

        static string Time2(float t) => string.Format("{0}:{1:00}.{2:0}", (int)(t / 60), (int)(t % 60), (int)(t * 10 % 10));

        void OnGUI()
        {
            Styles();
            float W = Screen.width, H = Screen.height, mid = H / 2f;

            // HUD
            if (st == St.Play || st == St.Win || st == St.Dead)
            {
                Color hud = L.scene == "crack" ? new Color(1f, 0.92f, 0.88f, 0.8f) : new Color(0.25f, 0.12f, 0.08f, 0.75f);
                Label(new Rect(18, 12, 600, 40), (li + 1) + " · " + L.name, sHud, hud, false);
                var rs = new GUIStyle(sHud) { alignment = TextAnchor.UpperRight };
                Label(new Rect(W - 618, 12, 600, 40), Time2(runTime) + "     falls " + deaths + "     memories " + shardsGot.Count + "/" + totalShards, rs, hud, false);

                float ba = bannerT < 0.5f ? bannerT / 0.5f : Mathf.Clamp01(1 - (bannerT - 2.2f) / 0.8f);
                Label(new Rect(0, H * 0.12f, W, H * 0.1f), bannerText, sMid, Art.A(L.scene == "crack" ? new Color(1f, 0.92f, 0.88f) : new Color(0.3f, 0.13f, 0.08f), ba));

                if (!string.IsNullOrEmpty(L.help) && levelDeaths >= 2)
                {
                    float pa = 0.75f + 0.25f * Mathf.Sin(Time.time * 3f);
                    float w = Mathf.Min(W * 0.9f, sSmall.CalcSize(new GUIContent(L.help)).x + 50);
                    Fill(new Rect(W / 2 - w / 2, H * 0.895f, w, H * 0.065f), new Color(0, 0, 0, 0.55f));
                    Label(new Rect(0, H * 0.9f, W, H * 0.06f), L.help, sSmall, new Color(1f, 0.92f, 0.6f, pa));
                }
                else if (!string.IsNullOrEmpty(L.hint))
                {
                    float ha = Mathf.Clamp01(hintA * 1.5f) * Mathf.Clamp01(bannerT - 0.4f);
                    Label(new Rect(0, H * 0.9f, W, H * 0.06f), L.hint, sSmall, new Color(0.75f, 0.9f, 1f, ha));
                }
            }

            // Title: the title and its reflection across the seam
            if (titleA > 0.001f && (st == St.Title || st == St.Play))
            {
                // Title sits in the sky, above the rooftops, so nothing in the level covers it.
                // the slam: the title lands big and settles
                var mSlam = GUI.matrix;
                float sc = 1f + 0.9f * titleSlam * titleSlam;
                GUIUtility.ScaleAroundPivot(new Vector2(sc, sc), new Vector2(W / 2, mid - H * 0.33f));
                // thick dark outline, then the cream fill: readable over any sky
                Rect tr = new Rect(0, mid - H * 0.40f, W, H * 0.14f);
                float o = Mathf.Max(2f, H / 260f);
                for (int ox = -2; ox <= 2; ox++) for (int oy = -2; oy <= 2; oy++)
                    if (ox != 0 || oy != 0) Label(new Rect(tr.x + ox * o, tr.y + oy * o, tr.width, tr.height), "MIRROR RUN", sBig, new Color(0.25f, 0.08f, 0.14f, titleA * 0.85f), false);
                Label(tr, "MIRROR RUN", sBig, new Color(1f, 0.93f, 0.8f, titleA), false);
                GUI.matrix = mSlam;
                var m = GUI.matrix;
                GUIUtility.ScaleAroundPivot(new Vector2(1, -1), new Vector2(W / 2, mid));
                Label(new Rect(0, mid - H * 0.40f, W, H * 0.14f), "MIRROR RUN", sBig, new Color(0.45f, 0.85f, 1f, titleA * 0.35f), false);
                GUI.matrix = m;
                Label(new Rect(0, mid - H * 0.27f, W, H * 0.06f), "two worlds  ·  one pair of hands", sSerif, new Color(1f, 0.93f, 0.82f, titleA * 0.95f));
                float blink = 0.55f + 0.45f * Mathf.Sin(Time.time * 3);
                Label(new Rect(0, H * 0.925f, W, H * 0.05f), "press any key to begin", sSmall, new Color(0.85f, 0.92f, 1f, titleA * blink));
            }

            // Intro curtains (the world splits open)
            if (st == St.Intro || split < 1)
            {
                float k = split;
                Fill(new Rect(0, -k * mid, W, mid + 1), Color.black);
                Fill(new Rect(0, mid + k * mid, W, mid + 1), Color.black);
            }

            if (prologue) DrawPrologue(W, H);

            Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, fade));
            Fill(new Rect(0, 0, W, H), new Color(flashCol.r, flashCol.g, flashCol.b, flash * 0.85f));

            // Memory interlude
            if (interLines != null)
            {
                Fill(new Rect(0, 0, W, H), Color.black);
                float a = Mathf.Clamp01(interT / 1f) * Mathf.Clamp01((7.5f - interT) / 0.5f);
                // two lights drifting closer with every memory
                float gap = Mathf.Lerp(0.32f, 0.04f, interIdx / 3f) * W;
                float dy = Mathf.Sin(Time.time * 1.3f) * 4;
                var old = GUI.color;
                GUI.color = Art.A(Pal.MinaAccent, a * 0.9f); GUI.DrawTexture(new Rect(W / 2 - gap / 2 - 9, H * 0.36f + dy, 18, 18), Art.Circle.texture);
                GUI.color = Art.A(Pal.EliAccent, a * 0.9f); GUI.DrawTexture(new Rect(W / 2 + gap / 2 - 9, H * 0.36f - dy, 18, 18), Art.Circle.texture);
                GUI.color = old;
                for (int i = 0; i < interLines.Length; i++)
                {
                    float la = Mathf.Clamp01((interT - 0.4f - i * 1.4f) / 1f) * a;
                    Label(new Rect(0, H * 0.48f + i * H * 0.07f, W, H * 0.07f), interLines[i], sMid, new Color(1, 0.95f, 0.9f, la), false);
                }
                if (interT > 1.6f) Label(new Rect(0, H * 0.88f, W, H * 0.05f), "press any key", sSmall, new Color(1, 1, 1, 0.3f * a), false);
            }

            // Ending: the end card, then the results
            if ((st == St.Ending || st == St.Results) && endCard > 0.001f) DrawEndCard(W, H);

            // cinematic letterbox for the opening and the ending; it slides away when play begins
            if (Event.current.type == EventType.Repaint)
                bars = Mathf.MoveTowards(bars, (cine || st == St.Ending) ? 1 : 0, Time.unscaledDeltaTime * 1.4f);
            float bh = H * 0.1f * Mathf.SmoothStep(0, 1, bars);
            if (bh > 0.5f) { Fill(new Rect(0, 0, W, bh), Color.black); Fill(new Rect(0, H - bh, W, bh + 1), Color.black); }
            if (cine) Label(new Rect(W - 260, bh * 0.5f - 15, 240, 30), "ENTER  skip", sSmall, new Color(1, 1, 1, 0.35f * bars), false);
            if (st == St.Results) DrawResults(W, H);

            DrawExtrasHUD(W, H);
            DrawSubtitle(W, H);

            if (paused)
            {
                Fill(new Rect(0, 0, W, H), new Color(0, 0, 0, 0.6f));
                Label(new Rect(0, H * 0.35f, W, H * 0.1f), "PAUSED", sMid, Color.white);
                Label(new Rect(0, H * 0.48f, W, H * 0.06f), "← → / A D  move     SPACE / W  jump     SHIFT / X  dash     R  restart", sSmall, Color.white);
                Label(new Rect(0, H * 0.56f, W, H * 0.06f), "ESC  resume        Q  quit", sSmall, new Color(1, 1, 1, 0.7f));
            }
        }
    }

    // Tiny pooled particle system (no ParticleSystem assets needed).
    public class Fx
    {
        class P { public SpriteRenderer sr; public Vector3 pos, vel; public float life, max, size, grav; public Color col; public bool on, stretch; }
        readonly List<P> ps = new List<P>();
        int next;

        public Fx(Transform parent)
        {
            for (int i = 0; i < 500; i++)
            {
                var sr = Art.Quad("p", parent, Art.Glow, Color.clear, Vector2.zero, Vector2.one, 35, true);
                sr.gameObject.SetActive(false);
                ps.Add(new P { sr = sr });
            }
        }

        P Get()
        {
            var p = ps[next]; next = (next + 1) % ps.Count;
            p.on = true; p.sr.gameObject.SetActive(true); p.stretch = false;
            return p;
        }

        void Spawn(Vector3 pos, Vector3 vel, float life, float size, Color c, float grav, Sprite s, bool add, int order = 35)
        {
            var p = Get();
            p.pos = pos; p.vel = vel; p.life = p.max = life; p.size = size; p.col = c; p.grav = grav;
            p.sr.sprite = s; p.sr.sharedMaterial = add ? Art.AddMat : Art.SpriteMat; p.sr.sortingOrder = order;
        }

        public void Burst(Vector3 pos, Color c, int n, float speed, float size)
        {
            for (int i = 0; i < n; i++)
            {
                Vector2 d = Random.insideUnitCircle.normalized * Random.Range(0.3f, 1f) * speed;
                Spawn(pos, d, Random.Range(0.4f, 0.9f), size * Random.Range(1.5f, 4f), c, 0, Art.Glow, true);
            }
        }

        public void Spark(Vector3 pos, Color c)
        {
            Spawn(pos, Random.insideUnitCircle * 2.5f, Random.Range(0.3f, 0.7f), Random.Range(0.25f, 0.5f), c, 0, Art.Glow, true);
        }

        public void Dust(Vector3 feet, bool eli, int n)
        {
            float g = eli ? 1 : -1;
            Color c = eli ? new Color(0.6f, 0.8f, 1f, 0.5f) : new Color(1f, 0.9f, 0.7f, 0.6f);
            for (int i = 0; i < n; i++)
                Spawn(feet, new Vector3(Random.Range(-2.5f, 2.5f), -g * Random.Range(0.3f, 1.2f)), Random.Range(0.25f, 0.45f), Random.Range(0.12f, 0.22f), c, 0, Art.Circle, false, 28);
        }

        public void Debris(Vector3 pos, Color c, bool eli)
        {
            for (int i = 0; i < 6; i++)
                Spawn(pos + (Vector3)Random.insideUnitCircle * 0.4f, new Vector3(Random.Range(-1.5f, 1.5f), eli ? Random.Range(0, 2f) : -Random.Range(0, 2f)), 0.8f, Random.Range(0.12f, 0.25f), Art.A(c, 1), eli ? 12 : -12, Art.Px, false, 8);
        }

        // A fading silhouette left behind while dashing.
        public void Afterimage(Vector3 pos, Color c)
        {
            Spawn(pos, Vector3.zero, 0.22f, 0.95f, Art.A(c, 0.55f), 0, Art.Round, true, 17);
        }

        // An expanding ring (dash, spring, crystal).
        public void Ring(Vector3 pos, Color c)
        {
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * Mathf.PI * 2;
                Spawn(pos, new Vector3(Mathf.Cos(a), Mathf.Sin(a)) * 6f, 0.28f, 0.22f, c, 0, Art.Glow, true);
            }
        }

        public void Mote(Vector3 pos, bool eli)
        {
            Color c = eli ? new Color(0.5f, 0.8f, 1f, 0.5f) : new Color(1f, 0.92f, 0.65f, 0.55f);
            Spawn(pos, new Vector3(Random.Range(-0.15f, 0.15f), eli ? Random.Range(0.15f, 0.35f) : Random.Range(0.1f, 0.3f)), Random.Range(3f, 5f), Random.Range(0.1f, 0.22f), c, 0, Art.Glow, true, -50);
        }

        public void Rain(Vector3 pos, bool eli)
        {
            // In Eli's world "down" is towards the seam, so his rain falls UP the screen.
            Spawn(pos, new Vector3(-3f, eli ? 22f : -22f), 0.6f, 0.5f, eli ? new Color(0.5f, 0.75f, 1f, 0.35f) : new Color(0.85f, 0.85f, 0.95f, 0.4f), 0, Art.Px, false, -40);
            ps[(next - 1 + ps.Count) % ps.Count].stretch = true;
        }

        public void Update(float dt)
        {
            foreach (var p in ps)
            {
                if (!p.on) continue;
                p.life -= dt;
                if (p.life <= 0) { p.on = false; p.sr.gameObject.SetActive(false); continue; }
                p.vel.y += p.grav * dt;
                p.pos += p.vel * dt;
                float k = p.life / p.max;
                var t = p.sr.transform;
                t.position = p.pos;
                if (p.stretch)
                {
                    t.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(p.vel.y, p.vel.x) * Mathf.Rad2Deg);
                    Art.Size(p.sr, new Vector2(p.size, 0.04f));
                    p.sr.color = p.col;
                    if (Mathf.Abs(p.pos.y) < 0.3f) { p.on = false; p.sr.gameObject.SetActive(false); }
                }
                else
                {
                    t.rotation = Quaternion.identity;
                    Art.Size(p.sr, Vector2.one * p.size * (0.5f + 0.5f * k));
                    p.sr.color = Art.A(p.col, p.col.a * Mathf.Min(1, k * 2f) * Mathf.Min(1, (p.max - p.life) * 8f));
                }
            }
        }
    }
}
