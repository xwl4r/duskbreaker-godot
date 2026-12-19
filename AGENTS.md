# Working on Duskbreaker

## Rules

- Original IP only. No names, symbols, music, voices or assets from any existing franchise.
- Keep `© 2026 Ayed Alharthi. All rights reserved.` on the title screen.
- Never ask for, create or commit a release keystore or a password. `*.keystore`, `*.jks` and `export_credentials.cfg` are ignored.
- Every outside asset gets a row in `ASSETS.md` before it is committed.
- No sun glare, light shafts, film grain, chromatic aberration or radial blur.
- Warnings are errors, nullable is on.

## Map

| Folder | Holds |
| --- | --- |
| `Scripts/Combat` | The fight itself: pure C#, 60 Hz, deterministic, no nodes. `CombatWorld.Advance` steps it, `MoveLibrary` holds the frame data, `Roster` the fighters |
| `Scripts/Core` | `Game` (modes, page stack), `Battle` (one match: simulation to views), `Loc` (text) |
| `Scripts/View`, `Scripts/Anim` | Drawing a fighter, poses, battle camera, screen effects |
| `Scripts/Vfx`, `Scripts/Ultimates`, `Shaders` | Pooled effects, the seven ultimates, all shaders |
| `Scripts/Arena`, `Scenes/Arenas` | The four arenas |
| `Scripts/Audio`, `audio` | Sound banks, voices, music. Voice replacement: `audio/vo/VOICE_SCRIPT_JP.md` |
| `Scripts/Input` | Keyboard, controller, touch, remapping, PlayStation prompts |
| `Scripts/UI` | Menus, HUD, touch controls |
| `Scripts/Meta`, `Scripts/Settings` | Save file, missions, upgrade cards, graphics and game settings |
| `Scripts/Dev`, `Scenes/Dev` | Self-test and screenshot harness; the scenes are left out of exports |
| `tools` | Scripts that made the models, poses, sounds and voices |

## Things that bite

- The simulation only emits `CombatEvent`s. Sound, effects and camera react to them in `Battle.Drain`; never change the fight from a view.
- Set shader parameters with `Res.Param(...)`. A `Set` extension is silently hidden by `GodotObject.Set`.
- `i18n/keys.txt` names the lines of every `i18n/<language>.txt`. A new key needs a line in all 15 files; the self-test fails otherwise. `[a]`, `[j]` and similar marks become button names.
- Internal fighter ids are the old names: haitham Kael, jamra Kaya, ghaith Torin, layl Vane, raad Zane, reem Mira, eclipse Eclipse.
- A failed build leaves the old DLL in place and Godot runs it without a word. Check the build result first.
