namespace MirrorRun
{
    // LEVEL FORMAT (for the level designer)
    // Each world is 9 rows x 32 columns, written exactly as it looks on screen.
    //   top    = Mina's world. The LAST row touches the seam (her floor).
    //   bottom = Eli's world.  The FIRST row touches the seam (his floor, he walks upside-down).
    //
    //   .  empty            #  solid             P  spawn            E  exit
    //   ^  spike (on floor) v  spike (hanging)   %  crumbling floor  &  memory shard
    //   a b d  lever  -> opens gate A B D in the OTHER world
    //   o      lantern -> makes ghost platforms + solid in the OTHER world
    //   $      rift    -> flips the mirror: both siblings move the SAME way (one use)
    //   A gap (.) in the seam row is the void between worlds: falling in resets the level.
    //   The left/right screen edges are walls. Use them (and walls) to "park" one sibling
    //   while the other keeps moving: that is the core skill of the game.

    public class LevelDef
    {
        public const int W = 32;
        public string name, hint;
        public string help;       // shown after the player falls twice on this level
        public string scene = "door"; // background set dressing: door stairs kitchen hall roof street storm crack
        public string[] top, bottom;
        public bool storm, final;
        public string[] memory;   // interlude shown AFTER this level (optional)
    }

    public static class Levels
    {
        public static readonly LevelDef[] All =
        {
            // 1. FRONT DOOR: they move in opposite directions. Walls hold one still.
            new LevelDef {
                name = "FRONT DOOR", scene = "door",
                hint = "← →  or  A D   -   one pair of hands, two worlds",
                top = new[] {
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "........&.....#.................",
                    "..............#.................",
                    "..P..........E#.................",
                    "################################",
                },
                bottom = new[] {
                    "################################",
                    ".........#E..................P..",
                    ".........#......................",
                    ".........#......................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                },
            },
            // 2. STAIRS: one jump button, two jumps.
            new LevelDef {
                name = "STAIRS", scene = "stairs",
                hint = "SPACE / W / ↑  to jump   -   they always jump together",
                top = new[] {
                    "................................",
                    "................................",
                    "............&...................",
                    "................................",
                    "................................",
                    "...........##..............#....",
                    ".........######............#....",
                    "..P.....########..........E#....",
                    "################################",
                },
                bottom = new[] {
                    "#############..#################",
                    "....#E..............##.......P..",
                    "....#...............##..........",
                    "....#...........................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                },
                memory = new[] { "Two pairs of shoes by the front door.", "One pair is still wet from the rain." },
            },
            // 3. KITCHEN: a jump that saves Mina kills Eli. Line them up first.
            new LevelDef {
                name = "KITCHEN", scene = "kitchen",
                hint = "Careful: when Mina jumps, Eli jumps too",
                help = "TIP: hold ← first. Mina waits at the wall while Eli walks away from the knives. Then go → and jump.",
                top = new[] {
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "........................&.......",
                    "................................",
                    "..P..........^^^...............E",
                    "################################",
                },
                bottom = new[] {
                    "################################",
                    "E...................P...........",
                    "................................",
                    "......vvvvvvvvvv................",
                    ".....############...............",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                },
            },
            // 4. HALLWAY: a lever in one world opens a gate in the other.
            new LevelDef {
                name = "HALLWAY", scene = "hall",
                hint = "A lever in one world opens a gate in the other",
                help = "TIP: go ← first. Mina pulls her lever, then Eli reaches his. Then go →.",
                top = new[] {
                    "............B...................",
                    "............B...................",
                    "............B...................",
                    "............B...................",
                    "............B...................",
                    "............B...............&...",
                    "............B...................",
                    ".a....P.....B.....^^...........E",
                    "################################",
                },
                bottom = new[] {
                    "################################",
                    "E...........^^..P.....A...b.....",
                    "......................A.........",
                    "......................A.........",
                    "......................A.........",
                    "......................A.........",
                    "......................A.........",
                    "......................A.........",
                    "......................A.........",
                },
                memory = new[] { "A birthday cake on the kitchen table.", "Two candles. Only one was blown out." },
            },
            // 5. ROOFTOPS: lanterns light the path in the other world.
            new LevelDef {
                name = "ROOFTOPS", scene = "roof",
                hint = "Light a lantern to reveal the other's path",
                help = "TIP: hold ← until both stop at the edges. Now they mirror each other perfectly. Jump onto the lantern ledges together.",
                top = new[] {
                    "................................",
                    "....................&...........",
                    "............................E...",
                    "........................########",
                    "................................",
                    "........o...........++..........",
                    ".......###......................",
                    "..P............+++..............",
                    "##############............######",
                },
                bottom = new[] {
                    "######............##############",
                    "..............+++..........P....",
                    "......................###.......",
                    "..........++...........o........",
                    "................................",
                    "########........................",
                    "...E............................",
                    "................................",
                    "................................",
                },
            },
            // 6. STREETS: the rift. For the first time they move TOGETHER.
            new LevelDef {
                name = "STREETS", scene = "street",
                hint = "Something here bends the mirror...",
                top = new[] {
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "..............&.................",
                    "................................",
                    "................................",
                    "...P....$...........a....^^....E",
                    "################################",
                },
                bottom = new[] {
                    "################################",
                    "..........P..^^...A............E",
                    "..................A.............",
                    "..................A.............",
                    "..................A.............",
                    "..................A.............",
                    "..................A.............",
                    "..................A.............",
                    "..................A.............",
                },
                memory = new[] { "A blanket fort in the living room.", "\"If the thunder comes, don't let go.\"" },
            },
            // 7. THE STORM: the floor crumbles. Don't stop. One leap can save both.
            new LevelDef {
                name = "THE STORM", scene = "storm",
                hint = "Don't stop running",
                storm = true,
                top = new[] {
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    ".................&..............",
                    "................................",
                    "................................",
                    "..P...........................E.",
                    "#####%%%%%%%..%%%%%%..%%%%%#####",
                },
                bottom = new[] {
                    "#####%%%%%..%%%%%%%..%%%%%%#####",
                    ".E...........................P..",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                },
                memory = new[] { "Two hands drawn on a foggy window.", "One from each side." },
            },
            // 8. THE CRACK: the worlds are perfect mirrors now. Moving apart brings them together.
            new LevelDef {
                name = "THE CRACK", scene = "crack",
                hint = "",
                help = "TIP: hold ← until both stop at the edges. Then they move as perfect mirrors.",
                final = true,
                top = new[] {
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "...........&....................",
                    "................................",
                    "...........#....................",
                    ".P....^^...#...EE...............",
                    "################################",
                },
                bottom = new[] {
                    "################################",
                    "...............EE...#...^^...P..",
                    "....................#...........",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                    "................................",
                },
            },
        };
    }
}
