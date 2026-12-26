# Controls

## Navigation

- `F1`: cycle hostile targets
- `F2`: cycle stations in distance order
- `Shift+F2`: cycle stations in reverse distance order
- `Ctrl+F2`: target the nearest dockable station
- `G`: start normal GOTO on the selected target
- `Y`: demand cargo from a targeted eligible civilian/commercial trader (within 3,500 m)
- `I`: scan the selected NPC for cargo and target intelligence (within 4,000 m; hold for 3 seconds)
- Cargo scans cancel if the target changes, leaves range, is destroyed/despawns, or either ship enters trade-lane transit.
- On a fresh undocked start with no active mission, the HUD briefly shows:
  - `Press Ctrl+F2 to target nearest station`
  - `Press F3 for dock assist`

## Docking

- `F3`: dock or start dock assist
- If a dockable station is selected and the ship is already in range, `F3` docks immediately.
- If a dockable station is selected but the ship is out of range, `F3` starts a direct dock-assist approach to that station.
- If no station is selected, `F3` resolves and targets the nearest dockable station first, then starts dock assist.
- Dock assist HUD text now calls out the action more clearly:
  - `Press F3: Approach/Dock [Station Name]`
  - `Distance to dock range: X`
  - `Dock Assist: Approaching [Station Name]`
  - `Dock range in X`
- `Press F3 to dock` when you are in range

## Police enforcement

- `Enter`: comply with an active Liberty Police surrender demand, pay the displayed fine, and surrender detected contraband.
- `N`: refuse the demand; the police become hostile.
- The surrender window lasts 8 seconds. Leaving the 4,200 m enforcement radius, entering trade-lane transit, timing out, or destroying the scanner is treated as refusal.

## Story Mode

- `F11`: open the Story Mode menu from normal spaceflight (New, Continue, Back). Flight is paused while it is open.
- In the menu: `Up/Down` or `W/S` and `Enter`, or the number keys. `Esc` goes back.
- In the facility: `WASD` move, `Shift` run, `Space` jump, mouse look, `E` interact, `V` first/third person, `R` back to the cell, `H` help. `Esc` returns to the Story Mode menu.

## Developer station test

- `F10`: enter the isolated industrial station on-foot test bay from normal spaceflight.
- In the bay: `W/S` move forward/back, `A/D` strafe, `Shift+W` run, `Space` jump, mouse orbit camera, `R` reset player, `F12` toggle capsule debug.
- `F10` or `Escape`: return safely to the preserved normal spaceflight state.

## Targeting Notes

- The selected target box shows the current selection.
- The GOTO status panel shows the current route destination separately so dock assist and normal navigation are easier to tell apart.
