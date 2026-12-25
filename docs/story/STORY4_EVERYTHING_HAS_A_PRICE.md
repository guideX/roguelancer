# STORY4: Everything Has a Price

Branch `STORY_MODE` · starting HEAD `2150758` · `.phase-story`: `last_completed=STORY4`, `next_expected=STORY5`.

Adam can carry and store a few personal items, and two prisoners will trade for them. The trades give him something practical for a later escape. There is no escape, combat, contraband enforcement or economy here, and no door behaves differently.

## What Adam has

| Item | Where it comes from | Use |
|---|---|---|
| Faded holo-photo | His one permitted effect (STORY2) | Personal. It can be carried or stored; nobody can trade for it |
| Navy-issue blanket | His own bunk in cell A-3, once | Trade: Kell **or** Vasko |
| Ration bar | Mess hall serving counter, once | Trade: Vasko |
| Steel shim | Kell's trade | Kept for a later phase; it opens nothing now |

The blanket was already part of the STORY1 bunk description. Everything else Adam owned stays confiscated, as Reyes said in STORY2.

## Carrying and storing

* Adam carries **2** items. Locker A-3 holds **4**.
* The locker becomes storage once "Settling In" is complete. Press E for a panel that lists *On you* and *In the locker* separately, with one reply per possible move. It stays open until Adam closes it.
* A refused move (hands full, locker full) says why and changes nothing. An item Adam has no room for stays where it is.
* The objective panel shows `Carrying (n/2): ...`.

## Trades

Trading opens when "Whispers of Escape" is complete, because Kell's payoff there names the problem: the gate post.

| Prisoner | Price | Needs | Outcome (saved) |
|---|---|---|---|
| Vasko | Ration bar | | What he knows: the gate guard ignores noise in the cells but answers trouble in the common area himself. `story4.knowledge.gate_guard_answers_trouble` |
| Vasko | Blanket | The trade above | One diversion, when Adam asks for it. `story4.favor.vasko_diversion` |
| Kell | Blanket | | One steel shim, for simple latches and never a Navy lock. `story4.trade.kell_shim`, `story.item.steel_shim` |

* There is only one blanket, so **the shim and the diversion exclude each other permanently**. Both prisoners say so before the trade, and both remember the choice afterwards.
* Adam must have the item **on him**. Each offer shows its price, what it gives, and where the item is if he is not carrying it. "Not now" costs nothing.
* The objective "Everything Has a Price" (2 steps) completes when Vasko's information is bought and the blanket is spent.

**For the escape phase:** the guard's reaction and the diversion are promises made in dialogue. Nothing simulates them yet; that phase has to honour the flags.

## Code and saves

* `StoryBarter.cs` holds the rules. It keeps no state of its own.
* Items are the existing `possessions` entries, each in exactly one location. A traded item **moves** to the other prisoner; it is not deleted. Grants use the existing one-time reward ids, and trades are flags.
* The schema stays at version 1. STORY2 and STORY3 saves load without repair. Newer saves are still never overwritten, and malformed ones are still copied aside first.
* The STORY2 load repair used to pull a stored holo-photo back to Adam. It now accepts the locker once "Settling In" is recorded as finished; the other cases are unchanged.
* Inconsistent STORY4 data is repaired on load: a recorded trade stays done, a granted item that went missing returns to Adam, and duplicates collapse to one.
* A STORY4 save was loaded and re-saved with the real STORY3 build: all items, grants and trades survived. That build only moves a stored photo back to Adam.
* Leaving, re-entering and `R` (back to cell) do not affect items. `--story-reset-progress` starts over, with the old save set aside as before.
* The open-world save is untouched.

Development option: `--story4-smoke` (also part of `--all-smoke`).

## Verification

| Check | Baseline (`2150758`) | Final |
|---|---|---|
| Debug build (game project) | 0 errors, 141 warnings | 0 errors, 141 warnings |
| `--all-smoke` | 92/92 suites | **93/93 suites** |
| `--story1-smoke` | 128/0 | 128/0 |
| `--story2-smoke` | 151/0 | 151/0 |
| `--story2-objective-smoke` | 73/0 | 73/0 |
| `--story3-smoke` | 79/0 | 79/0 |
| `--story4-smoke` (new) | | **105/0** |
| `--story-detention-tour` (graphical, automated) | 191/0 (STORY3 report; not rerun) | **272/0** |

The tour plays STORY2, STORY3 and STORY4 in the real game window with the real controller, collision, targeting and prompt key handler, but with simulated key presses. It is **not a human playtest**: nobody has yet played STORY4 by hand. It takes Kell's side of the blanket choice; Vasko's diversion is covered by the headless suite only. Screenshots are in `screenshots/story4/`.

## Limitations

* The bunk looks the same after the blanket is taken, and the items have no models or icons.
* The locker limit of 4 cannot be reached with today's items; it is enforced and tested with made-up ones.
* Kell and Vasko still wear the Adam stand-in.
* The facility is still a development entry (`--story-detention`).
* **Guard shift changes are still not implemented.** Vasko mentions them in STORY2, but no guard changes shift. STORY4 did not need them, so they stay deferred in the roadmap.

## Next

STORY5: character combat and non-lethal defeat, per the roadmap.
