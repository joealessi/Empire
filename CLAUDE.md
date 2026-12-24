# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Build & Run

```powershell
dotnet build
dotnet run
```

Output: `bin\Debug\net8.0-windows\Empire.exe`. No external dependencies beyond the .NET 8.0 SDK. Can also be opened and run from Visual Studio 2022 (F5). There is no automated test suite — changes are verified by building and playing.

A clean build reports roughly 300 warnings, almost all nullable-reference (CS86xx); they are pre-existing, so judge a change by errors and by new warnings in the files touched. `README.md` and `CONTRIBUTING.md` are the public face for new contributors (screenshots in `docs/screenshots`, taken from `--render-preview`); keep their feature list and developer switches in step with this file. All code is in the `EmpireGame` namespace (`EmpireGame.Services` for some services), not `Empire`.

## Architecture Overview

Empire Remastered is a turn-based strategy game built with C# / .NET 8.0 and WPF. The rules engine is intentionally deterministic and separated from the display layer. Three layers:

**UI Layer** (`MainWindow.xaml.cs` ~6000 lines, `CombatWindow.xaml.cs`, `StartGameForm.xaml.cs`, etc.) — Handles input, selection state, side-panel updates, and delegates all game rules to the model layer. `MainWindow` owns the game loop: it calls `game.NextTurn()` at end-of-turn, runs each AI player through `aiController.ExecuteAITurn(...)` followed by another `NextTurn()`, then triggers a re-render. The separation is not complete: resource placement at game start (including the `ResourceAbundance` factor) and the wiring of `Difficulty` into `game.AIIncomeMultiplier` are done in `MainWindow.xaml.cs`, and automatic orders are stepped from the UI through the async `Game.ProcessAutomaticOrder` so their movement can be animated.

**Game Logic Layer** (`Models/Game.cs` ~2200 lines, `Models/Map.cs`, `Models/Player.cs`) — All game rules live here, entirely decoupled from WPF. `Game.cs` is the central orchestrator: combat resolution, production, resource income, supply lines, sieges, automatic orders, and victory/elimination checks all run through `ProcessTurnMechanics()` once per full round.

**Rendering Layer** (`Services/MapRenderer.cs`) — Converts game state to a `WriteableBitmap`, redrawing the whole map on every call through `unsafe` pointers into the back buffer (hence `AllowUnsafeBlocks` in the csproj). Three pieces work together:

- **Terrain is drawn in code, not loaded.** `Services/TerrainTextures.cs` builds, once per tile size, an atlas of a few texture variants per `TerrainType` (plus dimmed copies for explored fog and a dark block for unexplored). `RenderTile` copies a tile's block row by row. Shorelines are composed on demand from each tile's 8-neighbour mask (`MapRenderer.BuildCoastMask`, computed once because terrain never changes after generation) and cached. Do not shade terrain per pixel at render time: the bitmap can be 9600 px square and a full render must stay in single-digit milliseconds.
- **Sprites are scaled once.** `Services/SpriteCache.cs` scales each PNG to its drawn size with proportions kept; `RenderSprite` blends from that cache. The source images are static and shared across renderers, because every zoom step creates a new `MapRenderer`.
- **The map canvas has three fixed children** (`MainWindow.EnsureMapLayers`): the bitmap `Image`, `_overlayLayer` (cleared and rebuilt each render: supply lines, mine markers) and `_effectsLayer` (never cleared by a render: flashes, reticle, trails, explosions). Add transient effects to `EffectsLayer`, never straight to `MapCanvas`.

- **Markers are drawn into the bitmap by the renderer**, with the blended, clipped primitives at the bottom of `MapRenderer.cs` (`BlendPixel`, `FillDisc`, `DrawRing`, `DrawLine`, `FillRectBlend`, `FillPolygon`). `DrawMineEmblem` draws mines (they have no sprite) and, for the viewer's own, a red "supply cut" marker. `RenderUnitMarkers` adds a role badge for units that borrow another unit's picture (Tanker, Transport, ASAT), a life bar when damaged, a rest marker for the viewer's own sleeping or sentry units, and stack pips. A tile shows its first non-satellite unit, with any satellite overhead reduced to a corner icon. The selected unit's multi-turn waypoint is the one marker that is an overlay (`MainWindow.RenderWaypointOverlay`), because it changes with selection rather than with the map.

- **Movement is shown by sliding, not by the model.** The model still moves a unit a whole tile at a time. `MainWindow.SlideUnitAsync` renders the map with that unit left out (`RenderMap`'s `hiddenUnit` argument) and moves a WPF copy of its picture (`MapRenderer.GetUnitImage`) across the effects layer; `EndSlide` hands it back to the bitmap. Both manual moves (`AnimateUnitMovement`) and automatic orders use it. Anything that moves a unit visibly should go through it rather than re-rendering per step.
- **AI movement is replayed, not drawn live.** An AI turn runs in one synchronous call with nothing rendered. `AIController` records every tile-to-tile move in `MovesThisTurn` through `RecordMove` (leaving storage, ordinary movement, advancing after combat, boarding and landing), and `MainWindow.ReplayAiMovesAsync` then shows the steps the player could see: each unit involved is placed at its start, hidden from the bitmap (`_hiddenUnits`), and slid along its steps in turn; Space or Escape skips. Any new AI code that changes a unit's position must call `RecordMove`, or that move will not be shown; the self-test checks the record has no gaps. The replay shows the map as the AI left it, so a unit destroyed during the turn is already gone when the replay starts; combat replays still follow after all AI turns.
- **`Services/MapEffects.cs`** plays self-removing effects on the effects layer: `Impact`, `Blast`, `CapturePulse`, `FloatingText`. `MainWindow.ShowStructureHit` uses them for attacks on bases, cities and mines. AI hits on a human player's structure and bombing-run strikes reach it through `Game.PendingCombatReplays`: a result with no `Defender` but a `DefendingStructure` is played on the map instead of in the combat window (`CombatResult.DamageDealt` carries the amount).

**Satellites going up and going round.** An orbiting satellite moves `OrbitingSatellite.StepsPerRound` (10) tiles a
round; `Game.MoveOrbitingSatellite` records every step in `Game.SatelliteMoves` (cleared at the start of each round's
mechanics, not saved), and `MainWindow` replays them through `ReplayAiMovesAsync` once the AI turns are done. That
replay slides only one-tile steps: an orbit wrapping round the world's edge jumps instead of sliding across the map.
A satellite finished in `ProcessProduction` calls `RecordLaunch`, which queues it on `Game.Launches` and, for the
game's first satellite by anyone (`Game.SatellitesLaunched`, saved), reports `NewsKind.FirstSatellite`: world news,
told as an ENN special report with a commentator always on it (`Topic.Space`). The order after the AI turns is
the user's: the launch first (`ShowLaunches` opens a `LaunchWindow` for each of the human's own), then the round's
orbit replay, and **last** the new satellite appearing on the map with a flash, then the news. To make that true, a
satellite in `Game.LaunchedThisRound` does not move on its launch round, and `MainWindow` keeps it in
`_hiddenUnits` until its reveal. `LaunchWindow` draws its whole show from
one clock (`Show(seconds)`), so a click or key skips to the end and the preview can draw any moment (`launch_*.png`).

**Satellite lifetimes, falls, repairs and Mission Control.** Every satellite has `TurnsToLive` (Orbiting 25,
ASAT 15, Geosynchronous 40: the user's "shorter lifetimes") and an optional `CrashTarget`, both saved. In the round's
satellite step `Game.AgeSatellite` takes a round off before the satellite moves; at 0, or when it is on its target,
`Game.Crash` brings it down: `CrashDamage` (3) to every non-satellite unit and every structure within `CrashRadius`
(2, a 5×5 square), whoever owns them; units kept inside a structure are off the map and safe. A steered satellite
also checks its target after each step. Every fall is world news (`NewsKind.SatelliteDown`, an ENN special report
with a commentator always on, `Topic.Reentry`) and is queued on `Game.Crashes`; the window shows the player's own, and
any it could see, as a re-entry `LaunchWindow` and then the blast on the map (`ShowCrashesAsync`), after the orbit
replay. The owner is warned at `Satellite.LowWarning` (6) rounds, time to build a repair mission at a city (40
points at 8 a round). Production runs before the satellite step but the human's repair is applied by the window
afterwards, so a satellite whose time runs out in the round its owner's repair lifts off is held at 1 round
(`AgeSatellite`); if the crew goes to another satellite, it falls the next round.
While a crash site is being chosen, End Turn drops the choice (the flight path moves on each round).
A **Satellite Repair Mission** is a production item (`SatelliteRepairMission` is a `Unit` subclass only so the
queue and the save handle it; it is excluded from the "every unit type" self-test checks and never reaches the map).
Finished, it goes through `CompleteRepairMission`: the human's waits on `Game.RepairLaunches` until the window asks
which satellite (Mission Control in pick mode, only with more than one up), then shows the same launch, ending
docked; it adds `RepairRounds` (5), or `RepairRoundsAdvanced` (7) with **High Technology 2**
(`Player.HasHighTechnology2`, needs High Technology). HT2 also allows steering: `Game.FlightPath` lists every square
the satellite passes before its time runs out (it falls before moving in its last round) with the round it gets
there, and `SetCrashTarget` accepts only those. In the window, Mission Control's Target crash shows that path on
the map (`RenderCrashSight`, in the overlay layer) and the next click sets it; Esc cancels. The **Mission Control**
button appears once the player has launched a satellite (`Player.SatellitesLaunched`, saved).
**The AI's space programme** (`Services/AIController.Space.cs`; the AI used to build no satellites at all):
`DecideSpaceOrder` runs before each playstyle's own list. It orders a repair mission when a satellite of its own is at
`LowWarning` and none is queued. From round `SpaceStartRound` (15), with two land units per city or base, it orders
an ASAT when it sees an enemy satellite and has none, then one orbiting satellite (two at four or more cities and
bases) on an unused orbit, then a geosynchronous one at three or more. `HandleSatellites`, at the start of its turn,
stations a geosynchronous satellite over the nearest enemy city or base it knows of (the window used to drop it on a
random square), and with HT2 steers a satellite with 2 rounds left and no repair queued onto the flight-path square
with the best `CrashScore` (enemy units and structures it can see, its own heavily against). Every playstyle has
`hightech` then `hightech2` at the end of its civic list, because satellites need uranium; `hightech2` is bought
only once it has launched one. `Upkeep.AiCanSustain` lets a repair mission through, since it is never kept. The
playthrough drains the satellite queues the way the window would and counts launches, repairs and falls.

**The orbital station and its shuttles** (the space plan's Part 1). `OrbitalStation` is a `Satellite` that follows
an orbit chosen with its order (a `MainWindow.SatelliteProductionOrder`, Horizontal, Vertical or either diagonal) by
the orbiting satellite's own step, `Game.MoveAlongOrbit` over `OrbitingSatellite.NextOnOrbit`, but it is not an
`OrbitingSatellite`: those four orbit slots (`Player.DeployedOrbitTypes`) are the satellites', so a station never
registers one, and the two places that look for a queued order on an orbit (`OrbitTakenOrQueued` in the build menu,
the AI's free-orbit filter) count only orbiting satellites' orders. One per player, `Game.HasOrQueuedStation` (one
up, or one on order at any city or base), asked by the menu and the AI; it needs High Technology, lives 30 rounds,
sees 8, is repaired, steered (`FlightPath`) and falls like any satellite. **Shuttles** are built at cities only
(`Base.CanBuildUnit` refuses them), once a station is up, and wait in the motor pool; they are no garrison
(`GetDefenseBonus` leaves them out), cannot be deployed or rehomed, and the AI's `DeployStoredUnits` steps over them
(taken first, one found no tile and stopped the whole city deploying). `Game.LaunchShuttle` takes one or two land units
kept at that city up at once: the troops have `CarriedBy` = the shuttle, the shuttle `CarriedBy` = the station
(`Docked`, three docks), all at (-1,-1) and still in their owner's `Units`, which is why `IsPlayerEliminated` already
counts them. `Game.DropShuttle` lands them on any square of `ShuttleLandingSquares` (empty ground the first can
stand on by `Tile.CanUnitEnter`, satellites overhead aside, no structure but the owner's, and a free neighbour for the
second), with no movement left, and the shuttle is spent; an enemy city or base must be landed beside, not on. The
landing is `NewsKind.OrbitalDrop`, news only to the lander and to the players who could see the square
(`NewsEvent.SeenBy`, filled when it lands, because `Reportable` has no game to look at). A lost station takes
everything docked: `PurgeLostCargo` now repeats until nothing more goes, because in one pass troops listed before
their shuttle saw it still alive (a blast or an ASAT happens to clean up once per player, which hid this; a disband
cleans up once and the self-test checks it), and `RemoveDeadUnits` takes a dead passenger off its shuttle's or
station's list. A fall reports the troops lost (`SatelliteCrash.Aboard`); an ASAT kill of a station is its own ENN
special report (`NewsKind.StationLost`); `Upkeep.AiBalanceBooks` never disbands a station or shuttle. Saved as
`docked` and `cargo` references, like a carrier's and a transport's. In the window: a shuttle selected in the motor
pool shows **Launch Shuttle** (`ShuttleLoadWindow`, a picker built in code, then a "Shuttle" `LaunchWindow`); Mission
Control's station card lists the docked shuttles with a **Drop** button each, which starts a map mode like crash
targeting (`BeginShuttleDrop`, `RenderDropSight`: one small bitmap a pixel a square, stretched, because a rectangle a
square was tens of thousands of elements; Esc, End Turn, a new game and a load all drop it), and the landing plays as
a "Landing" `LaunchWindow` (re-entry fire, retro-rockets, touchdown) before the troops appear with a flash. Other
powers' landings the player could see flash on the map after the AI turns (`Game.ShuttleDrops`). The AI
(`AIController.Space.cs`) orders a station with High Technology, `StationMinHoldings` (4) cities and bases, past
`StationStartRound` (30); a shuttle per free dock at its `FrontCity`; launches a shuttle with the city's two strongest
troops (tanks, then armies; it waits for a full load); and lands a loaded one beside the enemy city or base it knows of
with the fewest visible defenders, among those below half life or held by one at most, when the landing party's life
passes `ShouldCaptureStructure`'s measure. It drops before it steers a falling satellite, so a station brought down
lands its troops first. The playthrough counts stations launched, shuttles launched and shuttle drops, and its audit
accepts troops aboard a shuttle and a shuttle docked at a station.

**Nuclear missiles and missile defence** (the space plan's Part 2). An `ICBM` (High Technology; cities and bases) waits
in the motor pool like a shuttle: `Game.LeavesOnlyByLaunch` (shuttle or ICBM) is the one test the garrison bonus,
Deploy, rehoming and the AI's `DeployStoredUnits` use to step over both. `Game.FireICBM(icbm, site, target)` fires it at
any square within `ICBM.Range` (30, the larger of the gaps) of the structure that keeps it (`CanFireICBM`; a refusal
changes nothing), and it is spent either way (`Player.ICBMsFired`, saved, is what the AI reads later; the strike queue
is drained every round). Every enemy defence covering the target rolls once, in `MissileDefencesCovering`'s order:
missile defence satellites first (`MissileDefenceSatellite.FootprintRadius` 12, `InterceptChance` 0.70; a power's own
never roll, nor one still waiting off the map for its station), then cities and bases with **Missile Defence**
(`Structure.HasMissileDefence`, a per-structure civic upgrade: High Technology, 15 populace, 8 steel;
`CivicUpgrades.MissileDefenceRange` 3, `MissileDefenceChance` 0.5), each by owner and id; the first roll under its
chance stops it. The rolls go through `Game.Roll` (a field, so the save never sees it), which the self-test scripts.
A hit destroys every unit on the square (satellites overhead and troops kept inside aside), does `HydrogenBombDamage`
(100) to a structure there, and `Blast`s the ring round it for `ICBMBlastDamage` (3) across the 5×5 with
`spareCentre`, so the struck structure takes exactly 100. Both outcomes are world news, always with a commentator
(`NewsKind.NuclearStrike`: `Topic.HydrogenBomb`; `NewsKind.MissileIntercepted`: the new `Topic.Interception`, a line
for each regular). A missile defence satellite holds station: production leaves it off the map like a geosynchronous
one (both `ProcessProduction` copies ask `HoldsStation`), the window's placement prompt and the playthrough's audit
too. `KnownMissileDefences(target, viewer)` is the part of the cover a player knows of (a satellite seen now, a
structure on explored ground): the window's target line and the AI's scoring use it, the roll uses everything. In the
window, a stored ICBM shows **Launch ICBM**: a target mode like the bomber's (`BeginIcbmTargeting`; `RenderIcbmSight`
draws the reach as one stretched bitmap, as the drop sight does, with the chosen square's blast brighter), a click
chooses, Enter or a double-click fires, Esc cancels (Enter is swallowed with no target, or it would end the turn), End
Turn, a new game and a load drop it. Firing asks first when the player's own pieces are in the blast. The flight is an
arc drawn on the effects layer from progress alone (`DrawMissileFrame`, `DrawInterception`, so `--render-preview` draws
any moment: `window_icbm_*.png`), then the burst in the air or `AnimateCrashAsync(nuclear: true)` (a white centre and
flash). The player's own strike plays when fired; others' play after the AI turns, after the shuttle drops
(`ShowMissileStrikesAsync`), when the player could see either end or the blast, or their own defence or structure was
involved. The AI (`AIController.Space.cs`): a missile defence satellite once any enemy has High Technology or has
fired one, stationed over its most valuable city (a city before a base, then population, skipping one its own
satellite covers); one ICBM at a time, with High Technology, `ICBMUraniumSpare` (2) uranium left after paying, and a
known enemy city or base in range of the building site; fired at once (`FireMissiles`) at the target in range with
the best `MissileValue`: size and visible garrison, times the chance through the defences it knows of, nothing below
`ICBMLeastChanceThrough` (0.5, so a satellite overhead puts it off and a city's own defences do not), nothing with its
own pieces in the blast. `"missiledefence"` follows `"hightech"` in every civic list, bought on its two largest cities
and bases only. Mission Control and `LaunchWindow` name orbits through `Game.OrbitName` ("Right Diagonal"). The
playthrough counts missiles fired, intercepted and landing on a structure, missile defence satellites launched, and
structures with Missile Defence at the end.

**The comms satellite** (the space plan's Part 3). A `CommsSatellite` holds station (production leaves it off the map,
the window's placement prompt and the AI station it, as for the geosynchronous and missile defence ones), lives 40
rounds, sees 10 and needs no upgrade (uranium is the bar), in the menu beside the missile defence satellite.
`Player.CommsCovers(at)` is the one test of its `FootprintRadius` (10, the larger of the gaps): one of that player's own
comms satellites, alive and on its station, so one waiting off the map covers nothing. `Game.SupplyBlocker` steps over
a disrupting sapper on a covered square and goes on along the line, so a second sapper outside the cover still cuts
it; only the mine owner's satellites count, never an enemy's. The map's cut marking, `SupplyLinesThrough` and the
AI's blocker hunt follow, and a covered sapper is not auto-stopped (that would tell its owner, through the Disrupt
button's message, of a satellite it may not see). `IsConnected` is otherwise refreshed only at the round's start, so
placing a comms satellite (`HandleGeosyncPlacement`, the AI's `HandleSatellites`) calls `UpdateSupplyLines` at once.
Vision: `Player.VisionRangeOf(unit)` is the table plus 1 for a unit (not a satellite) inside its owner's footprint,
and fog of war, sentry wake-ups and `EnemiesInVision` all ask it, so they never disagree; because the satellite
already sees its whole footprint from orbit, the extra square only shows on the map at the footprint's rim, and
mostly works through sentries and stop-on-contact. `UpdateSupplyLines(roundStart: true)`, the once-a-round pass in
`ProcessTurnMechanics`, is the only one that counts: `Player.SupplyLinesCut` (lines found cut by a sapper, saved; the
AI's memory that a line has been cut, since it clears blockers within a round or two) and
`Game.LinesKeptOpenByComms` (not saved; the playthrough drains it). Mission Control: "Holds station; protects your
supply lines within 10 squares". The AI (`AIController.Space.cs`) orders one, after a missile defence satellite and
before its orbiting ones, once `SupplyLinesCut > 0` or it has `CommsMinMines` (6) mines, and stations it with
`CommsStation`: the square, among its line squares and mines, whose footprint covers the most squares of its own
supply lines not already covered, nearest the middle of its mines among equals, then by x and y (the middle alone
fell between two groups of mines and covered neither). Its sappers avoid enemy comms cover only as far as a player
could know it (`AIController.KnownCovered`): a comms satellite of the line's owner in sight, or a square within a
footprint's reach of one where its own disrupting sapper left the line still delivering (the map shows that line
uncut). That sapper stands down and moves on (`HandleSapperDisruption`), and the square is remembered for
`CoverMemory` (20) rounds, not saved. An unseen satellite's true position is never used. Before this an AI sapper sat
on a covered line for the rest of the game. The playthrough counts comms satellites launched and the
supply line-rounds a comms satellite kept open.

**Combat window Focus** (top right, or F): `CombatWindow.BattleTile` (the defender's tile, taken when the window
opens) is passed to `FocusRequested`, which both callers in `MainWindow` set to `FocusOnBattle`. The window is modal
and covers the middle of the screen, so the map brings the battle in a quarter of the way across rather than to the
centre, flashes the tile, and moves the combat window to the other side of the screen. The button shows only when
`FocusRequested` is set (not in the preview stills).

**Combat window** (`CombatWindow.xaml(.cs)`) replays a fight already resolved by `Game.CalculateCombat`:life as pips, each round's scores as two opposing bars, lunge and recoil animations. Its contract with callers is fixed and is spelled out in the class comment — in particular the constructor rewinds both units' `Life`, and the callers read `Life`, `AttackerWon`, `DefenderWon` and `AttackerRetreated` afterwards. Change the presentation freely; do not change what those hold when the window closes.

**Cargo: transports and carriers.** The rules are in `Game.cs` (`CanBoard`, `BoardTransport`, `GetUnloadTiles`, `UnloadFromTransport`, `LaunchFromCarrier`), so the player's interface and the AI use the same ones. A unit aboard is off the map at (-1,-1), stays in its owner's `Units`, and has `Unit.CarriedBy` set to its vessel. Boarding and landing each end the unit's move for the turn; a unit lands only on a free neighbouring tile it can stand on (no enemy unit, no structure that is not its owner's), so an assault from the sea takes a turn ashore first. Combat removes a sunk ship in several places; each calls `Game.PurgeLostCargo()` afterwards, which is what removes its passengers. Any new code path that destroys a unit must do the same. In the interface, a land unit boards by right-clicking its own adjacent transport, and a transport puts a passenger ashore by right-clicking adjacent land or through the cargo panel buttons.

The AI ferries through `AIController.HandleFerrying`: it numbers the land masses each turn (`Game.ComputeLandmasses`), treats troops on a land mass with no enemy base or city as idle, loads them, and lands them on a land mass that has one. It builds a transport, whatever its personality, when every enemy is across water — but only a Base with a shipyard can build ships, so an AI holding only its starting City cannot.

**`Empire.exe --self-test <folder>`** (`Services/EngineSelfTest.cs`) checks engine rules on small hand-built maps and writes `selftest.txt`; the exit code is 0 only if every check passes. The project has no test framework, so this is where a rule that can be checked without playing belongs. It currently covers cargo and one AI crossing scenario.

**Start placement** (`Services/StartPlacement.cs`, moved out of `MainWindow` for scenarios; the code and its draws from the seed are unchanged, so every seed gives the map it always gave). Each player is placed near the largest unused land-mass centre only if that keeps a minimum distance from the players already placed; otherwise on the free land tile farthest from all of them (`FindFarthestLandPosition`). Land-mass centres alone are not safe: on a 50×50 map the generator cannot space them, and starts used to land side by side or on the same tile. `Empire.exe --measure-starts <folder>` generates 12 games for every map type, two sizes and three player counts and writes the closest pair of starting cities per case to `starts.txt`; run it after touching map generation or placement.

**Icons and the message log.** Messages and labels throughout the code are still written with a leading emoji (`"💥 Enemy mine destroyed!"`). They are converted at the point of display, not at the ~80 call sites:

- `Themes/Icons.xaml` holds the icon set as `Geometry` resources keyed `Icon.<Name>` (filled shapes on a 24×24 grid). `Services/Glyphs.cs` owns the one table that maps an emoji to an icon name; `Glyphs.TrySplit` strips the emoji and returns the icon. To add an icon, add the geometry and a line in that table.
- `MessageLog.AddMessage` splits each message into `Text` + `IconKey`, turns `=== Turn N begins ===` into a divider row, and exposes `Items` (an `ObservableCollection`) that the log view binds to once. Messages from `Game.ProductionMessages` go through `MainWindow.AddEngineMessage`, which lets the log infer the type (and so the colour) from the emoji, because the engine queue carries no type.
- In the info panels, code keeps assigning emoji-prefixed strings to `TextBlock`s; `MainWindow.QueueGlyphPass` (called from `SelectUnit`, `SelectStructure`, `SelectTile`) runs `Glyphs.ApplyToTree` afterwards to swap them for inline icons. Static XAML headers and buttons are converted once in the constructor. Elements inside control templates, and emoji in the middle of a string (build-menu costs), are not converted.
- List rows in the structure panel are elements built by `MakeUnitRow` / `FillProductionQueue`, not strings. The handlers read those lists by `SelectedIndex` only; keep it that way.

**Map navigation.** All zooming goes through `MainWindow.SetZoom`, which rebuilds the renderer for the new tile size and then restores the scroll position so the map point under the anchor (the pointer for the wheel, the viewport centre otherwise) stays put; it refuses to zoom while a unit is sliding or an AI replay is running, because elements on the effects layer are placed in pixels of the current tile size. The mouse wheel zooms (it no longer scrolls), the middle button drags the map, and so does the left button once the pointer has moved `DragThreshold` (6 px) with it held, and the arrow keys scroll three tiles. Because of that drag, a left click on the map acts when the button comes *up* without a drag (`MapScrollViewer_PreviewMouseUp` → `HandleMapLeftClick`); `MapCanvas` has no `MouseLeftButtonDown` handler, and giving it one again would make every drag start by selecting, moving or attacking. The minimap (`MapRenderer.RenderMinimap`, two pixels a tile, redrawn with every `RenderMap`) shows what the player knows of the map; `UpdateMinimapViewport` keeps its white box in step with the scroll position, and clicking or dragging on it re-centres the view. The map is still one bitmap of the whole map: at 150×150 tiles and 64 px that is about 350 MB, and drawing only the visible part remains undone.

**Resource icons** (`Services/ResourceArt.Icon`, the one place that picks them). Pixel style: `sprites.json`
"resources", the packs' coin (Tiny Town 93) and fuel can (Tiny Battle 192), and a steel ingot and uranium canister
drawn in `PixelPainter`; shown at whole multiples of 16 (16 in the top bar and chips, 32 in the Economy window, half a
tile on the map). Classic: `ResourceDefinition.IconPath`. The top bar, yield chips, Economy window and map all ask it,
and the top bar is rebuilt when the style changes.

**Top bar.** A wrapping row (`WrapPanel`): turn, player and resource chips first, then each button on its own, so on a
narrow screen the buttons move to a second line instead of being drawn over the chips (in the old two-column grid the
Market button already covered a chip, and icons made every button wider). Buttons carry an icon from the game's own
vector set (`MainWindow.IconLabel`, `LabelTopBarButtons`; Themes/Icons.xaml): no icon pack was needed.

**Economy window** (top-bar Economy button;`Services/Economy.cs` builds the lines, `EconomyWindow` lays them out).
A card per resource: income by source ("1 – City", "2 – Mines", "1 – City on oil", stopped lines faded with the
reason), then upkeep by unit type ("3 – Armies Free", "2 – Tanks −0.8"). Built only from
`Player.StructureYields` and `Upkeep.Assess`, the same sources the top bar adds up, so a card's total always
equals the chip's "+income −upkeep"; the self-test checks that. Units a home keeps for nothing are listed once,
under gold, as Free. Nothing in it changes the game.

**Resources toggle** (top bar, off by default;`MapRenderer.ShowResources`). Every resource the player has seen,
explored tiles included (fainter), gets a frame in the resource's colour and a badge in the top-right corner (a
dark disc, a rim in that colour, the icon), drawn after the units so a unit on a deposit no longer hides it.
Uranium only with High Technology. The badge stays inside its tile (`DrawResourceHighlight`). The always-on small
icon is unchanged.

**Hover strip and clickable log.**`MainWindow.UpdateTileHint` fills a strip at the bottom-left of the map with what is under the pointer (terrain, cost for the selected unit to enter, the defender's combat bonus, resource, owner, structure, units), limited to what the player can see; an enemy spy in disguise is named as the Army it appears to be. The terrain bonus shown is `Game.GetTerrainDefenseBonus`, the one combat uses; `Tile.GetDefenseBonus` returns percentages that no fight reads, so do not show it. `MessageLog` records the first `(x,y)` in a message as its `Location`, and clicking such a message in the log centres the map there.

**Keyboard shortcuts** (`MainWindow.HandleCommandKey`, table in `UnitCommandKeys`). A shortcut raises `Click` on the button it stands for, and only when that button is visible and enabled, so a key can never do what the mouse could not and each command keeps one implementation. Add a shortcut by adding a row to the table; the tooltip and the F1 list are built from it. Space (Next Unit) is taken in `Window_PreviewKeyDown`, ahead of the focused control, because a focused button would otherwise treat Space as a click on itself. Keys are ignored while focus is in a text box or combo box.

**Checking map drawing without playing:** `bin\Debug\net8.0-windows\Empire.exe --render-preview <folder>` (`Services/RenderPreview.cs`, dispatched from `App.OnStartup`) renders a hand-made sample map with every terrain, a coast, a bridge, all fog levels and a sample of units at 16, 32 and 64 px, writes PNGs plus `timing.txt` (20 full renders of a 100×100 map) a still of the combat window (`combat_window.png`), the icon sheet (`icons.png`) and two stills of the whole main window with a sample log and an info panel open (`window_structure.png`, `window_unit.png`; these start a real small game through `MainWindow`'s internal preview constructor). Stills show layout only, never animation. It exits without showing a window. Add new map features to that sample so they can be inspected the same way. The main window is opened from `App.OnStartup`, not `StartupUri`, so this switch can run without it.

**"Deterministic" means no hidden rules, not reproducible runs.** Every `Random` in the project (combat, AI, map setup) is unseeded and created at its point of use, so a game cannot be replayed from a seed. Verifying a combat or AI change means reasoning about the formula or playing several rounds, not comparing two runs.

## Key Domain Models

**Unit hierarchy**: `Unit` (abstract) → `LandUnit` / `SeaUnit` / `AirUnit` / `Satellite` → concrete types (Army, Tank, Artillery, Sapper, Miner, Spy, Fighter, Bomber, Tanker, Destroyer, Submarine, Carrier, etc.). Each subclass defines movement costs, terrain restrictions, vision range, attack/defense stats, and fuel rules (air units crash at 0 fuel).

**Structure hierarchy**: `Structure` (abstract) → `Base` (has Shipyard, Barracks, Airport, MotorPool; 10 production pts/turn), `City` (no Shipyard; 8 pts/turn), and `Mine` (built by Miners on mineable resource tiles; no production queue). All structures have `Population` (populace) that grows per turn — Bases +1, Cities +2, Mines +0.5 — plus HP and healing.

**Map & Tile**: `Map` holds a `Tile[,]` grid and owns A\* pathfinding (`FindPath`). `Tile` stores terrain type, resource type, owning player, structure reference, and the list of units currently on it. Movement costs and defense bonuses are computed on `Tile`.

**Player**: Owns `List<Unit>`, `List<Structure>`, `RehomeTransitOrders`, fog-of-war (`Dictionary<TilePosition, VisibilityLevel>`), and resource totals. `Player.UpdateVision()` recalculates fog each turn using Bresenham line-of-sight (mountains block sight).

## Single Sources of Truth (edit these, not call sites)

- **Resources** — `Models/ResourceDefinition.cs` holds the registry of all resource types (Gold, Steel, Oil, Uranium): display name, mineability, mine HP, yield/turn, icon, color. Adding a resource starts here.
- **Unit build costs** — `UnitProductionOrder.Costs` (in `Models/UnitProductionOrder.cs`) is the canonical per-resource cost table read by both the player build menu and the AI. Populace consumed per unit is `UnitProductionOrder.PopulationCost` (Army/Spy 4, Miner 2, machines 0).
- **Civic upgrades** — `Services/CivicUpgrades.cs` (static class): populace-purchased upgrades, per city or base (Industry, Fortify, Watchtower, Housing, Treasury, Conscript, Repair, Hydrogen Bomb, Missile Defence) and for the whole empire (Military I/II, High Technology 1 and 2, Market, Roads, Highways). Their names, prices, texts, blocked reasons and purchase are all there (`AllKeys`, `Describe`, `Offer`, `Purchase`).

## Core Game Systems

**Turn flow**: `Game.NextTurn()` advances the player index; when a full round completes, `ProcessTurnMechanics()` runs: remove destroyed mines → `UpdateSupplyLines()` → `UpdateSiegeStatus()` → per-player (sentry checks, resource income, air fuel burn, movement restore, automatic orders, sapper building, dead-unit cleanup, structure healing, production and populace growth) → rehome-transit orders → satellites age and move. Elimination is not in this list: `CheckForEliminatedPlayers()` runs at the end of each computer player's turn, so a power whose last unit (a satellite burning up, say) goes in the round's mechanics is marked out one turn later. AI players receive income scaled by `Game.AIIncomeMultiplier` (0.75–1.5 by difficulty, from `GameSettings.GetAIBonusMultiplier`); that is the only thing difficulty changes in the engine.

**Economy**: Income comes from owned structures and Mines built on resource tiles, but only if a supply line connects the mine to the owner's network. A city or base standing on a resource tile is paid that tile's yield, as a mine there would be (a mine cannot be built on an occupied tile, so the resource used to be lost); siege stops it with the rest of the structure's income, and uranium needs High Technology. All of this is `Player.StructureYields`, the one place for what a structure makes: income adds up its paying lines, and the structure panel shows each line as a chip (struck through with the reason when not paid). Sappers can disrupt supply lines (a disrupting sapper is immobilized). Connected mines transfer to the victor when their city/base is captured.

**Siege**: Occupying all 4 cardinal tiles around a city/base besieges it, cutting its resource flow (`UpdateSiegeStatus`).

**Combat**: Each round both sides roll 1–100 and add Attack × `Game.StatWeight` (5), minus the opponent's Defense × the same weight, plus the situational bonuses, which are not weighted: unit matchup, veteran status (+5), terrain defense, structure/garrison. An attack runs at most `Game.MaxRoundsPerAttack` (3) rounds, so a `CombatResult` can come back with both units alive and neither `AttackerWon` nor `DefenderWon` set; every caller must treat that as "the fight broke off", not as mutual destruction. Attacks on structures (`AttackStructure`) do not use the weight. The numbers that shape a fight come from one place, `Game.GetCombatTerms`; `CalculateCombat` rolls against them and `EstimateCombat` computes the exact odds from them (`EstimateStructureAttack` does the same for `AttackStructure`). Change a combat rule in `GetCombatTerms`, not in either caller, or the odds card shown on hover (`MainWindow.UpdateAttackOdds`) will stop matching the fights; the self-test compares the two. Artillery attacks are ranged with no counter-attack. All combat math is in `Game.cs` (`CalculateCombat`, `AttackStructure`) — touch nothing else when adjusting balance. Results are stored as `CombatResult` objects and replayed in `CombatWindow`. Structures suppress healing for 2 turns after being attacked (`ProcessStructureHealing`).

**AI**: Personalities (Balanced, Aggressive, Defensive, Buildup, Naval, Aerial) are loaded from `AIPersonalities.txt` in the app directory — the file is auto-created with defaults at first run (`AIPersonality.LoadPersonalities`). `Services/AIController.cs` drives AI turns; whom it fights, and how hard, follows its feelings towards each power (below). Prefer editing the data file over hardcoding personality values.

**Feelings between powers** (`Services/Relations.cs`, the plan's Part 1; the user's rule: "a feeling of 50 to 100
makes them 'on the same side', less than 50 would make them hostile (more hostile towards zero, never below zero)").
`Player.Feelings` maps each other power's id to 0..100 and is directional; `Relations` is the one place that reads and
changes it: `Feeling`, `Adjust` (clamped), `IsFriendly` (a towards b at least 50), `Allied` (both ways),
`Hostility` (0 when friendly, rising to 1 at 0). A feeling nothing has set is `Unset` (30, hostile): hand-built test
games and saves from before feelings behave as every game used to. Random games are seeded in
`MainWindow.InitializeGame` by `SeedRandomGame`: 15 to 45 for each directed pair from the map seed, through a
generator of its own (the map's `rand` is untouched, so every seed still gives its old map), 10 cooler for an
Aggressive power and 10 warmer for a Defensive or Buildup one, never above 49: everyone starts hostile.
*Events*, the plan's starting numbers, kept as constants there: an attack (`Game.CalculateCombat` and
`StrikeStructure`, so every fight and strike, a fight the player breaks off included; a steered fall on whoever is
under it; an ASAT kill) lowers the victim's feeling 10 and the attacker's 3; a capture 30 (hooked in
`TransferConnectedMines`, which every capture site calls once with both owners); a nuclear strike (an ICBM at launch,
on the owners of anything in its blast; a hydrogen bomb) 50 for the target and 10 for everyone else. Every
`CommonEnemyEvery` (3) rounds, two powers both below 30 towards the same third gain 1 towards each other, up to 75
(`RoundPassed`, from `ProcessTurnMechanics`; the pairs are found before anything changes). `Player.Drift` is a
scenario's slow change per pair (`FeelingDrift`, -1 every 4 rounds); random games have none. A feeling below 50
with a downward drift is not warmed by a common enemy, whether it began there or was worn down (WWII Europe, below). *Crossing 50*:
falling below is `NewsKind.WarDeclared`, or `Betrayal` (an ENN special report) when the two were allied; the blame
goes to the other side when the one falling was wronged (attacked, robbed, struck, betrayed); and whoever is turned
against has its feeling back dropped to 20, set silently so one story tells it. Rising to 50 when the other already
is: `PactSigned`. All three are world news between powers the player knows of (`NewsEvent.KnownTo`: the two, and
anyone who has met both), always with a commentator; Gen. Pattoff alone is dry about them. The revenge counter
`AggressionLevelTowardsPlayer` is gone; losses lower the feeling instead.
*The AI never attacks or targets a power it feels 50 or more towards*, whatever that power feels back: every enemy
search asks `AIController.IsFoe` (units, cities, bases and mines; bombing; ICBMs and the front its drops and missile
builds go by, `KnownEnemyHoldings`; crash steering, which counts a friend's pieces against a square as its own;
sappers, which also keep off squares a friend's line crosses; spies; shuttle drops; ferrying targets; supply-line
blockers; lost cities to retake), `ExecuteCombat` refuses a friend as a last guard, and the ASAT pass in the engine
skips a friend's satellites for everyone. A *threat* (home defence, safe building sites, the missile shield) is
anyone not allied. Where the old counter weighed targets, `Hostility` does: +0 to 20 on an assault score, a grudge
at 0.6 (Balanced presses on), a counter-attack at 0.8 (Defensive). *Allies*: `Player.UpdateVision` adds what each
ally's own units and structures see (`MarkSight`, worked out afresh, never copied from the ally's fog, which would
pass on a third power's sight); the players reach each other through `Player.Peers`, a field the `Game` constructor
sets (a property would be walked by the save and `GraphDump`). Sentries and route stops ignore allies. The AI's
`MoveToward` shares an ally's square but never a city or base (nor does `RandomMove`, an idle army's step, which did
until the WWII scenario's playthrough found an Italian army in Vienna), nor the square an ally's sapper is building a base
on, and stops at anyone else's. Sharing opened two holes the first playthrough found, both closed: a winner advanced
onto the beaten unit's square beside that unit's ally (the AI's `ExecuteCombat` and the window's attack now advance
only onto a square nobody else holds, a disguised spy aside), and a base finished under an ally's army
(`CompleteBuildBase` now waits until the square is clear). *The player may attack
anyone*: `MainWindow.ConfirmHostileAct` asks first ("This ends your alliance with ...") before every act against a
power that feels friendly towards them: the unit attack, the attack on a mine or a structure, walking into a ruined
city, a bombing run, an ICBM, a steered fall, a shuttle landing beside a city or base, and a sapper's Disrupt; the
blast questions name only what the player can see (`KnownOwnersAt`). Yes calls `Relations.Betray` (that power's
feeling towards the player drops to 20) and runs the news. Clicking an ally's unit is an attack, asked about, not a
move onto its square. *Game over*: when at least two powers hold cities or bases and every one is allied with every
other (`Relations.OnlyAlliesRemain`), `CheckForEliminatedPlayers` says so once and the window ends the game
(`CheckForGameOver`; `GameOverWindow` takes a subtitle): a shared victory if the player is among them. A single
holder is left to the old rule. *Saved* explicitly (`"feelings"`, `"drift"` as "amount/every"); the save
self-test checks both. The **Diplomacy** window (top-bar button beside Economy, built like `EconomyWindow`) shows a
card per power: its feeling towards the player and the player's towards it ("as your actions show"), each a bar from
red to green with a tick at 50, its standing, and whom it is allied with among powers the player knows of;
`--render-preview` writes `diplomacy_window.png`. The playthrough counts wars declared, pacts signed, betrayals,
alliances standing at the end and squares allies shared, ends a game when only allies remain, writes the final
feelings table into each game's file, and flags allies sharing a city.

**Neutral countries** (`Player.IsNeutral`, the plan's Part 2; the user's decision: neutrals such as Spain or Sweden
are "neutral cities" that sit on the map, defend themselves, never attack and can be captured, and take none of the 8
colours). Random games have none; a scenario makes them (Part 3's importer) with `Game.AddNeutral(name)`, which appends
the neutral after every power so its id is its place in `Players` (much of the code reads `Players[ownerId]`), as a
computer player (`IsAI`: code that looks for the human takes the first that is not) with no personality or stores, and
`Game.AddNeutralCity(neutral, at, name, armies)`, which names the city itself and garrisons it through `Game.Garrison`:
land units stand on the city's square up to `MaxUnitsPerTile` (only those fight; an attacker must beat them before the
walls) and the rest are kept inside, where they add to the walls and are lost with the city. *No turn*: `Game.NextTurn`
steps over neutrals, still ending the round once per wrap, so the window's AI loop needs nothing;
`AIController.ExecuteAITurn` returns at once for one as a second guard (after clearing `MovesThisTurn`); the
playthrough, which calls `NextTurn` once a seat, counts seats without them, as must any loop that does the same. *Nothing else either*: in `ProcessTurnMechanics` a neutral only clears its dead
and heals its cities (no income, market, upkeep, fuel, orders, production or populace growth). *Feelings*: towards a
neutral, and its own, an unset feeling reads `Relations.NeutralDefault` (50) rather than `Unset`, so it is nobody's
target until a scenario or a fight lowers it, and the AI's `IsFoe` already does the rest; the neutral's own 50 is why
the first attack on it is a declaration of war. `Relations.Allied` is false with a neutral whatever the numbers (no
shared sight, squares or pacts); neutrals take no part in the common enemy, as either side or the enemy, drift never
moves a neutral's own feeling, and a nuclear strike on someone else leaves them unmoved. A neutral's units are no
threat (`IsThreat`), wake no sentry and stop no route: they never move. *Never out, never counted*: `IsPlayerEliminated`
is false for a neutral (so no elimination path or message reaches one; `MarkEliminated` refuses too), `Relations.Holders`
leaves neutrals out, and the window's victory test is `Game.AllRivalsEliminated`, which ignores them. The market does not
count them among those trading, the war report and first contact leave them out, and a war on one is news to anyone
who has met the other side (`Relations.Tell`: a neutral is known to all). *ENN* names a neutral bare ("Helvetia"), tells
taking its city as "Emperor X has occupied Bern, until now held by neutral Helvetia." and a war on it as one on a
neutral that "does not strike back". *Colour* is decided by `IsNeutral`, never the id (a neutral at 6 or 7 would be cyan
or pink): `MapRenderer.Paint(players, ownerId)` gives `NeutralPaint` (8, one past the table), for which `PlayerColor`
gives `NeutralColor` (200 grey, lighter than the mountains' 140); the renderer, minimap, pixel pieces, city scenes,
combat window, hover strip and the window's owner brushes all go through it (`MainWindow`'s two private copies of the
colour table are gone). The window's hostile-act question names a neutral's neutrality, not an alliance ("Violate
Neutrality"); the Diplomacy window gives neutrals no card and names them under its explanation. Saved by reflection.
A capture renames a taken city after its commander (`NextCityName`) in a random game; a scenario game keeps its
names (`Game.KeepCityNames`, below), so an occupied Oslo stays Oslo. The self-test's "Neutral countries" section checks all of the above, each
check seen to fail against a mutation except two that only confirm the engine's own rules reach a neutral (a garrison
kept inside adds to the walls; one on the square fights back); "never attacks" is run first with the flag off, and that
power does attack; the playthrough's eighth game is the first again with four neutrals (two that
every power feels 30 towards, two left at 50), audited for a neutral that takes a turn, moves, earns, builds or is
marked out, or is harmed while every power felt 50 or more towards it, and counts neutral cities occupied and wars on
neutrals. `--render-preview` writes `neutral_classic_32.png` and `neutral_pixel_32.png`.

**Scenarios: `.scene` files** (the plan's Part 3; the user asked for "a way to have users create their own
scenarios. Their own map, with their own leaders with fixed or random starting positions and holdings", in a file
"easily generated by a human"). `docs/Scenario-Format.md` is the author's reference and `Scenarios/Example.scene`
(copied beside the exe by an `Empire.csproj` glob, as `Resources` is) the commented example; keep both in step with
the parser. *Reading*: `Services/ScenarioFile.cs` `Parse(text)` gives a `Scenario` or every `ScenarioError` (line,
message saying what to write instead) sorted by line, never a partial result; `Load(path)` also builds the scenario
once (`Check`) to find what only a build can (no room around a square for a line's units, a `ScenarioException`
carrying the line). Two passes: lines are collected with their numbers, then names are resolved, so a line may name
something further down, and the map checks run against a scratch `Map` with the game's own coast rule and
`Tile.CanUnitEnter`, so the parser and builder cannot disagree. Unit names are `Economy.Name`'s (now internal),
upgrades `CivicUpgrades.Name`'s or keys, case-blind, units plural or not; space pieces and ICBMs cannot be placed,
aircraft must start inside a city or base, and barracks (10), airport (6) and shipyard (3) limits are checked. A new
keyword needs the parser, the doc and a self-test error case. *Building*: `Services/ScenarioBuilder.cs` `Build(scenario,
settings)`, in this order: terrain, `StartPlacement.MarkCoastalWater`, resources; the players (the human's power,
`GameSettings.ScenarioPower`, first as player 0, the rest in file order, all AI; then neutrals by `AddNeutral`); every
fixed holding (capital first in its owner's list; `Game.AddMine` for mines); upgrades through `CivicUpgrades.Grant`
(the effect half of each `Buy*`, which now pays and then calls it, so the two cannot drift; no cost, no news),
*before* any unit, so Military I/II reach each unit once through `ApplyMilitaryUpgrades`; units (`units at` spills a
full square onto the nearest squares, ring by ring, within `ScenarioFile.SpreadRadius`; `units in` stores them as
production would; every unit gets a home); random starts last, in file order, by `StartPlacement.ChooseScenarioStart`
(a seeded pick among free squares in the region that keep `WantedSpacing`, farthest only as the fallback: on a fixed
map the farthest square is always the same one) and `FoundStart`, the random game's own start; then `Roads.Update`,
`UpdateSupplyLines` and feelings, written directly (not `Relations.Adjust`, which would report wars nobody declared).
Holdings, units and random starts go in file order, never player order, so the same file and seed give the same map
whichever power the human takes. *Feelings*: `default` (30 without one) is for pairs of powers; a pair with a neutral
that the file leaves alone is not written, so it reads `Relations.NeutralDefault` (50), unless `default neutral`
says otherwise: otherwise `default 30` would make every neutral a target. Drift goes into `Player.Drift`. *Leaders*:
`Player.Name` is the leader (or the power's name), `Player.Country` the power, `Player.Title` the title ENN puts
first (`NewsDesk.Name`, `Welcome`; "Emperor" by default, so random games and old saves are unchanged; empty for a
scenario power with no title line, which ENN names bare). *Colour*: `Player.Colour` (-1 = by place) is resolved inside
`MapRenderer.Paint`, because the human's choice reorders the ids; `Scenario.Colours` gives each power its line's
colour or the first free one in file order (`MapRenderer.ColourNames`). `DiplomacyWindow`, `MissionControlWindow` and
`LaunchWindow` (an optional `paint` argument from the window) used to take a raw id and now go through it. *Names*:
`Game.KeepCityNames` (saved) makes every capture site keep the place's name through `Game.NameOnCapture` (three in
`MainWindow`, three in `AIController`); random games still rename. *Turn limit*: `Game.TurnLimit` (saved);
`CheckForGameOver` and the playthrough end the game when `TurnLimitReached`, the most cities and bases winning
(`TurnLimitLeaders`, ties shared, neutrals never). *Start form*: the Scenario... button and `LoadScenario(path,
power)` (separate from the file dialog, for the stills and the self-test) show the name, description and a list of
powers (colour, leader with title, playstyle, starting allies), or every error with its line, and disable Start; the
map type, size, opponents, resources, starting stock and commander name are disabled and faded (the theme draws a
disabled box like an enabled one), and the seed stays open only when a power starts at random. `StartChoices`
remembers the file and power. *Window*: `InitializeGame` calls `LoadChosenScenario` (re-reads the file; a broken
one is reported and a random game started instead, or throws in the preview), builds, and sets the settings'
commander name, map size and opponents from the game; the random path is `StartRandomGame`, the old code unmoved;
a scenario game opens on the player's capital. The self-test's "Scenarios (.scene files)" section checks a sample
scene's exact build, the human's choice moving nothing, random starts and seeds, kept names (through all three AI capture
paths), the turn limit, the save round trip, 40 error cases by line and message (typos of too many digits included), the shipped example and the start
form; `--render-preview` writes `scenario_example_classic_32.png`, `scenario_example_pixel_32.png`,
`scenario_diplomacy.png` and `start_form_scenario.png`; the playthrough's ninth game plays `Example.scene` with every
power on the computer, flags a scenario city that is renamed, and counts scenario places in other hands.

**WWII Europe, September 1939** (`Scenarios/WWII-Europe-1939.scene`, the plan's Part 4; `ScenarioFile.WwiiEurope`):
120 x 80, 11 W to 49 E and 71 N to 35 N, six powers and sixteen neutrals. *Made by a script*:
`tools/make_wwii_europe.py` (Python, standard library only, nothing downloaded) holds the coastlines as hand-written
polygons and writes the whole file; it is in `tools/`, not beside the scene, because everything in `Scenarios/` is
copied to the output. One function, `square(lon, lat)`, places the land and every city, mine and army, so they agree;
`place()` moves a place whose own square will not do (Helsinki's gulf, a port without sea) to the nearest that will, and
says so. A square is wider than any strait, so the straits are cut in the script's `PATCHES` table, as chains of sea
squares side by side (armies and ships both step diagonally). **Correct the script, not the scene**: the scene's last
line is a hash of what the script wrote, and the script refuses to overwrite a file edited since (`--force` does).
`--check` only checks. It refuses to write a map on which Britain is joined to France, tanks cannot reach Rome, or a
line of units is more than a square's 3. *Choices to know*: coal is steel; Baku (49.9 E) is drawn on the map's edge;
any feeling below 50 is war to this engine, so Italy is at exactly 50 with Britain, France and Poland, both ways, to
stay out until somebody strikes (the plan's 45 had it fighting from round 1; 50 also makes them allies, sharing sight,
as the engine has nothing between the two); pairs the plan did not name
are 40, not 30, so that no two powers start with a second common enemy; the USSR covets Finland and the Baltic
States, and Italy Greece. *The German-Soviet pact*: the plan's drift of -1/4 never broke it, because both hate Poland and
the common enemy gives +1/3; Germany's is -1/2 and the USSR's -1/3, so Germany breaks it, around round 30. That
exposed a fault in `Relations.RoundPassed`: when drift had just worn a pact below 50, the next common-enemy point mended
it and it broke again, so ENN declared the same war three times. A feeling with a downward drift that is already below
50 is no longer warmed by a common enemy. *Size*: about 200 units at the start and 900 in the middle game; the
playthrough's log gives the time a round takes (game 10) and each power's first-round income and costs. The self-test's "The WWII Europe scenario"
section looks places up by name; `--render-preview` writes `scenario_wwii_classic_16/32.png`,
`scenario_wwii_pixel_16/32.png`, `scenario_wwii_diplomacy.png` and `start_form_wwii.png` (the last two also `_pixel`).

**Production**: a structure adds its points each round (Base 10, City 8, more with Industry); when the total reaches the item's `TotalCost` the unit is created and what is left over carries to the next queued item (`Game.LeftoverProduction`). With nothing queued the leftover is dropped, and capture resets a structure's progress to zero.

**Piece rules** (all checked per unit type in `--self-test`; a new unit type fails the first movement check
until it is given a row there):
- *Who may attack whom* is `Game.CanAttack` (units) and `Game.CanAttackStructure`. The player's attack, the odds
  card, the AI's `ExecuteCombat` and a bomber's strike all ask it. Unarmed pieces (Attack 0: Transport, Tanker,
  Sapper, Miner, satellites) cannot attack; a submarine attacks ships only; only ships can attack a submerged
  submarine. Add a new restriction there, not at a call site.
- *Submarines*: `Game.Submerge` / `Game.Surface`, never the flag directly. `Submarine.AirLeft` starts at
  `MaxAir` (4 rounds); `Game.TickSubmarine` uses one each round spent under, surfaces the boat at zero, and
  refills it on a round begun on the surface or in a shipyard. Attacking surfaces it.
- *Hidden units*: `Game.IsHiddenFrom(unit, viewerId)` is true for an enemy submerged submarine the viewer has not
  detected (`IsSubmarineDetected`: any of the viewer's units or structures alongside, or a Destroyer within
  `SonarRange` 2). **Any code that looks for enemy units on a tile on a player's behalf must filter with it**:
  the renderer gets them through the `hiddenUnits` set built in `MainWindow.RenderMap`, and the hover strip,
  odds card, tile panel, sentry wake-up, AI replay and all eight AI enemy searches already do. Because anything
  alongside detects it, a unit can never step onto a tile whose submarine is still hidden from it.
- *Patrol boats* are coastal craft: on `TerrainType.Ocean` a tile costs `PatrolBoat.DeepWaterMoveCost` (1.5) and
  Toughness counts at `DeepWaterToughness` (0.6) in `Game.GetCombatTerms`.

**Routes, stacking and fuel**: a tile holds up to `Game.MaxUnitsPerTile` (3) of one player's units, satellites
not counted, for manual moves and for routes and patrols alike (`TileIsFullFor`). `Game.RouteHoldReason` says
why a routed unit has stopped with movement left; the unit panel shows it. Aircraft burn one fuel at the start
of each round in the air; the player is warned at 1 and told of a crash. A patrolling aircraft refuels by touch
and go at any of its owner's bases or cities on its route (no hangar space needed) and, when its fuel is down to
the flight home plus one round, leaves the route to refuel and then resumes (`AutomaticOrder.RefuelDetour`).

**Patrols**: a patrol's route is `Game.PatrolCircuit(start, waypoints)`: the start, then each waypoint once, up to
`Game.MaxPatrolWaypoints` (8). The engine goes round it and wraps from the last waypoint to the start. (It used
to be start, A, B, A, start with two waypoints at most, which looked like bouncing between the first two.) An
aircraft's start is its base, so it refuels once a lap. `Game.ProcessPatrolOrder(Unit)`, driven by
`unit.CurrentOrders`, is a legacy path nothing in the window sets.

**Bombing**: a Bomber's attack on a structure does not use the attack-versus-defence roll. It hits by the size of
the target (`Game.BombHitChance`: City 95%, Base 80%, Mine 70%) and a hit does `StructureDamage` (6 to 14, the
structure's defence bonus ignored); `AttackStructure` and `EstimateStructureAttack` both branch on `Bomber`, so
the bomb sight, a direct attack and the AI all follow it. Before take-off the window asks
`Game.BomberMissionFuel` and, for each chosen escort, `Game.EscortMissionFuel`, and warns of a suicide mission:
the bomber needs rounds-out plus rounds-back of the fuel actually in its tanks (checked against the engine in
`--self-test`); an escort is brought home when the bombs fall, so it needs the outward leg only. A tanker on
the mission refills the bomber and escorts every round (it used to do nothing but double the permitted range).
Only a tanker that really flies counts (`Game.TankerAloft`: asked for, attached and alive). The screen offers one,
and the launch takes it, by the same search (`Game.FindMissionTanker`: beside the bomber on the map, then in the
airport of the owner's city or base beside it). Before v0.75's wiki review the screen also offered a tanker in an
adjacent airport, the launch looked only on the map, and the run went with none but was still refuelled every
round, since a missing tanker counted as alive.
The **hydrogen bomb** is a civic upgrade (`CivicUpgrades.BuyHydrogenBomb`: High Technology, Industry at the
structure, 15 populace, 4 uranium) held as `Player.HydrogenBombs`, one at most. Armed in the mission panel, it
is spent at take-off (`AutomaticOrder.HydrogenBomb`; a cancelled run returns it) and at the target destroys every
enemy unit a bomb can reach on the tile and does `Game.HydrogenBombDamage` (100) without fail
(`Game.DropHydrogenBomb`). The AI neither buys nor uses it.

**Steel, oil and the market.** People are paid for in gold; machines mostly in steel and oil
(`UnitProductionOrder.Costs`: a tank 1 gold and 5 steel, a battleship 2 gold, 16 steel and 8 oil). Build *time*
is no longer read off the gold price: it is `UnitProductionOrder.Effort` (the old gold prices), so nothing builds
faster for being cheaper in gold. Add a unit to both tables. Fortify, Watchtower and Repair take steel as well as
populace, and so their `Buy` methods take the owning `Player`; repairing a unit in a hangar or shipyard takes 1
steel per point of life (`MainWindow.PaySteelForRepair`). The **Market** civic upgrade (`Player.HasMarket`,
`Services/Market.cs`, `MarketWindow`) trades steel, oil and uranium for gold, by hand or through
`Player.MarketCeiling`: whatever a player holds over a ceiling is sold at the start of their turn, after income
and before upkeep (`Market.AutoSell` in `ProcessTurnMechanics`). A price follows scarcity, `Market.SellPrice`:
what all players hold plus the market's own stock (`Game.MarketPool`), per player still in the game, against
`NormalSupply`; between a tenth of and twice `BaseValue`. Selling moves goods to the pool and so does not move
the price; using a resource up does. Buying costs `BuySpread` (2) times the sale price and only what the pool
holds can be bought. `Market.Settle` sells a tenth of the pool on each round. **That last rule was needed:**
without it, played out, the pool reached three to four thousand of each by round 400 and both prices sat on the
floor. The AI buys a market early, sets ceilings of 60 (`Market.AiCeiling`) and buys steel or oil it is short of
(`Market.AiBuyShortfalls`). ENN runs a Market Watch when a price has moved a fifth, at most every 5 turns
(`Game.GatherNews`, `NewsDesk.MarketWatch`).

**Upkeep and homes** (`Services/Upkeep.cs`, the one place for the rates and rules; the engine, the window, the
help screen and the AI read it). Every unit has a home, `Unit.HomeStructureId`: the city or base that built it
(starting units: the starting city; a conscript: where it was raised; a miner built at a mine: none). This is
not `AirUnit.HomeBaseId`, which only says which hangar an aircraft is parked in. A city keeps 3 army-type units
(Army, Spy, Sapper, Miner) and 1 machine for nothing, a base 2 army-type units, a mine none, a structure under
full siege none; the dearest machine takes the machine place. Everything else pays each turn, straight after
income (`Upkeep.Charge` in `ProcessTurnMechanics`): army-type 0.2 gold, a machine 0.4 gold, a heavy one (Bomber,
Carrier, Battleship, Submarine, satellites) 0.8; a machine also burns 0.25 oil (heavy 0.5) **only if it takes oil
to build**, so tanks, guns and patrol boats burn none and a player with no oil well can still move them.
Fractions are kept as `Player.UpkeepCredit`. A home is looked up among its owner's *current* structures, so a
captured or destroyed home simply stops supporting; nothing is cleared at the capture sites. When the bill
cannot be met the cheapest units are paid first; the rest are `UnpaidGold` / `UnpaidOil` for the turn: no gold
costs 1 life (never the last) and no repairs, no oil means 0 movement (an aircraft in the air loses a life
instead), and `Player.InDeficit` stops all production. The player is warned one turn ahead. To cut the bill:
`Game.SetHome` (on or beside a city or base; the Rehome convoy also sets it) or `Game.DisbandUnit`. The AI
does both on paper at the start of its turn (`Upkeep.AiBalanceBooks`) and will not build what it cannot keep
(`Upkeep.AiCanSustain`): it keeps `AiSavingShare` (30%) of its income back from upkeep, and builds past that
only out of a war chest of `AiReserveTurns` (20) turns of the shortfall. **These numbers were set by playing whole
games (`--playthrough`), and belong together with the city and base wall defence (`City.WallDefense` 50,
`Base.WallDefense` 35; they were 75 and 50).** At the first rates (0.5 / 1 / 2) with the AI building up to its
whole income, every player's gold sat at zero from about round 70 and no city fell in 400 rounds; lower rates
alone raised armies but changed neither. Change one of the three and replay before trusting it. A save from before homes existed gets them on load (`AssignMissingHomes`).

**Enterprise News Network** (`Services/NewsDesk.cs`). The engine records facts with `Game.Report(NewsEvent)`:
a fight that cost a unit (end of `CalculateCombat`; the combat window sets `Retracted` when the player breaks
the fight off; a fight both units lost records the defender's owner as `OtherId`), a hydrogen bomb, an aircraft
out of fuel, a base or bridge finished (`CompleteBuildBase` / `CompleteBuildBridge`, told by the nearest other
city or base, because the new one is named only after the round's news has run), and a supply line cut by a
sapper or open again (the round-start pass of `UpdateSupplyLines`; cut means a sapper on it, not merely
unconnected). Changes of state are found by `Game.GatherNews`, which compares cities and bases, sieges,
eliminations and the human's deficit with last time; structures are captured in half a dozen places and none of
them needs a line. It also finds: a technology first held (High Technology, High Technology 2, Roads, Highways;
the player's own Roads and Highways are told at purchase as `RoadsOpened`/`HighwaysOpened`), two powers' forces a
square apart for the first time (`FirstContact`; spies, submerged submarines and satellites meet nobody; who has
met whom is `Player.ContactedPowers`, saved), the war report every `WarReportGap` (10) turns (`LastWarReportTurn`
and `WarReportStandings`, saved), and, from the battles reported since last time and not retracted, a carrier or
battleship sunk (`CapitalShipLost`) and every `MilestoneStep` (50) units lost or destroyed (`Player.BattleLosses`
/ `BattleKills`, saved; not `Statistics`, which only the window's fights count). `GatherNews` runs several times
a round: each of these is told once. `NewsDesk.Compose` drains the queue and drops what the human may not know
(`Reportable`): other powers' battles, sunk ships, supply lines and casualties; another power's first contact,
base or bridge unless the human saw the square (`SeenBy`). Captures, eliminations, bombs, missiles, the sky, the
war report and technology (told about others as "Intelligence reports reaching ENN say...") are world news. The
war report counts every city (captures are world news anyway) but a base only if it is the human's or on a
square the human has explored: a base built out of sight must not leak. Compose merges a turn's fights between
the same sides into one headline, and brings a commentator on after about half the headlines (always after a
hydrogen bomb, a launch, a fall or an interception, never more than `MostComments`, 2, in one turn's news).
Every power is "Emperor <name>" (`NewsDesk.Name`), the player and the computer alike. The tone is a plain news
bulletin: the user asked for realistic reports, not jokes. The four commentators are in
`Services/NewsCommentators.cs`, each with a voice described at the top of that file and lines keyed by `Topic`:
Biff Upton (environment, earnest), Carly Feeble (humanitarian affairs, measured), Albert Sagen and Mindy Curie
(science, factual, a double act written `Sagen: "..." Curie: "..."`) and Gen. George Pattoff, Ret. (military
analyst, the only one allowed dry sarcasm, and never about a nuclear weapon). Add a line under the topic it
answers; a commentator has lines only for topics they would speak on. When `QuietGap` (3) turns pass with nothing
on the ticker (`Game.LastNewsTurn`), one quiet-turn item runs and the count starts again: one time in
`QuietVoiceOdds` (4) a commentator's quiet-turn line, otherwise `NewsDesk.Filler`, a report from the human's own
numbers at one of five desks (home front: what the cities and bases delivered this round, `Game.DeliveredThisRound`;
economy; front line: sieges and supply lines; markets; defence desk), never the same desk twice running. The old
joke items (`QuietItems`) are gone, and the self-test checks they stay gone. A new game opens with `NewsDesk.Welcome` ("Welcome Emperor <name>, ..."), put on air by
`MainWindow.Announce` once the window is laid out; a loaded game does not get it. `Game.News` is a field, not saved.

**Stories, not strings.** `NewsDesk.Compose` returns `NewsStory` items: the `Headline` and, sometimes, a
`NewsCommentators.Remark` (who, topic, line; `Speak` makes one, and `Comment` is still `Speak(...).ToString()`).
**`ToString()` is the one line ENN has always printed**, "headline ENN title Name: remark" (a quiet turn's
commentator alone, no headline), and is what the message log, the ticker, the playthrough and most self-test checks
read (the self-test's `Headlines` helper). The self-test holds 44 stories captured from the commit before the
television (`NewsBeforeTelevision`) and replays the same events and seed after `NewsDesk.ForgetRecent()` (the
commentators' and fillers' memory of what ran lately is static, so earlier sections would shift it): a change to the
wording or to how `Compose` draws on its `Random` fails there. `Segments()` says who says what: the anchor (**Morgan
Hale**, `NewsCommentators.Anchor`, the newsreader; not one of `All`, which stays the four commentators) reads the
headline, without "ENN SPECIAL REPORT." when `Special` (the banner shows it); then the commentator in their own voice,
quotation marks off; Sagen and Curie's `Sagen: "..." Curie: "..."` becomes two segments in the order they speak; a
third-person quiet-turn line ("Biff Upton reports that...") is read by the anchor as printed. `NewsSpeaker` is the
cast: Anchor, Biff, Carly, Sagen, Curie, Pattoff.

**The ENN television** (`Controls/EnnTelevision.cs`, built in code; the user's request: a "TV" at the top left with
larger pixel versions of whoever is speaking and their words as closed captions, the number and look of the people
on screen following who talks). `MainWindow.ShowNews` logs each story's line exactly as before and hands it to
`Broadcast`, which plays it on the television, or on the ticker while the television is switched off. It is always
on screen: idle, the empty studio with the ENN sign and the turn (`Turn`, set in `UpdateGameInfo`); a story plays
segment by segment, each cut into caption pages (`CaptionPages`: whole sentences to a page while they fit, an
over-long sentence in about equal halves; filled to the brim it left a last page of one word) of at most `PageRoom`
(`CaptionRoom`, 114, less the speaker's name, so the General's title does not push a page onto a fourth line, which
the fixed-height strip would cut off), typed at `TypeRate` (30 a second), held to `ReadRate` (14) and at least
`MinimumHold`, with `Gap` between speakers; the mouth frame toggles every `MouthPeriod` only while a page types. A
special report has a red SPECIAL REPORT banner. A click goes to the next speaker. The minimise button folds it to a
small ENN tab; news while folded is let go (it is in the log). The clock is a `DispatcherTimer` started only when a
story is played (the preview window is never shown) and measured by a `Stopwatch`, so captions keep pace after the
AI turn holds the dispatcher; `InitializeGame` and `InstallLoadedGame` clear it, `Closed` stops it. Nothing in it
can take focus (the minimise control is a `Border`, not a `Button`): a focused button takes the player's Enter. It
sits in a top-left horizontal `StackPanel` in `MainWindow.xaml` with **no background**, so only the television and
the panels themselves take clicks and the map around them still works; the Bombing Mission and Patrol Setup panels
are in the same row, so they open beside the television instead of under it (they were at the top left alone). The
AI thinking panel is centred and the hover strip at the bottom left, clear of it. At 1366x768 an open bombing panel
now reaches the minimap's top-left corner (`window_television_short.png`).
**Portraits** (`Services/NewsPortraits.cs`): 32x32 character grids in `PixelPainter`'s manner with a palette of their
own (skin, hair, suits, uniform, lab coat; the same dark outline as the pieces), two frames each, the open frame
written as only the rows it changes. A shot is `SceneWidth` x `SceneHeight` (72x40): the speaker in front of a set of
their own (`Backdrop`: studio with the anchor's desk in front, open country for Biff, a town at dusk for Carly, a
starfield for Sagen, a laboratory for Curie, the map room for Pattoff), and the science desk always together as a
split two-shot (`OnScreen`). `Shot` enlarges it `Scale` (4) times by repeating pixels in code and caches it, because
Classic style clears nearest-neighbour scaling on images. The self-test checks every cast member's two frames are
whole and differ only at the mouth, each set is different, the stories' segments and caption pages, and that the
setting survives the Start form; each of those checks was seen to fail with a mutation. The playthrough flags a
story with an empty segment and counts two-shots and special reports.
**The setting**: `EnnTelevision.Enabled`, read in `App.OnStartup` from `StartChoices.EnnTelevision` (saved as
`ennTelevision`, on unless switched off), after the developer switches so the previews and the self-test never read
the player's file; switched by the top-bar **Ticker**/**TV** button (`ToggleTelevisionButton`, which names the other
choice, as the art button does), which saves it the way the art style is saved. It has no control on the Start form,
so `StartGameForm` carries it through from the choices it opened with: `CurrentChoices` builds a fresh
`StartChoices` and would otherwise save the default with every new game. `ApplyTelevision` shows one and puts the
other away with whatever it had waiting.
**The ticker**, while the television is off: `NewsBar`, shown only while there is a headline to read. Each headline
crawls in from the right, across and out at the left at `NewsPixelsPerSecond` (100; 150 was too fast to read). The
crawl is wanted: a headline that stood still was tried and lost the look of a news ticker. The text is moved by a
render transform over a `BitmapCache`, never by `Canvas.Left`: moving the element re-laid the text out every frame
and snapped the glyphs to whole pixels, which made the crawl judder. `--render-preview` writes `tv_idle.png`,
`tv_anchor.png`, `tv_anchor_second_page.png`, `tv_two_shot_sagen.png`, `tv_two_shot_curie.png`,
`tv_special_report.png`, `tv_carly.png`, `tv_pattoff.png`, `tv_biff.png`, `tv_quiet_turn.png`, `tv_minimised.png`,
and the window with the television on air, `window_television.png` and `window_television_short.png` (1366x768,
bombing panel open). How the pacing reads can only be judged by playing.

**Roads and highways** (`Services/Roads.cs`, the one place for the network and its prices). The Roads civic upgrade
(`Player.HasRoads`) joins the owner's cities and bases (not mines) by a minimum spanning tree over the cheapest land
paths between them, priced by `Tile.TerrainCost` so roads follow easy ground, crossing bridges, never open water or an
enemy structure. Joining every pair was refused: dozens of overlapping roads on a large empire. Highways
(`Player.HasHighways`, needs Roads) makes each link whose ends are more than `Roads.HighwayDistance` (15) squares apart
a highway. Stored on the tile (`RoadOwnerId`, `IsHighway`; written explicitly by `SaveGame`, tiles are not saved by
reflection); one empire's road a tile, the first in turn order keeping a crossing. `Roads.Update` lays everything again
when any player's cities, bases or upgrades change (a signature per game, not saved): once a round after
`UpdateSupplyLines` and straight after either purchase, so captures need no code of their own. **Only the owner's land
units use a road**: `Tile.HasRoadFor`, read first by `GetMovementCost` (1, or 0.75 on a highway, whatever the terrain)
and by `LandUnitMayStand`, so a road opens a mountain to its owner's vehicles; `CanUnitEnter` and `GetMovementCost`
still agree. `Map.FindPath`'s estimate is scaled by `Roads.CheapestStep` for owners with highways
(`Map.RefreshRoadSummary`, after laying and after loading): an estimate above the true cost returns paths that are not
the shortest. A manual move now zeroes movement only below that cheapest step, not below 1. Drawn by
`MapRenderer.RenderRoad` after the grid: a band from the centre toward each neighbour with the same owner's road, a
narrow brown track or a wide grey highway with a dashed yellow line, worked out on the 16-pixel grid in Pixel style and
cached per shape; it stays inside its tile.

**Routes stop once per contact.** `Game.EnemiesInVision` is the set of enemy units a moving unit can see (not structures,
satellites, disguised spies or undetected submarines). A route or patrol takes it when it starts moving each turn and
stops only for a unit not in it (`SpottedNewEnemy`). It used to stop for anything in view, so with an enemy already in
sight every right-click beyond a turn's reach moved one tile and showed "Enemy spotted" again.

**Terrain rules**:a unit's own `CanMoveOn` is enforced in exactly two places, `Tile.CanUnitEnter` and
`Tile.GetMovementCost` (which returns `double.MaxValue`), through `Tile.LandUnitMayStand`. That is what keeps
Tanks, Artillery and Anti-Aircraft off mountains; foot units cross them for 3. A tile with a structure waives the
rule (there is a road in). Until a whole-game playthrough showed tanks on mountains, `CanMoveOn` was declared on
every unit and asked by nothing, and the self-test that seemed to cover it only called `CanMoveOn` itself. Path
finding, routes, the AI's steps and placement beside a structure all go through those two methods; anything new
that moves or places a unit must too. A routed unit whose saved path crosses ground it may not enter drops the
path and plans again. Attacking is priced separately, by `Tile.GetAttackCost`: a tank may attack an enemy on a
mountain for the 3 the ground costs, and stays where it was after a win. Use it, not `GetMovementCost`, for the
cost of an attack, or vehicles can no longer touch anything on a mountain.

**Attacking a structure** is one strike (`Game.StrikeStructure`): a roll to hit, then a roll for damage. For a
Bomber the chance is by the target's size (`BombHitChance`). For everything else the chance is
`Game.StructureHitChance` (0.30 + 0.07 x Power - 0.004 x the structure's defence at its present life, between
10% and 95%: a Tank on a full city 45%, Artillery 66%, a Battleship 80%, an Army 17%) and the damage,
for every unit and for bombs too, is `Game.StructureDamage` (0.6 to 1.4 times Power: a Tank 3 to 7, Artillery 5 to
11, a Battleship or a Bomber 6 to 14). This replaced a roll-off of d100 + Power against
d100 + defence, under which a tank hit a city about 15 times in 100 and then for 1 of its 60 life: a player
watching it had no reason to care. `EstimateStructureAttack` quotes the same rule. The owner of a city or base,
if human, is told as it passes half, a quarter and nothing (`WarnIfFailing`). Bombs once had a scale of their own
(1 to 7); there is one scale now, so a change to it changes every attacker.

**Aircraft paths**: `Map.FindPath` returns `Map.StraightLine` for an `AirUnit` with no search, because no tile
costs an aircraft more than 1 or refuses it. If aircraft are ever given something to avoid, that shortcut has to
go back to the search.

**Experience**: a unit that destroys an armed enemy and survives gains `Game.ExperienceFor` (1 to 3: one more
than the difference in Power + Toughness; 0 for an unarmed loser), attacker or defender alike. A fight both
survive, and any hit on a structure, earns nothing. At `Unit.VeteranAt` (3) it is a veteran (+5 on its combat
roll, as before); at `Unit.EliteAt` (6) it is elite and `Attack` and `Defense` are each raised by 1, once.
`Game.AwardExperience` is the only place that promotes. The combat window precomputes a fight, so a fight the
player breaks off calls `CombatResult.UndoPromotions`, which must undo anything a promotion changes.

**Named units** (the user's request: "Emperor Alessi's unit designated The Fighting Parrots..."). `Unit.Designation`
(a string, saved by reflection) is a unit's name; `Unit.Title` is the name or the spaced type ("Patrol Boat").
`GetName()` stays the type name, because rules, pictures and the sprite table look units up by it. `CalculateCombat`,
the only caller of `AwardExperience` (the player's attack, the AI's `ExecuteCombat`, bombers and escorts all go
through it), compares the winner's rank before and after and adds a `UnitPromotion` (unit, "Veteran" or "Elite",
the fight's `NewsEvent`) to `Game.Promotions`, a field like `News` (not saved; a property holding units would reach
the save's reflection pass and `GraphDump`). A computer power's unit is named there at once, before the report is
written, from its commander's list (`Services/UnitNames.ForPower`, keyed by `Player.CommanderName`, `Fallback` for
none): the first name none of its living units carries, then the list again with a numeral; an Elite keeps the name
it got as a Veteran. The player is asked at **every** promotion, Veteran and Elite (the user's choice), by
`MainWindow.NamePromotedUnits`: `NameUnitDialog` ("Your Army has been promoted to Veteran. Name it:"), the current
name filled in or `UnitNames.Suggest` (themed by land, sea or air: "1st Iron Battalion", "The Sea Wolves"); Skip,
Escape or an emptied box keeps it as it is. It writes the name into the fight's `NewsEvent.ActorDesignation`. It is
called after the player's own fight, **before** `ShowNews` is queued (a modal dialog opened after the `BeginInvoke`
would let the ticker run inside its message loop), and after the combat replays that follow the AI turns, then
`ShowNews` again. Because the news after the AI turns runs before those replays, `ShowNews` holds back (before `GatherNews`, so a
capital-ship report is not copied from it early) any battle report whose promotion of the player's unit is still
waiting for a name, so the defender is named after its fight is
shown and the report still carries the name. Promotions taken back (`UndoPromotions` restores the designation too:
`CombatResult.AttackerDesignationBefore`/`DefenderDesignationBefore`) or of a unit lost since are passed over by
comparing `RankName`; a unit promoted twice is asked once. `NewsEvent` carries `ActorDesignation` and
`SubjectDesignation`; a one-fight story makes the named units its sides, a merged story names them after ("Emperor
Napoleon's losses include the unit designated The Old Guard"), the both-lost and capital-ship reports name them too.
The name shows in the unit panel's title ("The Fighting Parrots (Army)", wrapped), the hover strip (`Tank "The Old
Guard"`, never for a disguised spy) and the combat window (on its own line on the cards, which wrap: a 27-letter name
ran off both edges), which shows the names the units had **before** the fight so a computer's newly named winner does
not give the ending away. The playthrough names the human seat's promoted
units with the suggestion and counts promotions; `--render-preview` writes `name_unit_veteran.png`,
`name_unit_elite.png` and `combat_window_named.png` / `pixel_combat_window_named.png`.

**Supply lines**: a mine pays only while `IsConnected` (a land route to one of its owner's bases or cities, with
no enemy sapper *disrupting* on it; an enemy unit merely standing on the route does not cut it, by the player's
decision: cutting a line is a sapper's job; nor does a sapper inside one of the owner's comms satellite footprints)
and while the structure at the far end is not under full siege.
`Game.SupplyBlocker(mine)` is the one rule for what blocks a line; `UpdateSupplyLines` sets `IsConnected` from it
each round, and the map asks it live. Every player's lines are drawn (`MainWindow.RenderMineOverlays`): your own
whole, another's only stretch by stretch where you can see the ground, in the owner's colour, dashed while blocked,
with a red ring on the blocking sapper. (Only the human's own lines used to be drawn.) The AI treats a blocked line
of its own as a medium priority (`AIController.FindSupplyBlockerToClear`, after recapturing lost structures and
before the playstyle's plans): armed land units within `BlockerSearchRadius` (10) go for a blocker they can see,
at most `HuntersPerBlocker` (2) per blocker a turn.`Game.SupplyLinesThrough(tile, viewer)` lists the lines
crossing a tile that a player knows about (their own, and those of enemy mines they can see) with destination,
cause of a cut and whether it is delivering; the tile panel and the hover strip show it.

**Civic upgrades** (`Services/CivicUpgrades.cs`, the one place for costs and effects; the window, the help
screen and the AI all read it). Each is bought with a structure's populace and may not take it below 1. Balance
points that were set deliberately: Housing costs 15 so that +0.5 a round pays for itself in 30 rounds; Repair
restores `RepairAmount` (20), not everything, and is refused while the structure is under attack (`CanRepair`,
the same rule natural healing follows). The AI (`HandleCivicUpgrades`) buys one upgrade per structure per turn
from a per-playstyle list and saves for a one-time upgrade before conscripting. The effects and the AI's
purchases are checked in `--self-test`. Every upgrade has a key, the AI's own (`"industry"`, `"mil1"`,
`"missiledefence"`...; `"hbomb"` is the one the AI never uses), in `StructureKeys` (kept by one city or base; the
hydrogen bomb is here because it needs Industry where it is built) or `EmpireKeys`, and by key: `Name`, `Icon`,
`Effect` (one line, from the same constants the `Buy...` methods apply), `Describe` (the full paragraph), `Costs`
(cost chips), `Offer(key, player, structure, turn)` (owned, or why it cannot be bought; the structure panel's old
rules word for word) and `Purchase(key, game, player, structure)`, which buys it with everything the old
`Upg*_Click` button did on the engine side (`Roads.Update` and the ENN report for Roads and Highways) and returns
that button's log line. **They are bought in the Civic Upgrades window** (`CivicUpgradesWindow`, top-bar
Upgrades button, or "Civic upgrades…" at the foot of the structure panel, shown only for the player's own city or
base): a picker of the player's cities and bases (the selected one, else the first city), then a card per upgrade
with its icon, price, status (owned, available, or the reason in orange), paragraph and Buy, two to a row. It
replaced a slide-out tile of sixteen rows in the structure panel, which had room for one line of effect. Buy calls
`MainWindow.BuyCivicUpgrade`: `Purchase`, the log line, `AfterUpgrade`, and `ShowNews` for Roads and Highways.
It refuses unless it is the human's turn with nothing moving (`CanBuyCivicUpgrades`), because the top bar is not
under the side panel's click guard and a purchase is charged to `game.CurrentPlayer`; the window then shows the
cards with Buy greyed. The Codex's Civics tab is built from the same keys, `Describe` and `Costs`. A new upgrade
needs a key in one list and a branch in each of those switches; the self-test fails on a key without a paragraph
or an offer, compares every `Purchase` with a copy of its old button (`GraphDump` of the whole game, the log line
and the ticker), and checks that an offer is open exactly when the purchase goes through. Industry's log line
still says "+1.25% production" though it adds 12.5%: kept word for word with the old button for now.
`--render-preview` writes `civic_upgrades.png` (and `pixel_civic_upgrades.png`) and
`window_structure_short_end.png`, the structure panel at 1366x768 scrolled to its end.

**Next Unit and planned routes**: `Game.UnitsToVisit(player)` is the one list the Next Unit button, its count
and Space step through. A unit with an automatic order (`Game.HasPlannedRoute`: waypoint, patrol, return to
base, bombing run) is left out while any other unit is still waiting for an order, and offered once none is.
End Turn's "units still have movement" warning does not count routed units. The unit panel shows the route with
a Cancel route button (X), which calls `CancelAutomaticOrders`; a bombing run keeps its own cancel because that
also returns the escorts.

**Bombing mission targeting** (`Services/BombSight.cs`, state in `MainWindow.RefreshBombSight`): while
`isSelectingBomberTarget` is set, one canvas on the effects layer shows the reach (everything outside dimmed, a
dashed edge), a sight that follows the pointer tile by tile, the flight out and home, a marker on the chosen
target, and a card built by `DescribeBombTarget` from `EstimateStructureAttack` / `EstimateCombat` - the same
estimates the strike uses, limited to what the player can see. `BombSight` only draws and takes no mouse input;
anything that changes what it should show (hover, click, tanker checkbox, zoom) calls `RefreshBombSight`.
Enter or a double-click launches, Esc cancels. `--render-preview` writes `window_bombsight.png`.

**Map seed**: `GameSettings.Seed` feeds the one `Random` that `GenerateMap` hands to every generator and to
start placement, so the same seed with the same map type, size and opponent count gives the same map. 0 means
random; `InitializeGame` replaces it with the seed it chose and logs it. Anything added to map generation must
draw from that `rand`, in a fixed order, or seeds stop reproducing. Combat and the AI use their own generators
on purpose: a seed fixes the map, not the game.

**Save and load** (`Services/SaveGame.cs`, Save/Load buttons in the top bar, files in Documents\Empire Saves as
`*.empire.json`, `"format": 1`). Every unit and structure is written once in a flat list and referred to by its
position in it. Two rules for keeping it correct:
- A public get/set property of a plain type (int, double, bool, string, enum, `TilePosition`) on a unit,
  structure, player, tile-less model object or the settings is saved by reflection with no code change.
- A new **link or collection** (a list of units, a dictionary, a reference to another object) is not. Add it to
  both the `Write…` and `Read…` halves, and to `CollectEverything` if it can hold a unit or structure that is in
  no other list.
The `Save and load` section of `--self-test` dumps every public property reachable from a game by reflection
(`GraphDump`, which knows nothing about the file layout) before saving and after loading, so a forgotten link
fails there. The turn-resolution queues (`ProductionMessages`, `PendingCombatReplays`, `PendingASATKills`,
`CompletedBases`, `CompletedBridges`) are not saved; the buttons refuse unless it is the player's turn and
nothing is animating. Private state other than the id counters (`Game.IdCounters`) is not saved either, and the
AI controller is rebuilt on load, so it must keep nothing between turns that the game does not hold.
`MainWindow.InstallLoadedGame` is the counterpart of `InitializeGame` for a loaded game. The Start Game form has a
Load Saved Game button too: it sets `StartGameForm.LoadedGame` and closes as accepted, and `MainWindow.StartFrom`
(used at start-up and by New Game) installs it instead of generating a map.

**Start-up screens.** `App.OnStartup` shows `SplashWindow` (about 2.6 s, a click or key skips it) once, at launch
only: not for New Game and not for the developer switches, which return before it. The splash is the first
window WPF sees, so the app runs with `ShutdownMode.OnExplicitShutdown` only while the splash is up, then puts the
normal mode back and clears `Application.MainWindow` (which WPF had set to the splash). Without the explicit mode
the app ends when the splash closes; holding it any longer risks a process left running with no window. The splash and the Start Game form are drawn over `TitleBoard.Picture`: a made-up 48x30 stretch of map with
cities and units, built as a throwaway `Game` and drawn by the real `MapRenderer`, once a run. It does not borrow
the map generator, which lives in `MainWindow`: a second `MainWindow` would confuse `App.OnStartup`'s check of
`Windows`. If the board cannot be drawn, `Picture` is null and both screens fall back to a plain background. The
Start form is 1180x760, cut down to the screen's work area, with the settings on a card in two columns. Its fields
are spaced by `Margin`, not a style (a style on a `TextBox` or `ComboBox` replaces the theme's dark one), and its
labels take a keyed style, not an implicit `TextBlock` one (which would also reach the opponent lists and undo
the grey of a personality already taken). The opponent rows are hidden whole, label and list.

**Start form choices** (`Services/StartChoices.cs`): the Start Game dialog opens the way it was left. Starting a
game writes every choice on it (name, map, opponents and who is in which place, difficulty, resources, starting
stock, zoom, animation speed) to `start-choices.json` in the save folder, and the form's default constructor
reads it back. The map seed is not kept, on purpose: remembered, every new game would be the same map. Reading
never throws; anything missing, damaged or no longer offered leaves the control's own default. A new control on
the form needs a line in `StartChoices`, `Show` and `CurrentChoices`. The scenario file and the power taken are
kept too, and a file that has gone since is not shown. Code that must not read or write the
player's file (the previews, the self-test) uses `new StartGameForm(choices, rememberTo: null)`.

**Playthrough** (`Services/Playthrough.cs`): `Empire.exe --playthrough <folder>` plays whole games without the
window, the human seat included (by the AI's decision code, plus the hydrogen bomb), and audits the entire game
state after every player's turn: units, tiles, structures, storage, fuel, orders, stockpiles and message text.
It writes `playthrough.txt` (each anomaly once, with its first round and count) and a file per game. Units of
two allied powers on one square are counted, not flagged. Games 6
and 7 repeat the first two with `Upkeep.Suspended`, to tell what upkeep changes; game 8 is the first again with four
neutral countries (Neutral countries, above); game 9 plays the shipped `Example.scene` (Scenarios, above) and game 10
WWII Europe for 200 rounds. A scenario game's summary has a chronicle by country: wars, pacts, betrayals and places
changing hands, each with its round, and the time a round takes. It runs the rules, not the
window: the move, attack and capture code in `MainWindow` is not exercised. Fights are not seeded, so two runs
differ. An anomaly is a question; check the code before treating it as a defect. Known and meant: an unrevealed
spy shares tiles with enemy units and stands in enemy cities; a city or base at 0 life stays its owner's until a
unit walks in and takes it. The audit leaves out unrevealed spies when it looks for land units on enemy cities. A mine at 0 life is different: it is destroyed, and is removed at once wherever that
happens (`Game.RemoveDestroyedMines`, called by the window, the AI's attack and the bombing run), not left for
the end of the round.

**Capture and elimination rules** (both found by the playthrough, both in the self-test). *Capture:* an enemy city
or base at 0 life falls to the unit that enters it, whoever the beaten defender belonged to. The AI's
`ExecuteCombat` used to capture only when the structure was the defender's owner's, so a tank that killed a third
power's spy in a ruined city moved in and stood on a city still the enemy's; it also captured before checking the
winner could enter, so a warship took a ruined port from the sea. It now captures only after advancing, charges
the loss (garrison, connected mines, elimination) to the structure's owner. `MoveToward` and the window's three
capture paths already used the owner rule. The window's unit-against-unit attack does not check `CanUnitEnter`
before advancing, so a player's warship may still move onto a ruined coastal city; the playthrough does not run
that code. *Elimination:* every place that eliminates a player calls
`Game.MarkEliminated` (`CheckForEliminatedPlayers`, run at the end of each computer turn, and the AI's battle results); never set
`HasBeenEliminated` by hand. `IsPlayerEliminated` does not count mines, so a power whose last unit died with a
remote mine left was marked out still owning it. An eliminated power's mines are abandoned: removed from the map
and its list, which frees the resource for another power's miner. They are not given to a neutral country: a neutral
takes nothing and is never eliminated itself.

**Art styles: Classic and Pixel** (`Services/Art.cs`). Pixel is 16-pixel art from four CC0 Kenney packs in
`Resources/Pixel` (Tiny Battle, Tiny Town, Pixel Shmup, Kenney Fonts), each folder with its License.txt; only the
packed sheets, one font and the licences are kept. The style is a preference, not game state: it is kept in
`StartChoices.ArtStyle` (Start form, and the Pixel/Classic button in the top bar; **Pixel is the default**, for a
first run and for a choices file from before art styles), never in a save, and is one
global, `Art.Current`, because the map, slides, thumbnails, combat window and title board must agree. A renderer
fixes its style when made (`MapRenderer.Style`), so switching rebuilds it, as zooming does.
- *Whole pixels only.* In Pixel style the zoom levels are 16, 32, 48 and 64 (`Art.Snap`, `Art.ZoomStep`); any
  other size, from the Start form or an old save, moves to the nearest. `SpriteCache(pixel: true)` enlarges by
  whole numbers only and a 32-pixel plane in a 48 tile stays 32. `Art.ApplyScaling` sets nearest-neighbour on
  WPF images in Pixel style and *clears* the setting in Classic, so Classic draws exactly as before (setting
  HighQuality explicitly changed the classic combat window; the preview stills are compared to catch that).
- *`Resources/Pixel/sprites.json`* is the one place that says which picture each unit, structure, terrain,
  effect and scenery item uses, as `sheet:index` or `painted:Name` (`Services/PixelPainter.cs`: 16x16 character
  grids in the packs' palette for what the packs lack: submarine, carrier, transport, satellites, hills,
  mountains). Owner colour: each Tiny Battle piece comes grey and in four colours, and not every grey pixel is
  paint (tank tracks stay grey), so `PixelArt` finds the paint by comparing the grey frame with the coloured
  copy named in `team` and redraws those pixels in the owner's colour at the grey's shade (`PixelArt.Tone`);
  eight players, four pack colours. A one-frame piece gets a second frame one pixel higher (the idle bob). The
  self-test fails if any unit type or structure lacks a picture or a frame is outside its sheet.
- *Facing.* A unit turns in its `Position` setter, the one place every move passes through: `FacingLeft` (its last
  sideways step went left) and `Heading` (the main direction of its last step), both saved by reflection. The first
  placement, loading a save, and steps through the off-map (-1,-1) of cargo and storage do not turn it.
  `sprites.json` says how each picture faces: `"faces": "right"` for side views (mirrored when facing left; never
  turned on end) and `"up"` for the top-view planes from Pixel Shmup (Bomber, Tanker), turned in quarter turns to
  the heading. Satellites and buildings have no facing. A slide's picture is turned per step from the step itself
  (`MainWindow.TurnVisual`), not from the unit, because a route reuses one visual and the AI replay shows old
  steps. In the combat window the attacker faces right and the defender left.
- *Terrain* (`TerrainTextures(tileSize, pixel: true)`) is made at 16 pixels, shore included (`PixelCoast`: the
  same edge rule as the classic coast, in flat pack colours), and only then enlarged, so shorelines step in
  whole pixels. Water has `PixelArt.WaterFrames` (4) frames that slide its glints sideways.
- *Animation.* `MapRenderer.RenderTileAt` draws one tile with everything on it; `RenderMap` calls it for every
  tile and `RedrawTiles` for a few. The frame clock (`MainWindow.AdvanceFrame`, every 250 ms) advances
  `AnimationFrame` and redraws only `AnimatedTiles`: in view, visible, holding water or a piece that is not
  sleeping or on sentry. It skips Classic style, a minimised window, AI turns, and any slide, automatic order or
  AI replay (those hide units from the bitmap; a redraw in between would bring them back). **Everything drawn
  on a tile must stay inside the tile**: the self-test compares a partial redraw with a full render of the same
  frame byte for byte, and a mutated `RedrawTiles` (no range circle) was confirmed to fail it. The artillery
  range circle is the one cross-tile drawing; it overwrites rather than blends, so `RedrawTiles` draws it again.
  A tick over a 40x25-tile view costs about 0.3 ms (`timing.txt`).
- *Windows* (`Services/PixelTheme.cs`): a pass, not a second set of XAML, because the panels are styled inline.
  Rounded borders become square with a two-pixel edge and lose their soft shadows; bold text outside controls
  takes the pixel font (Kenney Mini Square) at normal weight. Body text and control labels keep the UI font:
  every Kenney font was tried as body text and none read well, and the wider pixel font cut "Take Off" to "TAKE
  OF". Changed values are kept in an attached property and restored for Classic. It runs on every window as it
  loads (a class handler in `App`), on all windows when the style changes, and after the side panels are
  refilled (`QueueGlyphPass`).
- *Scenes* (`Services/SceneComposer.cs`): the selected city or base as a 128x64 picture under its name
  (buildings by populace and upgrades, its flag, who is kept there, smoke below half life, red under siege),
  animated by the same clock; a mine has none. The combat window gets the ground of the fight behind its cards
  (`Battlefield`, inside the main Grid so the promotion banner still finds it) and the pack's explosion on each
  hit. A City is not a Base: it has its own Barracks, MotorPool and Airport, so anything reading a structure's
  stores must handle both.
- `--render-preview` writes `pixel_map_16/32/64.png`, `pixel_map_32_frame1.png`, `pixel_sprites.png` (every piece
  in every owner's colour), and pixel stills of the combat window, main window and Start form. How the
  animation *feels* can only be judged by playing.

**Sapper building**: Sappers construct Bases and Bridges over multiple turns via `Game.ProcessSapperBuilding()` — check here when changing construction rules. Starting either build puts the sapper on sentry (`Sapper.StartBuildingBase` / `StartBuildingBridge`), so Next Unit passes it by and it wakes if an enemy comes into view; waking does not stop the build, and `ResetBuild` (Cancel Build) wakes it. Because Next Unit no longer reaches it, a click on the map must be able to select a building sapper — do not filter it out of the click selection again.

**Movement orders**: Right-click sets a multi-turn waypoint; `Orders` (waypoints, targets) attach to `Unit`, while `AutomaticOrder` (in `Services/`) represents queued background movement (Patrol, Return-to-Base) dispatched by the engine each turn.

**Satellites**: `OrbitingSatellite` follows predefined orbital paths; `GeosynchronousSatellite` holds a fixed position; `ASATSatellite` is anti-satellite. Satellite vision is global (no fog-of-war for owning player).

## Important Patterns

- The csproj copies every `Resources\**\*.png` (and the pixel font and `sprites.json`) with one glob, so a new
  picture needs no csproj line. The rest of this item is about the Classic pictures.
- Adding a unit sprite takes three steps, and missing any one fails silently (the unit just draws without a sprite; load results go to `Debug.WriteLine` only):
  1. Put the PNG in `Resources/Empire_Icons/Units/`, and a veteran variant of the same name in `Resources/Empire_Icons/Veteran/`.
  2. Add a `<Content ... CopyToOutputDirectory>` entry for each file in `Empire.csproj` — every icon is listed individually and sprites are read from the output folder at run time, not from embedded resources.
  3. Map the class name to the file name in `MapRenderer.IconFileNameMap`. The map is not one-to-one: `Carrier` → `AircraftCarrier.png`, and `Tanker` and `Transport` borrow the Fighter and PatrolBoat icons. Satellites bypass the map and are loaded by fixed file name.
  Sprites are drawn with their proportions kept inside the tile, so a wide image (a ship) appears shorter than a square one; that is intended, not a scaling fault.
- Fog of war hides resources from the player — when verifying resource/economy behavior at runtime, check the message log rather than the map.
