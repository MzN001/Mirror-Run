# MIRROR RUN: Director's Notes

Playable build: open `Assets/MirrorRun/Scenes/MirrorRun.unity` and press Play.
(Rebuild anytime: menu **Mirror Run → Build Scene + Settings**.)

---

## 1. Honest evaluation

**What's strong**
- Theme fit is excellent. Two worlds on one screen, one set of hands, and a thread that only exists *between* them. That is 20/20 territory if you say it clearly.
- The mirrored control is a real mechanic, not a gimmick. It creates puzzles on its own.
- Emotional identity: siblings, a storm, and a thread that turns into a held hand.

**What was weak (and what changed)**

| Problem in the original concept | Why it hurts | Fix in the build |
|---|---|---|
| "Mirrored movement" alone is solved by holding one key | Judges solve level 1 in 2 seconds and get bored | **Parking**: walls and screen edges stop one sibling while the other keeps moving. This is the core skill, and every level uses it. |
| Pure mirror = no challenge | If the worlds are symmetric, both siblings do the same thing | Levels are deliberately *asymmetric*; the player must "re-sync" them by parking against an edge. |
| Thread "strain" (distance limit) | Mirrored motion makes distance swing constantly, so a strain limit would feel random and unfair | **Cut.** The thread still reacts to distance (brightness, wobble, heartbeat, music) but never kills you. |
| Story risk | Story can eat gameplay time | Story lives in 4 ten-second memory cards plus the ending. Zero cutscenes in levels. |
| "Eli has reversed gravity" can be confusing | Players don't know which way is down | Eli's world is literally Mina's world flipped. They stand on two sides of the *same floor*, feet to feet, like a reflection in water. |

## 2. The pitch (one line)

> **"One pair of hands, two worlds. Every step that brings Mina home sends Eli the other way."**

## 3. Mechanics in the build

1. **Mirrored movement**: ← → moves Mina one way and Eli the opposite way.
2. **Shared jump**: one button makes both jump. A jump that saves one can kill the other (Kitchen).
3. **Parking**: edges and walls hold one sibling still, so you can re-align them. This is the "I feel smart" moment.
4. **Cross-world levers**: a lever in one world opens a gate in the *other*, colour-coded with the source world's colour.
5. **Lanterns**: light in one world reveals ghost platforms in the other, in the *other sibling's* colour. Warmth literally leaks into the cold world.
6. **The Rift**: flips the mirror so both move the *same* way for the first time. Thread turns white, music harmonises.
7. **Crumbling floor**: in the Storm, you can't stop moving. One well-timed leap clears *both* gaps.
8. **Memory shards**: 8 hidden collectibles, one per level. Collect all for a secret final line.
9. **Speedrun timer, falls counter, best time** for replayability.

## 4. Unforgettable moments (built)

1. **The split (0:02)**: they start holding hands at the seam. Lightning, a white flash, the world tears open and they slide apart. The thread stretches between them. You have control 2 seconds later.
2. **The Kitchen trap (Level 3)**: the obvious jump kills Eli under hanging knives. Push Mina into the left wall first, and the worlds line up so *one* jump clears *both* hazards.
3. **"The worlds align" (Level 6)**: touch the rift and suddenly both siblings move the same direction. A purple flash, the thread goes white, and the "together" music layer swells.
4. **One leap, two lives (Level 7)**: the floor crumbles behind you in both worlds; a single jump carries both siblings over their gaps.
5. **The ending (Level 8)**: the worlds are now perfect mirrors. The mechanic that separated them (moving opposite ways) is exactly what brings them together at the centre. The floor cracks, they reach through, the thread glows white and dissolves, and the two palettes blend into one dawn.
   *"I didn't let go. I just moved the other way."*

## 5. Levels (all verified beatable by an automated bot)

| # | Name | Teaches | Key idea |
|---|---|---|---|
| 1 | Front Door | Opposite movement | Mina parks against the door; Eli keeps walking to his exit |
| 2 | Stairs | Shared jump | Mina climbs, Eli jumps a box and a pit with the same presses |
| 3 | Kitchen | Hazards + parking | Naive jump kills Eli; park first to sync |
| 4 | Hallway | Cross-world levers | Go *backwards* first; each lever opens the other's gate |
| 5 | Rooftops | Lanterns | Sync, then jump both onto lantern ledges; ghost bridges appear |
| 6 | Streets | Rift | They move together for the first time |
| 7 | The Storm | Crumble + pressure | Don't stop; one leap saves both |
| 8 | The Crack | Final mirror | Sync at the edges, cross a perfectly mirrored gauntlet, meet in the middle |

Level format (for the level designer): see the comment at the top of `Assets/MirrorRun/Scripts/Levels.cs`. Each world is 9 lines of 32 characters, and you edit it like ASCII art.

## 6. Art direction (procedural, no imported assets)

- **Top world (Mina)**: sunset gradient (peach → gold), dark-brown floors with honey edges, warm lit windows, a sun.
- **Bottom world (Eli)**: night gradient (navy → black), slate floors with cyan edges, mostly dark windows, a moon at the *mirrored* position. The skyline is the *same* random houses, mirrored.
- **Characters**: matching raincoats in complementary colours. Mina is coral with a gold scarf and ponytail; Eli is blue with a white scarf and beanie. Squash/stretch, blinking, walk cycle and a fluttering scarf.
- **Thread**: gold at Mina's end, cyan at Eli's, white in the middle; it beats with the heart and pulses travel along it on every interaction.
- **Rain in Eli's world falls UP the screen** (his "down" is toward the seam). Players notice this.
- **Ending**: both worlds wash into one lilac-pink dawn palette.

**Artist's 3-day upgrade path:** replace the procedural sibling sprites with hand-drawn ones (keep the sizes: about 0.6 × 0.9 tiles), and draw one interior background per level (front door, stairs, kitchen…). Everything else can stay procedural.

## 7. Audio (synthesised in `Synth.cs`)

- **Mina's theme**: bright pluck melody in C major pentatonic, 80 bpm, 24 s loop.
- **Eli's theme**: *the same melody played backwards*, an octave lower, soft with echo. Both loops always play in sync and harmonise.
- **Together layer**: high shimmer pad that fades in as the siblings get closer, when the rift aligns them, and at full volume in the ending.
- **Heartbeat**: faster and louder the closer they are.
- SFX: two-register jumps (Mina high, Eli low: same "voice", opposite pitch), lever chime, lantern shimmer, gate rumble, rift reverse-swell, thread pulse, crumble crackle, thunder, rain.

**Audio person's upgrade path:** record the melody on a real instrument (piano/music box for Mina, the reversed version on cello for Eli) and drop the clips into `Synth.MusicTop/MusicBot`.

## 8. Controls

← → / A D move · Space / W / ↑ jump · R restart level · Esc pause · **F2 skip level (demo safety)**

## 9. Three-day plan (the build already covers the "MUST" list)

**MUST (done):** core movement, mirror, jump, parking, 8 levels, hazards, levers/gates, lanterns, rift, crumble, death/restart, win flow, intro, memories, ending, results screen, audio.

| | Day 1 | Day 2 | Day 3 |
|---|---|---|---|
| Programmer 1 | Learn the code; tune feel constants in `Sim.cs` | Controller support polish, screen-shake/feel tuning | Bug bash, build |
| Programmer 2 | Build pipeline (Windows .exe), test on 2 PCs | Level select / chapter replay (optional) | Bug bash, final build, backup build on a USB stick |
| Level designer | Playtest every level with 3 outsiders; note where they stall | Tune timings; maybe one bonus level | Freeze levels at noon |
| Artist | Hand-drawn siblings (idle/walk/jump) | One background per level | Title card, itch.io page art |
| Audio/writer | Record real melody (forward + reversed) | Replace SFX that sound cheap | Pitch script rehearsals |

**Optional:** level select, hand-drawn art, extra levels, controller rumble.
**Cut first if behind:** extra art → extra SFX → level select. **Never cut:** the intro split, the ending, stability.

**Final checklist:** play all 8 levels start-to-finish on the demo laptop · fullscreen at 1920×1080 and 1366×768 · audio levels with laptop speakers · no console errors · F2 skip works · build runs from a folder without Unity installed · a backup build exists.

## 10. Judge strategy

| Category | Strength | Show it by |
|---|---|---|
| Gameplay 30 | One input, two outcomes; parking puzzles; fast 0.75 s restarts | Let the judge play Level 3: they die once, then get the "aha" |
| Theme 20 | Literally two parallel worlds, mirrored, sharing one floor | Point at the flipped skyline, upward rain and reversed melody |
| Creativity 15 | Reversed melody, cross-world colour bleed, rift | Play the rift moment live |
| Art & Audio 15 | Cohesive warm/cold palette, adaptive music | Turn the sound UP |
| Technical 10 | Deterministic sim, no physics jank, bot-verified levels | Mention "every level is verified by an automated solver" |
| Presentation 10 | Strong opening and ending | Follow the demo plan below |

**Live demo (3 min):** title split (10 s) → Level 1 (10 s) → Level 3: die once on purpose, then solve (40 s) → F2 to Level 6, the rift (30 s) → F2 to Level 8, the ending (60 s).

**60-second pitch:**
> "During a storm, Mina and Eli were holding hands. Lightning split their world in two.
> Now they live on opposite sides of the same floor, one in a golden afternoon and one in a cold night, and you control both of them with one set of keys. But they move in opposite directions.
> Every step that brings Mina home takes Eli the other way. To save them both, you use walls and edges to bring them back in sync, light lanterns that reach across worlds, and pull levers that open gates on the other side.
> Even the music is mirrored: Eli's theme is Mina's played backwards. When they get close, the two songs become one.
> And at the end, the mechanic that tore them apart is exactly what brings them back together.
> *I didn't let go. I just moved the other way.*"
