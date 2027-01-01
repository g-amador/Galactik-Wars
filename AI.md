# AI.md — Notes for AI coding agents

This file gives AI coding agents the practical, non-obvious knowledge needed
to work in this repository. Read it before changing code or content.

---

## What this project is

Galactik Wars is a 3D multiplayer space combat game originally written in
2008 for **XNA Game Studio 2.0** (Windows + Xbox 360, Xbox LIVE networking).
The repository has been fully ported to **MonoGame 3.8.6.1** on **.NET 10**
(DesktopGL backend). Original XNA-era code is preserved in git history
(commit `cde75b1`); the working tree is the ported version.

## Build and run

```sh
dotnet tool restore                    # MGCB local tool (.config/dotnet-tools.json)
dotnet build src/GalactikWars.slnx     # builds code + content pipeline
dotnet run --project src/GalactikWars  # launches the game (opens a window)
```

- Always build from the repository root.
- Content pipeline errors appear in the same build as C# errors; check
  `Content.mgcb` paths when a build fails with a content message.
- A successful build compiles all content; a clean `Build succeeded` means
  every asset in `Content.mgcb` is valid.

## Repo conventions

- **Central package management**: package versions live only in
  `src/Directory.Packages.props`. `PackageReference`s in `.csproj` files must
  be version-less. Never add a `Version` attribute.
- **Package sources**: `nuget.config` clears inherited feeds and maps
  everything to nuget.org. This is intentional (the developer machine has
  private feeds that break NU1507).
- **Solution format**: `src/GalactikWars.slnx` is XML and **case-sensitive**
  in `Project Path` attributes. There is no `.sln`.
- **Local tools**: MGCB is a local tool pinned in `.config/dotnet-tools.json`
  (version `3.8.6.1`, no floating versions). After changing it, run
  `dotnet tool restore`.
- **Namespaces match folders**: every file's namespace is its folder path
  under the project root (`GalactikWars.Screens` for `src/GalactikWars/Screens/`,
  etc.). Root-level files (`Game.cs`, `GameVariables.cs`, `Resources.resx`)
  are `GalactikWars`. When creating a folder, its files must use the matching
  namespace.
- **Namespace/type name collisions**: two names appear both as a namespace
  and as a type — this forces special handling when referencing them from
  *other* namespaces (C# binds the enclosing namespace's member first):
  - `ScreenManager` (namespace `GalactikWars.ScreenManager`, class
    `ScreenManager`): files *inside* that namespace need nothing; files in
    sibling namespaces use a **using-alias placed inside the namespace
    declaration**: `using ScreenManager = GalactikWars.ScreenManager.ScreenManager;`
    (a top-of-file alias does NOT work there; an alias named `ScreenManager`
    inside namespace `GalactikWars` itself is illegal too, so `Game.cs`
    fully qualifies instead). Instance code on `GameScreen` subclasses
    usually doesn't need the alias because the inherited
    `GameScreen.ScreenManager` property wins.
  - `ScreenState` (namespace-level enum in `GalactikWars.ScreenManager` vs
    the inherited `GameScreen.ScreenState` property): comparisons in
    subclasses use the alias
    `using ScreenStateEnum = GalactikWars.ScreenManager.ScreenState;`.
  - The particle engine class is `ParticleSystem` (file
    `Particles/ParticleSystem.cs`) — deliberately not named `Particles` to
    avoid the same collision with namespace `GalactikWars.Particles`.

## Language / framework gotchas

These are the differences between the old XNA code and MonoGame that will
bite you if you copy code from git history:

1. **`SpriteBatch.Begin` argument order** is `(SpriteSortMode, BlendState)`.
   XNA's `Begin(SpriteBlendMode…)` overload does not exist. Every `Begin` in
   the codebase takes sort mode first.
2. **`Color` constructor ambiguity**: MonoGame has both `(int, int, int, int)`
   and `(byte, byte, byte, byte)` overloads. XNA-era calls that mix int
   literals with byte variables (e.g. `new Color(255, 255, 255, TransitionAlpha)`
   where `TransitionAlpha` is `byte`) are ambiguous — **cast the int literals
   to `(byte)`**.
3. **`GameTime`**: `TotalRealTime` and the 4-argument constructor do not
   exist. Use `TotalGameTime`/`ElapsedGameTime` and the
   `(total, elapsed, isRunningSlowly)` constructor.
4. **No XNA Live**: `Microsoft.Xna.Framework.Net`, `GamerServices`,
   `Storage`, `GamerPrivilegeException` and `Guide` must not reappear.
   The replacement is the in-repo library **`GalactikWars.Net`**
   (`src/GalactikWars/Net/`), which mirrors the XNA `NetworkSession` API over
   UDP LAN. `NetworkSessionComponent` in `src/GalactikWars/Networking/` is
   the ported game component (ours, not XNA's) — it is fine to reference.
5. **Audio**: XACT is gone. All sound goes through
   `src/GalactikWars/Handlers/SoundHandler.cs` (`SoundEffect` + a `Cue`
   wrapper). There is **one shared instance** on `ScreenManager`
   (`ScreenManager.SoundHandler`), loaded and updated by the `ScreenManager`
   itself — screens access it via `soundHandler => ScreenManager.SoundHandler`.
   Music is organized as **named tracks** (`SoundHandler.MenuTrack`,
   `LoadingTrack`, `BattleTrack`, `LobbyTrack`, `GameOverTrack`,
   `CreditsTrack`), switched with `PlayTrack(...)`; screens select their
   track in `LoadContent` (or `Update` for the main menu). Effect cue names
   (`engine_1`, `engine_2`, effect names like `explosion1`) are stable
   identifiers — keep them when adding sounds.

## Gameplay behavior (current)

How the game plays today — keep these in sync when touching gameplay code:

- **Controls**: `W`/`S` move, `A`/`D` rotate, `Space` fires bullets, `R`
  fires rockets, `B` triggers the atom bomb (single-player only). `E`/`Q`
  zoom. Menus are navigable with `W`/`S` as well as the arrow keys
  (`InputState.MenuUp/MenuDown`, plus `MenuLeft/MenuRight` for horizontal
  actions such as the ship colour; select = `Space`/`Enter`, cancel =
  `Escape`). Mouse buttons map to the same weapons (left = bullets, right =
  rockets, middle = bomb). Movement is **keyboard-only** — the old
  mouse-steering (`VariationX/Y`, `MouseMoved`) was removed from
  `HandleInput`; `GameVariables.MouseVisible/MouseActive` are `true` for the
  weapon buttons. The bullet trigger can be held: shots repeat every
  `GameVariables.BulletFireInterval` (0.16 s), and the Gunner escort halves
  that interval.
- **Sound cue mapping** (the reports' intent, keep it when touching audio):
  engine loops are `engine_1` (own ship) / `engine_2` (others) via
  `PlayMyEngineSound`; a large asteroid breaking into smaller ones is
  `explosion4`; a small asteroid being destroyed is `explosion1`; a ship and
  a ship/meteor being destroyed together is `explosion2`; the atom bomb is
  `explosion3`; a meteor hitting a shield is `phase_collide_ship1`; a ship
  shield hitting another ship shield (multiplayer) is `shield_collide_ship1`.
- **Engine exhaust / thrusters**: while thrusting (`S`), the single-player
  screen emits a green **jet-engine plume** behind the ship. The tail is
  `-RotationMatrix.Backward` — `RotationMatrix.Backward` is `(sin r, −cos r,
  0)` and that end is the ship's **nose/front** (it is where bullets and
  rockets exit). Forward thrust (`W`) instead fires **twin thrusters at the
  nose** (`EmitForwardThrusters`): two nozzles flanking the centerline
  (±0.35 head distance on the `(cos r, sin r)` lateral axis), flames
  venting **forward** — the reaction pushes the ship along its W travel
  direction. The tail distance / head distance is the ship model's own
  bounding-sphere radius (the 6 ship hulls are different sizes); the plume
  stretches about one hull-length (scaled by zoom) with a lateral jitter,
  and each particle's `lifeSpan` grades from 8 at the nozzle (bright green)
  to 1 at the tip (dark green) — bright core, fading plume.
  Particles are type 1 (`CreateTrailParticles`, 4/frame), drawn at their
  `xyorg` only. Reaction-control jets (`A`/`D`) are also implemented
  (`EmitRcsJet`): the nozzle sits just off the head, on the lateral side
  `(cos r, sin r) * side` (`side` = −1 for `A`, +1 for `D`), and the flame
  points outward from that side — the jet pushes the nose into the turn.
  Same shared `shipTrail` pool, same heat-graded plume style, shorter puff
  (0.8× the head screen distance). Do not
  reuse the explosion emitter-count logic for trails — the ship's emitter
  origin changes every frame.
- **Particle emitters**: every explosion/burst emitter position in the
  single-player screen goes through the same `WorldToScreen` helper —
  meteor explosions (`CollisionsHandler.explosionPosition`, a `Vector2`
  lifted to `Vector3(X, Y, 0)`), ship death, and the atom bomb (world
  origin = screen centre). The old 800×600-era hand math put bursts at the
  wrong X — never re-introduce those formulas.
- **Zoom limits**: `E`/`Q` change the camera height (±500, accumulated by
  `CCamera.SetTranslation`) and the playfield size (±200). Both are clamped
  — camera height within `GameVariables.MinZoomHeight/MaxZoomHeight`
  (10000–200000, 2D uses `camera.Position.Z`, 3D the negative-Y height),
  playfield within `MinPlayfieldSize/MaxPlayfieldSize` (10000–100000) — so
  fully zoomed in/out views can no longer collapse the camera onto the
  playfield plane or the playfield to zero/negative.
- **Weapon spawn points**: bullets and rockets exit from the ship's **nose**:
  `RotationMatrix.Backward`, which evaluates to `(sin r, −cos r, 0)` — the
  front end. The tail is `-RotationMatrix.Backward` (= `.Forward`), where
  the engine exhaust burns.
- **Rockets**: limited ammo (`GameVariables.RocketAmmo`, 10 per life),
  tracked by `Player.rockets` and shown on the single-player HUD. Before the
  player updates, `GameplayScreenSinglePlayer.HomeRockets` steers every
  active rocket toward the nearest active target — an active enemy ship
  (free-roaming ships, wave ships and the boss alike) or an active asteroid —
  via `Rocket.SteerToward`
  — a turn-rate-limited missile model (thruster correction, arcs instead of
  snapping). `Rocket.Update` re-derives `rotation` from `direction` every
  frame (`CreateRotationX(PiOver2) * CreateRotationZ(atan2(-dir.X, dir.Y))`)
  so the drawn nose keeps pointing along the flight path while homing; the
  rocket model shares the ship's nose convention (nose = matrix-backward).
  Multiplayer rockets home the same way toward the opposing ship via
  `GameplayScreenMultiplayer.HomeRockets` (deterministic per synced ship
  positions).
- **Asteroid splitting**: destroying a large asteroid spawns
  `GameVariables.AsteroidSplitCount` (2) small ones via
  `SpawnSplitAsteroids`, using the extra slots at the end of `asteroid2List`
  (`GameVariables.NumAsteroid2Slots` = `NumAsteroids2 + 2 * NumAsteroids1`).
  Loops over `asteroid2List` use its full `Length`; only the first
  `NumAsteroids2` slots are populated by `ResetAsteroids`.
  `CollisionsHandler.CheckForRocketAsteroidCollision` is single-target and
  returns 0 (no hit), 1 (small destroyed) or 2 (large destroyed — caller
  splits). All of this is single-player only: multiplayer is ship-vs-ship
  with no asteroids.
- **Enemy/ally ships (phase 3, single-player only)**: `EnemyShip`
  (Entities/EnemyShip.cs) covers both roles via `IsAlly` — enemies
  (the opposite team's hulls) hunt the player: they steer the
  nose (`RotationMatrix.Backward`, same convention as the player ship)
  toward the player at `GameVariables.EnemyTurnRate`, strafe toward them
  (thrust independent of facing) until `EnemyStandoff`, and fire along the
  nose when aligned (< 0.35 rad) and in range, on a ~0.9–1.9 s cooldown.
  Destroyed enemies respawn after `EnemySpawnSeconds` while the count is
  below `NumEnemyShips`; `ChooseEnemyHull` picks the hull that is least
  common in the squadron, so the three active enemies fly one Pencil, one
  Wedge and one Saucer. On Raptor levels each wave hull flies its own
  movement pattern (`EnemyShip.Pattern`, `EnemyShip.PatternForHull`):
  Pencil = `Dive` (straight fall with drift toward the pilot),
  Wedge = `Weave` (sine sweep paced by `WaveWeaveFrequency` and
  `WaveWeaveAmplitude` while descending), Saucer = `Swoop` (drops to
  `WaveSwoopHoldY`, strafes for `WaveSwoopHoldSeconds` then dives out);
  all three keep their nose pointed down-screen and fire straight down
  rather than turning onto the pilot. The ally
  escort (the chosen escort's hull) flies the formation and gunnery style
  of its `EscortProfile.Ally` (`AllyBehavior`): `WingLeft`/`WingRight`
  hold a slot beside the pilot, `WeaveAhead` sweeps a sine along the flank
  while leaning ahead, `Orbit` circles on the pilot's flank (its ahead term
  never goes negative) and `WingOuter` holds a wider flank slot — every
  pattern stays beside the pilot, never behind, and `AllyFormationTarget`
  clamps the slot to at least `AllyMinDistance` from the pilot while the
  steering adds the same minimum-gap push when the hulls drift too close;
  targeting is
  `NearestToAlly`, `NearestToPlayer` or `Farthest`, with per-escort fire
  interval, range and speed scale (`AllyFormationTarget`,
  `ChooseAllyTarget`). While thrusting it emits the same twin frontal
  bursts as the player, and it respawns 3 s after falling (only while the
  player lives). Hits:
  bullets −10 shield, rockets destroy outright (`CheckForBulletEnemyShip`,
  `CheckForRocketEnemyShip`, `CheckForAllyBulletEnemyShip` — ally kills
  credit the player's score —, `CheckForEnemyBulletShip`,
  `CheckForEnemyBulletAlly`); kills score `EnemyShipBonus` (500) and the
  atom bomb also wipes the squadron. **Team colors**: the paint scheme picked
  on the ship screen decides the teams (`p1` hulls = blue team, `p2` = red,
  from `ShipProfile` in `LoadContent`); the hull's own texture carries the
  team colour, so every ship is drawn with the same neutral ambient light
  (no extra tint). Enemy and escort models are swapped into their team's
  family with `ShipProfile.ForTeam` so their textures match the team.
  **Ship-vs-ship shield collisions**
  (`CheckForPlayerEnemyShipCollision`, `CheckForAllyEnemyShipCollision`):
  hull contact drains both shields by `ShipCollideDamage` (15) — while
  both hold, the ships bounce apart (`BounceApart`: opposing impulses of
  `ShipBounceSpeed` plus sphere separation, `shield_collide_ship1` cue);
  when one shield gives in (< 0), that ship blows up while the shielded
  one survives (both giving in destroys both). Enemy/ally ships ignore
  asteroids (future polish) and multiplayer has none of this.
- **Ship selection (phase 3, single-player only)**: Single Player pushes
  `ShipSelectionScreen` **on top of** the main menu (`AddScreen`, not
  `LoadingScreen.Load`, so Escape returns to the menu). The screen lists the
  three hulls (Pencil/Wedge/Saucer); up/down changes the hull and
  left/right flips the paint scheme between Blue (`p1`) and Red (`p2`), so
  the menu shows three entries instead of six. `ShipProfile.Create(hull,
  blueTeam)` in `Entities/ShipProfile.cs` builds the picked profile. The
  preview draws the hull with `ModelPreviewRenderer` (a `BasicEffect` camera
  in front of the hull, 30 degrees above its plane, far back with a narrow
  field of view so it keeps its proportions, auto-framed from the model's
  merged bounding sphere, drawn into a back-buffer sub-viewport); the spin
  is a yaw turn, so the hull is seen from the front instead of the top, and
  `R` tips the hull over in 45° steps for a look at the top and underside. The
  pick is passed to `EscortSelectionScreen(ship)` and then to
  `GameplayScreenSinglePlayer(ship, escort)`, which loads exactly that hull
  (the old random pick is gone); the p1/p2 model family supplies the team
  colour.
- **Escort selection (phase 3, single-player only)**: `ShipSelectionScreen`
  pushes `EscortSelectionScreen` **on top of** itself (`AddScreen`, so Escape
  returns to the ship picker). Choosing an entry loads
  `GameplayScreenSinglePlayer(ship, escort)`. The five escorts live in
  `Entities/EscortProfile.cs` (`All`); each grants exactly one pilot
  advantage — Guardian +50 shield, Scout ×1.25 thrust, Rocketeer +10 rockets,
  Bombardier +2 atom bombs, Gunner half the fire interval. The gameplay
  screen calls `Player.ApplyEscort` in `LoadContent`, and `WarpToCenter`
  refills from `Player.Escort`, so the advantage survives every respawn. The
  escort screen previews the pilot's hull next to the highlighted escort,
  both in the pilot's team colour (the texture supplies it); the escort's
  hull is `EscortProfile.AllyModelName` swapped into the pilot's team family
  with `ShipProfile.ForTeam`, and the HUD draws `Escort: <name>`. `EscortProfile.
  Standard` is the fallback loadout when no escort is picked. Each profile
  also carries an `AllyBehavior` that gives the escort its own flying
  pattern and gunnery habit: Guardian holds the left wing and targets
  whoever is nearest the pilot; Scout sweeps wide along the flank and fires
  quickly; Rocketeer holds the outer flank and snipes the farthest target in
  long range; Bombardier orbits the pilot's flank and targets the pilot's
  nearest threat; Gunner holds the right wing and fires fastest. The escort
  always flies beside the pilot (never behind) and keeps at least
  `AllyMinDistance` away from the hull. `Standard` uses the right wing with
  nearest-to-ally targeting.
- **Death flow (single-player)**: no manual respawn key. When the ship dies
  with lives left, a 1 s `respawnTimer` calls `WarpToCenter()` with the
  `hyperspace_activate` cue. With zero lives, a 4 s `gameOverTimer` returns
  to the main menu via `LoadingScreen.Load` (once, guarded by
  `returnedToMenu`).
- **Background (single-player)**: level 1 (and the fallback levels when the
  scrolling feature is off) picks one of `textures/Space_Background1-4` at
  random per level (`ChooseSpaceBackground`, re-rolled in `ResetAsteroids`),
  drawn stretched over the whole viewport with a ±5% parallax margin
  following the ship. From `GameVariables.FirstScrollingLevel` (2) onwards,
  `ScrollingBackground` draws `textures/starfield` as the Raptor-style
  backdrop: the texture is stretched to the window width and sampled with
  `SamplerState.LinearWrap`, and the level flies it once from its start to
  its end, holding on the last slice where the boss waits (the class also
  supports a seamless looping mode). The gameplay screen must `Begin` with
  `SamplerState.LinearWrap` for that draw (it does), and it owns/disposes the
  starfield texture — `ScrollingBackground.UnLoadContent` only drops the
  reference. Multiplayer picks one of the same four backdrops at random and
  has no scrolling starfield.
- **Starfield asset**: `assets/textures/starfield.jpg` is the 10000x4000
  source; the build uses `starfield.png`, the same image rotated 90° and
  scaled to 1280x3200, so a 720p screen shows one slice of a long vertical
  strip instead of squashing the whole panorama. `ScrollingBackground` with
  `traverseOnce` flies that strip from start to end and stops there;
  `ResetTraversal` restarts it for a fresh run. `ScrollSpeed` is
  80 px/s (slower than the original 120) so the Raptor level reads at a
  statelier pace; the wave triggers are fractions of `Progress`, so this
  also lengthens the level.
- **Level 2+ movement (Raptor levels)**: `IsRaptorLevel` on
  `GameplayScreenSinglePlayer` is `UseScrollingBackground` (level >=
  `FirstScrollingLevel`). On those levels `HandleRaptorMovement` reads
  `W`/`A`/`S`/`D` as up/left/down/right only and feeds one normalized strafe
  vector into `Ship.Update`, so diagonals are not faster and `A`/`D` never
  rotate the hull. The ship is set to `Rotation = Pi`, so its nose
  (`RotationMatrix.Backward`) points up-screen and its bullets and rockets
  fly up-screen. `Ship.WrapEdges` is false and `ClampRaptorPlayer` keeps the
  hull inside `RaptorLimitX`/`RaptorLimitY` fractions of the playfield. Level 1
  keeps the free-roaming rotate-and-thrust controls; its `W` key thrusts along
  the nose `(sin(rotation), -cos(rotation))` with the main-engine exhaust and
  `S` brakes/reverses out of the forward thrusters, so W/S are no longer
  swapped relative to the hull's forward direction.
- **Level 2+ waves (phase 3)**: `Entities/WaveDirector` scripts four waves per
  level (each level above the first scrolling one adds an enemy and an
  asteroid to every wave). A wave starts once the starfield
  `ScrollingBackground.Progress` passes its trigger and the previous wave has
  cleared, then releases its units on per-unit delays. The screen spawns
  enemies above the top edge with `IsWaveEnemy = true`: they dive at
  `WaveEnemyFallSpeed`, slide toward the pilot's column at up to
  `WaveEnemyMaxDrift`, keep their nose pointed down-screen (`Rotation = 0`)
  and fire straight down on a timer rather than turning to track the pilot,
  then retire below the bottom. Wave asteroids set `Asteroid.isWave = true`,
  so `Asteroid.Update`
  skips the playfield wrap and deactivates them below the bottom (split
  fragments fall the same way). The initial free-roaming squadron and its
  timed respawn are skipped on Raptor levels.
- **Level boss (phase 3)**: the boss is always the UFO — the Saucer hull
  (`GameVariables.BossHullIndex = 2`, `EnemyPattern.Swoop`). As soon as
  `myBackground.IsComplete` (the starfield has reached the end of the level),
  `SpawnBoss` adds it to `enemyShips` with `IsBoss = true`, `Scale =
  BossScale` (4x), `Shield = BossShield` (400) and `NumBossBullets` slug
  slots. `SpawnBoss` places it just above the visible top edge at
  `PlayfieldSizeY * BossSpawnY` plus its scaled radius; `SteerRaptorBoss`
  first descends it smoothly to the `BossHoldY` patrol line (clamped by
  `BossArrivalSpeed`, ending within `BossArrivalSnap`, with no guns until it
  is in position), then picks a random left/right direction and patrols
  horizontally at `BossPatrolSpeed`, reversing (`bossPatrolDirection`) once
  it reaches the `BossSweepX` map-edge limit. It bobs gently (`BossBobY`)
  and never rotates. `FireBossVolley` fires an eight-way ring
  every 2 s through `EnemyShip.ShootBulletInDirection`. Rockets deal
  `RocketDamage` to the boss instead of destroying it, the atom bomb skips
  `IsBoss`, and a boss kill scores `BossBonus` (5000). When the boss dies
  `UpdateWaveDirector` sets `gameWon`, shows a centred "You won!" banner for
  `VictoryDelaySeconds` (4 s) and then loads the main menu (the run ends; no
  further level is started).
- **Ammo refill**: `RefillAmmo` on `GameplayScreenSinglePlayer` ticks
  `rocketRefillTimer` and `atomRefillTimer` while the pilot is alive and adds
  one rocket per `RocketRefillSeconds` (10 s) and one atom bomb per
  `AtomBombRefillSeconds` (40 s), clamped to the escort's `Rockets` /
  `AtomBombs` loadout so the escort bonuses still decide the ceiling.
- **Enemy fire timers**: `EnemyShip.Update` counts `fireTimer` down with
  the frame delta, so the initial 1–2 s opening delay (and every reset
  after a shot) actually elapses. Before this the timer never reached zero,
  so enemies and the escort never fired.
- **Planned enemy & escort behaviour (to do later, not implemented yet)**:
  enemies should traverse the map top to bottom as in Raptor, each ship
  with its own movement and attack style per level. Level 1: Pencil makes
  fast jousting runs through the pilot and turns for another pass, Wedge
  orbit-strafes at standoff range in a dogfight spiral, and Saucer keeps
  its distance to snipe from long range near the edge of the asteroid
  field. Level 2 UFO (Saucer):
  irregular dancing diagonals up/down/forward, firing forward even when the
  pilot is not in front. Level 2 Pencil (the rocket-firing ship): straight
  top-to-bottom run with a three-shot volley from each side (two diagonals
  and a middle vertical); "rockets" are the pilot's projectiles, not an
  enemy name.
  Level 2 Wedge: left-right descent firing forward from time to time. The
  escort should also become more independent — flying further from the
  pilot, engaging on its own and returning to cover — instead of hugging
  its formation slot.
- **Rocket orientation**: the shared `Rocket` keeps the hull convention that
  the nose is `Matrix.Backward`, so its `Update` derives the model angle with
  `atan2(direction.X, -direction.Y)`. (The earlier `atan2(-direction.X,
  direction.Y)` pointed the nose against the flight path, so rockets appeared
  to fly tail-first.)
- **Background textures (review planned)**: the space backdrops are now the
  `Space_Background1-4` images plus the rotated `starfield`; a later pass
  should re-author them as one consistent set — seamless tiles for the
  scrolling starfield, a higher-resolution level-2 strip, and matching
  colour grading across levels.
- **Lighting**: `SetupEffectDefaults` and `DrawModel` in both gameplay
  screens set `effect.AmbientLightColor` to `(0.55, 0.55, 0.55)` right after
  `EnableDefaultLighting()` — it is a `Vector3`, not a `Color`.
- **Hull UV convention**: both teams' atlases are sampled with V growing down
  from the top row, so the FBX converter flips V once (`v = 1 - v`). That flip
  is correct for both teams; the hull atlases match their models' UV layouts
  (measured: only 0.5–4% of the textured UV area of the blue hulls lands on
  transparent texels), so do not add a per-team flip or an atlas rotation.
- **Hull materials**: the FBX splits each hull into an atlas-textured body plus
  flat-coloured cockpit and engine materials (`LayerElementMaterial` +
  `LayerElementTexture` per polygon). The converter must keep them: the `.x`
  carries one `Material` per source material, with the source diffuse,
  specular and shininess values, and only the body carries a
  `TextureFilename`. Merging them into one atlas material — the previous
  behaviour — left ~42% of the blue Pencil's faces (the cockpit) sampling
  arbitrary atlas art, which is what looked broken about the blue Pencil and
  Wedge. `ModelMesh.Effects` therefore holds several `BasicEffect`s per hull,
  and the ones for flat materials have `Texture == null`.
- **Preview tilt**: `ModelPreviewRenderer.Draw` takes a `pitch`; the ship and
  escort screens add `MathHelper.PiOver4` per `R` press and pass it to
  `Matrix.CreateRotationX(MathHelper.PiOver2 + pitch)`, so the hull can be
  inspected from the side, the top and below while it spins.

## Content project rules (`assets/Content.mgcb`)

- The content project lives at the repository root in **`assets/`**, together
  with all raw assets (`audio/`, `fonts/`, `models/`, `textures/`, and UI
  textures under `ui/` — nothing sits loose at the `assets/` root except the
  mgcb itself). Source code stays under `src/` — do not
  move assets back into it.
- **Never quote `/build:` paths.** The MGCB parser in 3.8.6.1 does not strip
  quotes; `"audio/Music/battle.WAV"` fails because the quotes become
  part of the path. This is why the font file
  `Lucida Console.spritefont` was renamed to `LucidaConsole.spritefont` and
  code loads `fonts/LucidaConsole`.
- Asset paths in `/build:` are relative to the `assets` folder and become
  the runtime load name (`models/p1_pencil`, `fonts/LucidaConsole`,
  `audio/Effects/explosion1`).
- Models use `XImporter` (DirectX `.x` files). `.fbx` files exist on disk but
  are **not** referenced by the mgcb — do not add them back; MonoGame cannot
  import FBX 6.0 (see the converter below).
- Textures referenced by models are looked up relative to the model file
  (`..\textures\foo.tga` from `assets/models/`), matching case-insensitively
  on Windows.

## Model conversion tool

`tools/FbxToXConverter/` converts the 2008 ASCII FBX 6.0 ship models into
DirectX `.x` text meshes the pipeline can import. If a model ever changes:

```sh
dotnet run --project tools/FbxToXConverter -- assets/models/<name>.fbx
```

It writes `<name>.x` next to the source, bakes the node transform into a
`FrameTransformMatrix`, unrolls polygon-vertex attributes and fan-triangulates
polygons. It **flips V** (`v = 1 - v`): the hull atlases are sampled with V
growing down from the top row of the image, the opposite of the bottom-up UV
space Maya wrote into the FBX. Without the flip every hull shows its atlas
upside down (exhaust strip on the nose, black gaps across the saucer). Both
teams use the same convention — red was simply easier to notice first, so do
not add a per-team flip. It also **keeps the source materials**: the FBX splits
each hull into an atlas-textured body plus flat-coloured cockpit and engine
materials (`LayerElementMaterial` per polygon), and `LayerElementTexture` marks
each polygon as textured or not. The `.x` gets one `Material` per source
material, carrying the source diffuse/specular/shininess values, with a
`TextureFilename` only on the textured ones. Do not collapse them back into a
single atlas material: that paints the cockpit and engines with whatever atlas
art sits under their unused UVs, which is what made the blue Pencil and Wedge
look wrong. The FBX parser
only understands the FBX 6.0 *inline array* syntax (`Vertices: 1,2,…`
terminated by a blank line) and name-based `Connect:` links — not FBX 6.1+
`*N { a: … }` arrays or numeric-ID connections.

## Networking library invariants

`src/GalactikWars/Net/` (UDP, LAN only):

- Host binds UDP port **26900**.
- Constants: find window 2 s, `GamerTimeout`/`HostTimeout` 5 s, roster
  broadcast 500 ms, discovery beacon 1 s, `MaxGamers` 6.
- Star topology: clients talk only to the host; the host relays `Data`
  packets between gamers.
- Packets are length-prefixed binary (`Packet.cs`); adding fields means
  bumping handling on both host and client sides.
- Host migration is accepted by the API but not orchestrated by the protocol —
  don't promise it in messages shown to users.

## Style

- The codebase keeps its original XNA-sample formatting (4-space indent,
  `#region` blocks, XML doc comments). Match the surrounding style of each
  file rather than reformatting.
- Namespaces: game code is `GalactikWars`, the networking library is
  `GalactikWars.Net`.
- Do not re-enable `EnableDefaultCompileItems` changes; the game project
  relies on default item globbing.

## Verification checklist

Before finishing a change:

1. `dotnet build src/GalactikWars.slnx` succeeds with 0 errors.
2. `dotnet run --project src/GalactikWars` launches the game window without
   console errors (content loads, menus render).
3. `git grep -n -E "Microsoft\.Xna\.Framework\.(Net|GamerServices|Storage)"` is
   empty (ignoring this file and docs).
4. If you touched networking, both host and client paths still compile
   against `NetworkSession`'s public surface.
