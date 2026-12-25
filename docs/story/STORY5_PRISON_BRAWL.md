# STORY5: Prison Brawl and Non-Lethal Defeat

Branch `STORY_MODE` · starting HEAD `9cd7ead` · `.phase-story`: `last_completed=STORY5`, `next_expected=STORY6`.

Characters on foot can now fight unarmed. The first fight is with Dray, a prisoner who wants a cut of Adam's trades. Adam can win or lose it. Losing costs him nothing but the walk back: he comes to in his own cell. There are no weapons, no guard combat, no arrest and no escape here, and no door behaves differently.

## Controls

These work **only while a fight is running**. The rest of the time the same buttons do nothing, as before.

| Input | Action |
|---|---|
| Left mouse or `J` | Punch. A second punch soon after a jab is a cross |
| `F` or `K` | Kick. Slower, longer reach, breaks a guard; knocks a staggered fighter down |
| Hold right mouse or `L` | Block (Adam can still step, slowly) |
| `W A S D` | Step. No running or jumping in a fight |
| Mouse | Look. Adam squares up to Dray while Dray is near and in view; turning away turns him away |
| `V` | First or third person. The choice is kept after the fight |
| Walk about 9 m away, or `R` | Break the fight off. No result is recorded |
| `E` | Nothing during a fight |

A fight switches to a closer third-person view and switches back afterwards. The screen shows both health bars and names each strike Dray winds up.

## The encounter: "Dray's Toll"

1. It opens when "Everything Has a Price" is complete, with either the shim or the diversion. Until then Dray is the ordinary background prisoner at the newsfeed screen (`npc.prisoner.common_screen`, placed there in STORY2). No character was added.
2. Press E: he demands payment. Adam can refuse and fight, or walk away. Walking away changes nothing.
3. **Win:** Dray goes down, gets up after a few seconds, drops the toll and walks back to the screen.
4. **Loss:** Adam goes down, the view fades to black, and he comes to in cell A-3 at full health.
5. **Either result completes the objective.** Nothing later can depend on being good at fighting. Rematches are optional and unlimited; the flags remember whether Adam has ever won and ever lost.
6. Kell, Vasko, Sergeant Reyes and Warden Hollis each mention the result once per visit, with different lines for a win and a loss. Then their earlier conversations continue. Dray's own greeting changes too.

The result is saved at the knockout, before the fade, so closing the game there loses nothing. A fight in progress is never saved.

## Combat rules

| Strike | Windup / active / recovery (s) | Reach (m) | Damage | Notes |
|---|---|---:|---:|---|
| Jab | 0.20 / 0.10 / 0.24 | 1.25 | 7 | |
| Cross | 0.26 / 0.10 / 0.34 | 1.25 | 10 | Follows a jab |
| Kick | 0.46 / 0.12 / 0.50 | 1.55 | 13 | Breaks a guard |
| Dray's jab | 0.42 / 0.10 / 0.45 | 1.25 | 8 | |
| Dray's hook | 0.80 / 0.12 / 0.70 | 1.30 | 17 | Not interrupted by a light hit |
| Dray's kick | 0.70 / 0.12 / 0.75 | 1.55 | 13 | Breaks a guard; not interrupted by a light hit |

* A strike connects only during its active time, within reach, within 32° to 45° of the attacker's facing, on the same level, and with nothing solid in between.
* Each strike remembers whom it has hit, so it damages a target **once**, at any frame rate.
* A block facing the strike lets 15% of the damage through and can never finish anyone. It does not cover the back.
* Hits also cost balance. Losing too much of it staggers; a kick on a staggered fighter knocks him down. Nobody can be hit on the floor or in the half second after getting up.
* Zero health is incapacitation, never death.
* A press up to 0.30 s early is kept and used as soon as possible.

## Architecture

| File | Role | Knows about the prison? |
|---|---|---|
| `MeleeCombat.cs` | Strikes, one fighter's state, hit resolution between fighters, the computer opponent, state-to-animation mapping | No |
| `CharacterActionClips.cs` | Cuts from clips, retargeting between Mixamo skeletons by bone name, the clip library | No |
| `MeleeEncounter.cs` | One fight between the player and any `OnFootCharacter` in any `IInteriorEnvironment`; player control rules; `DefeatRecovery` | No |
| `StoryBrawl.cs` | Dray, the objective, dialogue, saved result | Yes |
| `RoguelancerGame.StoryFight.cs` | Input, camera, HUD, recovery target, walkthrough | Yes |

* The rules decide the timing and the clip is stretched to fit, so a missing or replaced animation never changes a fight.
* Opponents move through the same collision as the player, and their footprint moves with them.
* Clips are retargeted once per character model into ordinary clips on that model's own bones. Sampling, rendering and GPU skinning are unchanged. Adam, SWAT and Alex can all use the same eight files.
* `CharacterAnimationController` gained one optional action on top of walking and idling. `PlayerCharacter` gained a speed scale and a collision-checked push. `CharacterCamera` gained a follow distance and a shoulder offset. The defaults leave ordinary movement and the station bay as they were.
* **For recapture (STORY7):** `DefeatRecovery` takes the function that moves the player and the text to show. It does not know why he lost or where he goes.

### Saves

The schema stays at version 1. New data is the objective `story5.objective.drays_toll` and the flags `story5.flag.beat_dray` and `story5.flag.beaten_by_dray`. STORY4 saves load without repair. The open-world save is untouched.

## Animations

Built by `tools/story/Build-CombatClips.ps1` from the owner's `ALEX\` and `SWAT\` FBX folders, which are only read. The output is skeleton-only (78 to 212 KB each) in `Content/Characters/Combat/Animations/`. It is **git-ignored**, like every other character file, so a fresh checkout has to run the script. Without the files, fights still work but show no combat animation.

| Use | Source clip |
|---|---|
| Jab, cross, hook | `ALEX\Punching`, `Punching2`, `Hook Punch` |
| Kick | `ALEX\Kicking (1)` |
| Block | `SWAT\Center Block` |
| Hit reaction | `ALEX\Receive Uppercut To The Face` |
| Stagger | `ALEX\Taking Punch` |
| Knockdown, knockout | `ALEX\Death From Right` |
| Getting up | **Substitute:** the knockdown, played backwards |
| Fighting stance | **Substitute:** the settled guard at the end of `Taking Punch` |

### Missing, for the owner to obtain

In order of how much they would help. All from Mixamo, any character, "Without Skin" is enough:

1. **Getting up** from the back or side (for example "Getting Up", "Stand Up").
2. **Fighting idle** (for example "Fighting Idle", "Boxing Idle").
3. **Combat footwork**: step forward, back, left and right with the guard up. Adam now uses his ordinary walk, and slides slightly when he steps while blocking.
4. A light **body hit reaction**, and one from each side.
5. **Subdue and arrest** pairs for guards (STORY7).
6. A real **prisoner model**. Dray wears the Adam stand-in with an olive tint.

Present but unused: `ALEX\Side Kick`, `Quad Punch`, `Jab To Elbow Punch`, `Punching Bag`, `Dodging`, and the lab's `GuyPunching` and `GuyMultiPunch` (the last two are byte-identical).

## Verification

| Check | Baseline (`9cd7ead`) | Final |
|---|---|---|
| Debug build (full solution) | 0 errors, 141 warnings | 0 errors, 141 warnings |
| `--all-smoke` | 93/93 suites | **94/94 suites** |
| `--story1-smoke` | 128/0 (STORY4 record) | 128/0 |
| `--story2-smoke` | 151/0 (STORY4 record) | 151/0 |
| `--story2-objective-smoke` | 73/0 (STORY4 record) | 73/0 |
| `--story3-smoke` | 79/0 (STORY4 record) | 79/0 |
| `--story4-smoke` | 105/0 (STORY4 record) | 105/0 |
| `--story5-smoke` (new) | | **164/0**; 148/0 without the local character files, where the real-clip checks are skipped |
| `--story-detention-tour` (graphical, automated) | 272/0 (STORY4 record) | **335/0** |

The suite plays whole fights in the real facility with real collision and scripted players: one that defends wins 12 of 12, one that stands still loses 12 of 12, and one that only mashes punch wins 11 of 12, sometimes barely. Those are frame-perfect scripts, so they say little about how hard the fight feels.

The tour plays STORY2 to STORY5 in the real game window with the real controller, collision, targeting, prompts, camera and renderer, but a script presses the buttons. It is **automated evidence, not a human playtest**: nobody has yet fought Dray by hand. The suite checks how keys and mouse buttons become punches, kicks and blocks, but no real mouse or keyboard has been used in a fight. Screenshots from the running game are in `screenshots/story5/`.

Development option: `--story5-smoke` (also part of `--all-smoke`).

## Limitations

* **Feel and difficulty are untested by a person.** The numbers are in `MeleeMoves` and `StoryBrawl.DrayProfile` / `DrayTemper`.
* No sound: no impacts, voices or music.
* Bystanders and guards do not react during the fight; they only talk about it afterwards.
* One opponent per encounter. The hit resolver handles more, but `MeleeEncounter` does not.
* Adam's health is restored at the start of each fight and does not exist outside one.
* Without a character model, a beaten placeholder body stays standing.
* **Guard shift changes are still not implemented** and stay deferred in the roadmap. Firearms, armed guards, arrest, the escape and the ship theft are also still to come.
* Seen while working, not changed: by its geometry, `CharacterCamera.MovementRight` points to the **left** of the screen, so `A` and `D` (and the arrow keys that turn the view) appear to be swapped everywhere on foot, including the station bay. The fight camera's shift confirms the direction. It predates this phase; left alone because the brief asked to keep the movement controls.

## Next

STORY6, per the roadmap: Story Mode menu, campaign state and persistence.
