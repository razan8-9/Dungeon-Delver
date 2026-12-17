# Dungeon Delver

A procedural roguelike dungeon crawler built in Unity (C#). Every run
generates a new seeded dungeon of rooms and corridors: fight through
enemies that hunt you down, loot gold and potions, find the stairs, and
descend into harder floors — until permadeath ends the run and your stats
are tallied.

![Web demo preview — rendered from the playable web demo, not a Unity screenshot.](preview/web-demo-preview.svg)

> The preview above is rendered from the **web demo** (see below), driven
> by the same seeded generation and rules as the Unity project. It is not
> a Unity screenshot. Replace or supplement it with a real screenshot/GIF
> from the Unity Editor (Game view) after a playtest.

## Play the web demo

A self-contained browser version lives in [`web/index.html`](web/index.html) —
no build step or dependencies. Open the file in any modern browser, or
serve the repository with GitHub Pages and visit `/web/`. It is a faithful
port of the C# core: the same mulberry32 PRNG, room/corridor generation,
BFS enemy AI, line-of-sight fog of war, combat and loot tables, so a given
seed produces the identical dungeon in the browser and in Unity. Share a
specific dungeon with a query parameter, e.g. `web/index.html?seed=1065`
(the seed in the preview above).

## What this project demonstrates

- **Procedural generation** — seeded room placement (rejection sampling
  with padding) connected by L-shaped corridors in a chain, plus extra
  loop corridors, so connectivity is guaranteed by construction rather
  than checked after the fact. The stairs are placed on the tile farthest
  from the entrance by BFS distance.
- **AI & pathfinding** — enemies only aggro when the player is inside
  their aggro range *and* line-of-sight (Bresenham), then chase along a
  BFS shortest path that routes around walls and other enemies; otherwise
  they idle/wander. No homing through walls.
- **Game systems design** — turn-based bump combat, four enemy kinds that
  unlock and scale with depth (HP, damage, gold), loot tables, potions,
  a small heal on descending, fog of war with explored-tile memory, and
  permadeath with run stats (floors reached, kills, gold, turns).
- **Clean architecture** — all rules live in a pure C# core with **no
  Unity references** (`DungeonDelver.Core`, `noEngineReferences`), so
  generation, pathfinding, combat and the full turn loop are unit-testable
  without the engine. The Unity layer only renders state and forwards
  input; the web demo ports the same core to JavaScript.
- **Determinism** — a run is fully reproducible from its seed: per-floor
  layout/spawn streams are derived from the run seed, combat rolls use a
  separate stream. Same seed + same choices = same run, on both platforms.
- **Zero-asset Unity setup** — scene, camera, lighting, materials, meshes
  and HUD are all built in code and the game boots from an empty scene via
  `RuntimeInitializeOnLoadMethod`. No prefabs, no scene YAML, nothing to
  break on import.
- **Testing** — EditMode NUnit tests cover generation connectivity across
  many seeds, stairs reachability/distance, room non-overlap, BFS path
  correctness and detours, line-of-sight symmetry, field of view, spawn
  safety, bump combat, potion rules, descend gating, difficulty scaling,
  loot/damage ranges, enemy unlocks, fog-of-war growth and permadeath.

## Features

- **Seeded dungeons** — 44×30 floors, up to 12 rooms, corridors with
  loops; the current seed is always shown, and any seed can be replayed.
- **Turn-based grid movement** — every move, attack, wait or potion gives
  every enemy a turn. Actor views glide between tiles so it still feels
  smooth in Unity.
- **Four enemy kinds** — rats and goblins early; orcs from floor 2 and
  wraiths from floor 3, all scaling in HP/damage/gold as you descend,
  and more of them per floor (7 on floor 1, capped at 18).
- **Loot** — gold piles and health potions placed away from the entrance;
  enemies drop gold on death. Potions heal 10 HP and drinking one costs a
  turn, so timing matters.
- **Stairs & scaling difficulty** — descending heals a little (+4 HP) but
  the next floor is meaner; how deep can you get?
- **Fog of war** — radius-8 field of view with line-of-sight; explored
  tiles stay visible dimmed, enemies only appear when you can see them.
- **Permadeath + run stats** — death ends the run; the game-over screen
  shows floors reached, kills, gold looted, turns survived and the seed,
  with one-click new run or retry-the-same-seed.
- **Combat log** — every hit, kill, pickup and descent is logged, so the
  turn loop is always readable.

## Controls

| Input | Action |
| --- | --- |
| `WASD` / arrow keys | Move one tile (walk into an enemy to attack it) |
| Click / tap a tile | Step toward it along the shortest path (bump-attacks blockers) |
| `Space` / `.` | Wait a turn |
| `Q` / `H` | Drink a health potion |
| `Enter` / `>` | Descend when standing on the stairs |
| `R` | New run (random seed) |
| `Shift+R` | Retry the same seed |

The web demo adds on-screen buttons and a D-pad for touch, plus a seed
entry box.

## How to open and run

Requirements: **Unity 2022.3 LTS** (the project was authored against
2022.3.40f1; other 2022.3.x versions should open it fine, and newer Unity
versions will offer to upgrade the project on first open).

1. Clone or download this repository.
2. In Unity Hub, choose **Add → Add project from disk** and select the
   repository folder.
3. Open the project and press **Play** in any scene (an empty scene is
   fine — the game builds itself in code at startup). If Unity asks about
   a missing scene, create a new empty scene and press Play.

### Running the tests

Open **Window → General → Test Runner**, switch to the **EditMode** tab,
and run all tests in `DungeonDelver.Tests`. They exercise the pure core
only, so they run fast and need no scene setup.

## Architecture

```
Assets/
  Scripts/
    Core/                  Pure C#, no Unity references (asmdef: noEngineReferences)
      GridPos.cs           Grid coordinate + fixed cardinal neighbour order
      SeededRandom.cs      Deterministic mulberry32 PRNG (mirrored in the web demo)
      DungeonMap.cs        Tile grid, rooms, start/stairs
      DungeonGenerator.cs  Seeded rooms + corridors, BFS-farthest stairs
      Pathfinding.cs       BFS distance maps/paths, Bresenham LOS, field of view
      Actors.cs            Enemy catalogue, floor scaling, loot tables, run stats
      DungeonRun.cs        The whole turn loop: actions, enemy AI, fog, permadeath
    Gameplay/              Unity presentation layer (references Core)
      DungeonBootstrap.cs  Builds camera/light/game from an empty scene
      DungeonView.cs       Code-built board/actors/materials, HUD, input, fog rendering
  Tests/EditMode/          NUnit tests for the core
web/index.html             Single-file playable web demo (core ported to JS)
preview/                   Web-demo preview media (SVG committed; PNG/GIF local)
Packages/manifest.json     Unity package dependencies (Test Framework, uGUI, modules)
ProjectSettings/           Unity 2022.3.40f1 project version
```

Key design choices:

- **Core/Gameplay split** — `DungeonRun` owns every rule and exposes plain
  state (positions, HP, log, explored/visible sets). `DungeonView` never
  decides anything; it renders that state and forwards input. That is what
  makes the EditMode tests and the JavaScript port straightforward.
- **Connectivity by construction** — rooms are chain-connected, so there
  is no "generate and hope" retry loop; a test still verifies every floor
  tile is reachable across hundreds of seed/floor combinations.
- **Fair spawns** — enemies spawn at BFS distance ≥ 8 from the entrance,
  loot at ≥ 3, and neither on the stairs, so a floor never starts with an
  unavoidable fight.
- **Honest AI** — aggro needs range *and* line-of-sight; chasing is a real
  BFS shortest path around obstacles and other enemies (with a fallback
  step when a corridor is plugged), not steering toward the player.

## What I learned / next steps

- Separating the rules from the engine paid off immediately: generation
  and AI bugs could be reproduced from a seed in a test instead of by
  replaying in the Editor, and the web demo became a port rather than a
  rewrite.
- Deterministic seeds are a debugging superpower — any reported dungeon
  can be rebuilt exactly — but they require discipline about where each
  random stream is consumed.
- Next steps I would like to explore: items/equipment and status effects,
  ranged enemies, room themes and traps, sound effects, and a minimap.
  A real Unity screenshot/GIF for this README after an Editor playtest is
  also on the list.

## License

MIT — see [LICENSE](LICENSE).
