namespace MirrorRun
{
    // LEVEL FORMAT (for the level designer)
    // Levels are built with Map: coordinates are (x, r) where r = 0 is the floor row that touches
    // the seam and r grows AWAY from it, in BOTH worlds. Build Mina's world, then usually mirror it
    // for Eli (so pressing → moves both "forward") and change what should differ.
    //
    //   .  empty            #  solid             P  spawn            E  exit
    //   ^  spike (on floor) v  spike (hanging)   %  crumbling floor  &  memory shard
    //   S  spring           r  dash crystal (refills the dash, grows back)
    //   a b d  lever  -> opens gate A B D in the OTHER world
    //   o      lantern -> makes ghost platforms + solid in the OTHER world
    //   $      rift    -> flips the mirror: both siblings move the SAME way (one use)
    //   A gap (.) in the floor row is the void between worlds: falling in resets the level.
    //   The left/right edges are walls. Use them (and walls) to "park" one sibling while
    //   the other keeps moving: that is the core skill of the game.

    public class LevelDef
    {
        public string name, hint;
        public string help;       // shown after the player falls twice on this level
        public string talk;              // dialogue scene played when the level starts (default "L" + number)
        public string memScene;          // voice line for the memory card shown after this level
        public string scene = "door"; // background set dressing: door stairs kitchen hall roof street storm crack
        public string[] top, bottom;
        public bool storm, final;
        public float chase, chaseDelay = 3f;   // storm chase speed (tiles/s), 0 = none
        public string[] memory;   // interlude shown AFTER this level (optional)
        // On-screen tips that pop up right before a tricky spot: (x, r) in Mina's world.
        public (int x, int r, string text)[] tips;

        public int Width
        {
            get
            {
                int w = 0;
                foreach (var s in top) if (s.Length > w) w = s.Length;
                foreach (var s in bottom) if (s.Length > w) w = s.Length;
                return w;
            }
        }
        public int Height => top.Length;
    }

    // Tiny level builder: draw with boxes instead of typing long strings.
    public class Map
    {
        public readonly int W, H;
        readonly char[,] c;

        public Map(int w, int h)
        {
            W = w; H = h; c = new char[w, h];
            for (int x = 0; x < w; x++) for (int r = 0; r < h; r++) c[x, r] = '.';
        }

        public Map Box(int x0, int r0, int x1, int r1, char ch = '#')
        {
            for (int x = x0; x <= x1; x++)
                for (int r = r0; r <= r1; r++)
                    if (x >= 0 && x < W && r >= 0 && r < H) c[x, r] = ch;
            return this;
        }
        public Map Put(int x, int r, char ch) => Box(x, r, x, r, ch);
        public Map Floor() => Box(0, 0, W - 1, 0);
        public Map Pit(int x0, int x1) => Box(x0, 0, x1, 0, '.');

        public Map Mirror()
        {
            var m = new Map(W, H);
            for (int x = 0; x < W; x++) for (int r = 0; r < H; r++) m.c[W - 1 - x, r] = c[x, r];
            return m;
        }

        // Mina's world: top line first, the floor row last.
        public string[] AsTop()
        {
            var rows = new string[H];
            for (int i = 0; i < H; i++)
            {
                var s = new char[W];
                for (int x = 0; x < W; x++) s[x] = c[x, H - 1 - i];
                rows[i] = new string(s);
            }
            return rows;
        }

        // Eli's world: the floor row first.
        public string[] AsBottom()
        {
            var rows = new string[H];
            for (int i = 0; i < H; i++)
            {
                var s = new char[W];
                for (int x = 0; x < W; x++) s[x] = c[x, i];
                rows[i] = new string(s);
            }
            return rows;
        }
    }

    public static class Levels
    {
        static LevelDef Make(string name, string scene, Map mina, Map eli) =>
            new LevelDef { name = name, scene = scene, top = mina.AsTop(), bottom = eli.AsBottom() };

        public static readonly LevelDef[] All = Build();

        // The cold open: their house, the night of the storm. Not playable.
        public static readonly LevelDef Prologue = MakePrologue();
        static LevelDef MakePrologue()
        {
            var m = new Map(32, 9).Floor().Put(9, 1, 'P');
            var e = new Map(32, 9).Floor().Put(10, 1, 'P');
            var L = Make("HOME", "stairs", m, e);
            L.hint = "";
            return L;
        }

        static LevelDef[] Build()
        {
            // 1. FRONT DOOR: they move in opposite directions. A wall holds one still.
            var m1 = new Map(40, 9).Floor().Pit(21, 23)
                .Put(2, 1, 'P').Box(10, 1, 11, 1).Box(13, 1, 14, 1, '^').Box(17, 1, 18, 2).Box(26, 2, 29, 2).Put(27, 4, '&').Put(37, 1, 'E');
            var e1 = m1.Mirror().Put(12, 4, '.').Put(2, 1, '.').Box(5, 1, 5, 2).Put(6, 1, 'E');
            var L1 = Make("THE FRONT DOOR", "door", m1, e1);
            L1.memory = new[] { "Racing up the stairs at bedtime.", "She always let him win." }; L1.memScene = "mem_stairs";
            L1.hint = "Move with  [← →]  or  [A D]  -  Mina and Eli move together, in opposite directions";
            L1.tips = new[] { (7, 1, "[SPACE]  jump over the box"), (12, 1, "SPIKES!  [SPACE] jump over them"), (20, 1, "run, then [SPACE] to jump the gap"), (33, 1, "Eli waits at his door - keep going →") };

            // 2. STAIRS: a stairwell climbed with wall jumps. Mina climbs up, Eli climbs down.
            var m2 = new Map(36, 12).Floor()
                .Put(2, 1, 'P').Box(6, 1, 7, 1).Box(8, 1, 9, 2)
                .Box(13, 3, 13, 10).Box(17, 1, 17, 8).Box(18, 1, 35, 8)
                .Put(15, 7, '&').Put(33, 9, 'E');
            var e2 = m2.Mirror().Put(20, 7, '.');
            var L2 = Make("THE RACE UPSTAIRS", "stairs", m2, e2);
            L2.hint = "WALL JUMP:  jump at a wall, hold toward it, then press [SPACE] to leap off";
            L2.tips = new[] { (6, 1, "[SPACE]  hop up the steps"), (11, 1, "go under the wall, into the stairwell →") };
            L2.help = "STUCK?  In the stairwell: jump at a wall and hold toward it, press [SPACE] to leap to the other wall, hold toward that one, [SPACE] again. Zig-zag up.";
            L2.memory = new[] { "A birthday cake on the kitchen table.", "Two candles. Only one was blown out." }; L2.memScene = "mem2";

            // 3. KITCHEN: the dash. Jump, then dash over the knives; chain dashes over the sink.
            var m3 = new Map(48, 9).Floor()
                .Put(2, 1, 'P').Box(8, 1, 11, 1).Put(10, 4, '&')
                .Box(14, 1, 20, 1, '^')
                .Box(24, 1, 24, 3, 'x')
                .Pit(28, 35).Put(32, 3, 'r')
                .Put(45, 1, 'E');
            var e3 = m3.Mirror().Put(37, 4, '.');
            var L3 = Make("MUM'S KITCHEN", "kitchen", m3, e3);
            L3.memory = new[] { "Two hands drawn on a foggy window.", "One from each side." }; L3.memScene = "mem4";   // leads into the final level
            L3.hint = "DASH:  press [SHIFT] or [X] - it works in the air too";
            L3.tips = new[] { (12, 1, "[SPACE] jump, then [SHIFT] in the air to dash over the knives"), (21, 1, "[SHIFT]  dash into the crates to smash them"), (26, 1, "jump, [SHIFT] dash, touch the crystal, [SHIFT] dash again") };
            L3.help = "STUCK?  Jump first, then dash at the top of the jump. Touching the green crystal gives you another dash.";

            // 4. HALLWAY: a lever in one world opens a gate in the other.
            var m4 = new Map(44, 9).Floor()
                .Put(6, 1, 'P').Put(1, 1, 'a').Box(14, 1, 14, 8, 'B')
                .Box(20, 1, 21, 2).Put(21, 4, '&').Box(27, 1, 28, 1, '^')
                .Put(41, 1, 'E');
            var e4 = new Map(44, 9).Floor()
                .Put(37, 1, 'P').Box(28, 1, 28, 8, 'A').Put(22, 1, 'b')
                .Box(14, 1, 15, 1, '^').Put(0, 1, 'E');
            var L4 = Make("THE HALL LIGHT", "hall", m4, e4);
            L4.hint = "A lever in one world opens a gate in the other";
            L4.tips = new[] { (5, 1, "← first: pull the lever"), (12, 1, "wait here: Eli opens this gate"), (18, 1, "jump now, Eli jumps the spikes too") };
            L4.help = "TIP: go ← to pull Mina's lever. Then go →: Mina waits at her gate while Eli reaches his lever.";
            L4.memory = new[] { "Counting stars from the roof.", "He always lost count at eleven." }; L4.memScene = "mem_stars";

            // 5. ROOFTOPS: springs, dash crystals, and a bridge of light.
            var m5 = new Map(64, 11)
                .Box(0, 0, 8, 2).Put(2, 3, 'P')
                .Box(13, 0, 20, 3).Put(16, 4, 'x').Put(19, 4, 'S')
                .Box(24, 0, 30, 7).Put(27, 9, '&')
                .Put(33, 9, 'r')
                .Box(37, 0, 45, 4).Put(40, 5, 'o')
                .Box(46, 4, 55, 4, '+')
                .Box(56, 0, 63, 4).Put(61, 5, 'E');
            var e5 = m5.Mirror().Put(36, 9, '.');
            var L5 = Make("COUNTING STARS", "roof", m5, e5);
            L5.memory = new[] { "Walking home from school in the rain.", "One umbrella. She gave it to him." }; L5.memScene = "mem_rain";
            L5.hint = "Springs launch you  -  crystals give your dash back";
            L5.tips = new[] { (14, 4, "smash or jump the crate, then run over the spring"), (29, 8, "jump + SHIFT for the crystal"), (42, 5, "the lanterns light the bridge") };
            L5.help = "TIP: hit the spring and drift → onto the high roof. Light the lanterns to build the bridge.";

            // 6. STREETS: the rift. For the first time they move TOGETHER, side by side.
            var m6 = new Map(56, 9).Floor()
                .Put(0, 1, 'P').Put(2, 1, '$')
                .Box(9, 1, 10, 1, '^').Put(12, 1, 'x').Box(15, 1, 16, 2).Pit(21, 24)
                .Put(29, 1, 'S').Box(32, 4, 37, 4).Put(35, 7, '&')
                .Box(41, 1, 41, 8, 'A')
                .Pit(45, 51).Put(48, 3, 'r')
                .Put(54, 1, 'E');
            var e6 = new Map(56, 9).Floor()
                .Put(0, 1, 'P')
                .Box(8, 1, 9, 1, '^').Put(11, 1, 'x').Box(14, 1, 15, 2).Pit(20, 23)
                .Put(28, 1, 'S').Box(31, 4, 36, 4).Put(36, 5, 'a')
                .Pit(44, 50).Put(47, 3, 'r')
                .Put(53, 1, 'E');
            var L6 = Make("THE WALK HOME", "street", m6, e6);
            L6.hint = "Something here bends the mirror...";
            L6.tips = new[] { (4, 1, "now you move TOGETHER"), (38, 1, "Eli's lever opens this gate"), (43, 1, "jump + dash + crystal + dash") };
            L6.memory = new[] { "A blanket fort in the living room.", "\"If the thunder comes, don't let go.\"" }; L6.memScene = "mem3";

            // 7. THE STORM: an escape. The storm closes in from both edges. Don't stop.
            var m7 = new Map(72, 9)
                .Box(0, 0, 7, 0).Put(2, 1, 'P')
                .Box(8, 0, 15, 0, '%')
                .Box(19, 0, 24, 0).Box(22, 1, 23, 1, '^')
                .Box(25, 0, 29, 0, '%').Box(32, 0, 33, 0, '%')
                .Box(34, 0, 39, 0).Put(36, 1, 'S')
                .Box(40, 4, 47, 4).Put(44, 7, '&')
                .Put(51, 6, 'r').Box(51, 2, 52, 2, '%')
                .Box(56, 0, 63, 0, '%').Box(66, 0, 71, 0).Put(69, 1, 'E');
            var e7 = m7.Mirror().Put(27, 7, '.');
            var L7 = Make("THE THUNDER", "storm", m7, e7);
            L7.storm = true; L7.chase = 4.4f; L7.chaseDelay = 3.2f;
            L7.hint = "RUN";
            L7.help = "TIP: never stop. Spring up, then dash → twice: the crystal gives the second dash.";
            L7.tips = new[] { (4, 1, "RUN!  don't stop"), (33, 1, "spring up, then SHIFT → twice") };
            L7.memory = new[] { "Two hands drawn on a foggy window.", "One from each side." }; L7.memScene = "mem4";

            // 8. THE CRACK: the worlds are perfect mirrors now. Moving apart brings them together.
            var m8 = new Map(40, 9).Floor()
                .Put(1, 1, 'P').Box(6, 1, 7, 1, '^').Box(10, 1, 11, 2)
                .Pit(13, 16).Put(15, 3, 'r').Put(11, 5, '&')
                .Put(19, 1, 'E').Put(20, 1, 'E');
            var e8 = m8.Mirror().Put(28, 5, '.');
            var L8 = Make("THE OTHER SIDE", "crack", m8, e8);
            L8.final = true;
            L8.hint = "Touch the glowing light - then you both move the SAME way"; L8.talk = "L8";
            L8.tips = new[] { (6, 1, "[SPACE]  jump the spikes"), (12, 1, "touch the light: now you move TOGETHER") };

            // four levels: the front door, the stairs, the kitchen, and the other side (the ending)
            return new[] { L1, L2, L3, L8 };
        }
    }
}
