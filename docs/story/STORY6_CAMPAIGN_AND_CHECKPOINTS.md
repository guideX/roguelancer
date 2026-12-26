# STORY6: Story Mode Menu, Checkpoints and Campaign State

Branch `STORY_MODE` · starting HEAD `b0cd094` · `.phase-story`: `last_completed=STORY6`, `next_expected=STORY7`.

Story Mode now has a menu with New and Continue. The campaign has named checkpoints, and there is one defined line between what lasts and what a failed escape attempt throws away. There is no escape, arrest or new combat here.

## The menu

Roguelancer has no main menu: it starts in space flight, and that is unchanged. Press **F11** in flight to open the Story Mode menu, or start the game with `--story-menu`. Space flight is paused while it is open. It does not open while docked, on the system map or during a jump.

| Entry | Behaviour |
|---|---|
| New | Starts in cell A-3. If any campaign file exists, readable or not, it asks first, with "No, keep my campaign" selected |
| Continue | Available only for a save that can be loaded whole. Shows the checkpoint and when it was saved |
| Back | Returns to flight |

Up/Down or W/S and Enter, or the number keys. Esc goes back one step. In a campaign started here, Esc returns to the menu, and the development shortcuts F8 (open restricted doors) and F9 are off. `--story-detention` keeps both and works as before.

A replaced save is not deleted: it is copied to `story_save.previous-<time>.json` in the same folder. If that copy or the new save cannot be written, nothing changes and the menu says so. Old copies are not cleaned up, and there is no menu entry to restore one.

### When a save cannot be used

| Case | What the player is told | File |
|---|---|---|
| No file | No saved campaign yet | |
| Unreadable, cut off, or missing campaign data | The save is damaged | Unchanged |
| Newer schema, or a checkpoint this build does not know | Saved by a newer version | Unchanged |
| Another campaign's id | Belongs to a different campaign | Unchanged |
| Held open by another program | Cannot be read right now | Unchanged |

Nothing is loaded in any of these cases. The menu is stricter than the development entry, which still repairs what it can as in STORY2.

## Checkpoints

`StoryCampaign.cs`, `StoryCheckpoints.All`, in campaign order:

| Id | Title | Reached when |
|---|---|---|
| `story.checkpoint.wake_in_cell` | A New Prisoner | Always |
| `story.checkpoint.settled_in` | Settled In | "Settling In" is complete |
| `story.checkpoint.whispers_of_escape` | Whispers of Escape | and "Whispers of Escape" |
| `story.checkpoint.trades_settled` | Everything Has a Price | and "Everything Has a Price" |
| `story.checkpoint.ready_for_escape` | The Toll Is Settled | and "Dray's Toll", won or lost. **STORY7 starts here** |

* All of them resume at Adam's spawn in cell A-3 (`spawn.adam.cell_a3`).
* The checkpoint is worked out from completed objectives and written to the save as `checkpoint_id`. The facts decide; the id names them. An id that claims more than the facts support is corrected.
* The save still happens at every step. Continue restores every step made after the checkpoint as well; only Adam's position goes back to the cell.
* One-time events are guarded by the same flags, grants and objective ids as before, so continuing cannot repeat them.

### Adding a checkpoint in a later phase

1. Add a new id to `StoryCheckpointIds`. Never rename, reuse or remove one.
2. Add an entry to `StoryCheckpoints.All` at its place in the campaign. List every objective it needs, including the ones the entry before it needs.
3. If it resumes somewhere other than cell A-3, give it that spawn id **and** teach `ResetStoryVisit` to use it. Today `ResetStoryVisit` always uses the cell.
4. Leave `schema_version` alone. Saves without the new id still load, because the checkpoint is worked out again. An older build refuses a save with an id it does not know, and leaves the file as it is.

Raise `StoryProgressData.CurrentSchemaVersion` only when an older build would misread the file, that is when an existing field changes meaning. Then convert older versions in `StoryProgressStore.Inspect`, after the version check. The version stays at 1 in STORY6, so STORY2 to STORY5 saves load as they are. A STORY5 build can read a STORY6 save; it drops `checkpoint_id`, and STORY6 works it out again.

## Campaign state and attempt state

| | Campaign (lasting) | Escape attempt and visit (temporary) |
|---|---|---|
| Where | `StoryOpeningObjective`, saved as `StoryProgressData` | `StoryEscapeAttempt` and the running facility; in memory only |
| What | Objective step and completed objectives; flags, knowledge, favours and choices; granted rewards; every possession and where it is; checkpoint | Attempt marks (alarm raised, key taken); doors; positions of Adam and everyone else; patrols; any fight, health and recovery; open prompts; dialogue cycling; the development override |
| Saved | At once, at every change | Never |
| After a failed attempt | Kept | Discarded |

The rule: **if it must outlast a failed attempt, write it to the campaign when it happens. Otherwise mark it on the attempt.** Attempt ids start with `story.attempt.`; the campaign refuses them and an attempt refuses anything else, so a mix-up fails at once instead of reaching a save.

### Recovery boundary for STORY7

* `_storyAttempt.Begin(progress)` works only from `ready_for_escape` on, and always starts clean.
* `RecoverStoryAttempt()` ends the attempt and rebuilds the facility from the campaign: Adam in cell A-3, doors shut, everyone in place, no fight. It can be used as the relocation step of STORY5's `DefeatRecovery`.
* Recovery does **not** reload an older save. The campaign is always current, so nothing lasting is lost and nothing is granted twice.
* Leaving the facility or closing the game during an attempt ends it. Continue then resumes from the campaign.
* Nothing in the game starts an attempt yet. The walkthrough and the smoke suite do.

Left for STORY7 to decide: what an attempt is, how it ends, who arrests Adam, and whether failing costs him anything (for example whether using the shim or Vasko's diversion spends it for good). If it does, that is a campaign write.

## Save safety

`StoryProgressStore` is still the STORY2 slot, `%LOCALAPPDATA%\Roguelancer\Saves\story_save.json`. Changes:

* A save is written to a temporary file and flushed to disk before it replaces the old one. A failed write removes its temporary file. An interrupted one leaves the old save in place.
* `Inspect` reads the slot without changing anything, for the menu.
* `TryReplace` is the only way to overwrite a slot that is damaged or from a newer build, and it keeps a copy first.
* If a save failed during play, it is tried once more when Adam leaves the facility.

The open-world save (`player_save.json`, F6/F8 in flight) is untouched and knows nothing about the campaign.

## Verification

| Check | Baseline (`b0cd094`) | Final |
|---|---|---|
| Debug build (full solution) | 0 errors, 141 warnings | 0 errors, 141 warnings |
| `--all-smoke` | 94/94 suites | **95/95 suites** |
| `--story1-smoke` | 128/0 | 128/0 |
| `--story2-smoke` | 151/0 | 151/0 |
| `--story2-objective-smoke` | 73/0 | 73/0 |
| `--story3-smoke` | 79/0 | 79/0 |
| `--story4-smoke` | 105/0 | 105/0 |
| `--story5-smoke` | 164/0 | 164/0 |
| `--story6-smoke` (new) | | **70/0** |
| `--save-smoke` (open-world save) | 4/0 | 4/0 |
| `--story-detention-tour` (graphical, automated) | 335/0 | **352/0** |

`--story6-smoke` covers the menu and its confirmation, a round trip of every checkpoint, New and its backup, saves without a checkpoint id, sixteen kinds of unusable save, a locked file, interrupted writes, and the campaign and attempt boundary.

The tour now ends with STORY6: it opens the menu on the campaign it just played, declines New, continues, discards an attempt, meets a damaged and a missing save, starts a new campaign and returns to the old one. Screenshots are in `screenshots/story6/`. In addition, a script sent real key presses to the game window (F11, Enter, 1, F8, Esc) to check opening the menu, New, Continue, declining, and leaving.

## Limitations

* **Not played by a person.** The walkthrough uses the real menu, files, facility and renderer, but a script presses the keys.
* One campaign slot.
* The menu is keyboard only, and nothing on the flight screen mentions F11 yet (`docs/controls.md` does).
* Guard shift changes and guards who arrest Adam are still not implemented; see the roadmap.

## Next

STORY7, per the roadmap: prison escape and recapture.
