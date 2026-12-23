# The .scene scenario format

A scenario is a game set up by hand: your own map, your own powers with their leaders, and where each starts and
what it holds. It is a plain text file ending in `.scene` that you write in any text editor. Choose it with the
**Scenario...** button on the New Game form; the file picker opens in the game's `Scenarios` folder, where
`Example.scene` is a small, commented scenario to copy. `WWII-Europe-1939.scene` beside it is a full-sized one: six
powers and sixteen neutral countries on a map of Europe.

If anything in the file is wrong, the form lists every mistake at once, each with its line number and what to
write instead, and the game will not start until the file reads cleanly. For example:

```
Line 30: "tanc" is not a unit. Units are: Army, Tank, Artillery, Anti-Aircraft, ...
Line 37: Blue's Bluetown is at 8,1, which is sea. Cities, bases and mines go on land: move it, or change that square of the map.
```

## The rules of the file

- One item per line. A `#` starts a comment, which runs to the end of the line, anywhere in the file (so `#`
  cannot be a map letter).
- **Blocks** start at the left margin, and the lines inside them are **indented** by one or more spaces or tabs.
  The blocks are `map:`, `power`, `neutral` and `feelings:`. A block ends at the next line that is not indented.
- Squares are written `x,y`, counted from `0,0` at the **top left**: `x` across, `y` down. `12,6` and `12, 6` are
  the same.
- Names may contain spaces (`power United Kingdom`, `base Scapa Flow 40,12`).
- Unit and upgrade names are the ones the game shows (`Patrol Boat`, `Anti-Aircraft`, `Military I`), in any
  case; units may be plural (`6 armies`, `2 tanks`).
- Blank lines are ignored. The file may be saved with Windows or Unix line ends, with or without a byte-order mark.

## Example

A complete scenario, small enough to read in a minute. The shipped `Scenarios/Example.scene` is a larger one with
every feature commented.

```
scenario: Two Kingdoms
description: A river kingdom and a mountain kingdom, and a free city between them.
size: 16 x 10
turn-limit: 100

legend: ~ sea  . plains  , land  f forest  h hills  ^ mountains

map:
  ,,,,,,~~~~,,,,,,
  ,,,,,,~~~~,,,,,,
  ,,h,,,~~~~,,^,,,
  ,,,,,,~~~~,,^,,,
  ,,,,,,~~~~,,,,,,
  ,,,,,,~~~~,,,,,,
  ~~~~~~~~~~~~~~~~
  ~~,,,,,,,,,,,,~~
  ~~,,,,,,,,,,,,~~
  ~~,,,,,,,,,,,,~~

resource oil 1,4 Black Fen

power Riverland
  leader: Ada Stone
  title: Queen
  colour: yellow
  ai: Defensive
  stores: gold 40, steel 30, oil 15
  upgrades: Roads, Military I
  city Redhold 1,1 capital with Industry
  base Redport 5,2 shipyard
  mine steel 2,2 Grey Hill
  units at Redhold: 4 army
  units in Redport: 2 destroyer
  units in Redhold: fighter

power Highland
  leader: Odo Varr
  title: King
  colour: red
  ai: Aggressive
  start: random region 3,7 12,9
  capital: Varrholm
  units in Varrholm: 2 army

neutral Freeport
  city Freeport 10,4 garrison 2 army, tank

feelings:
  Riverland -> Highland 20
  Highland -> Riverland 10 drift -1/5
  Highland -> Freeport 30
  default 30
```

## The top level

These lines start at the left margin.

| Line | Meaning |
|---|---|
| `scenario: <name>` | **Required.** The scenario's name, shown on the New Game form and in the game's log. |
| `description: <text>` | What the scenario is about, shown under its name. Several `description:` lines join into one paragraph. |
| `size: <width> x <height>` | The map's size in squares, from 10 to 250 each way. Optional: without it the size is taken from the map rows. With it, the rows must match. |
| `turn-limit: <rounds>` | The game ends after this round, and the power holding the most cities and bases wins (a tie is shared; a neutral country never wins). `0`, or no line, for no limit. |
| `legend: <letter> <terrain> ...` | Which character on the map stands for which terrain (below). Optional. |
| `map:` | **Required.** The map's rows follow, indented, one character a square. |
| `resource <kind> <x,y> [name]` | A deposit in the ground, free for anyone with a Miner. `kind` is `steel`, `oil` or `uranium`. The name is a note for you; the game does not show it. |
| `power <name>` | A power: a side the human or the computer plays. Its lines follow, indented. |
| `neutral <name>` | A neutral country. Its cities follow, indented. |
| `feelings:` | How the powers feel towards each other. The feelings follow, indented. |

## The map

```
legend: ~ sea  . plains  , land  f forest  h hills  ^ mountains

map:
  ~~~~,,,,..ff~~
  ~~~,,hh,,.fff~
```

- The legend pairs one character with a terrain, separated by spaces. The terrains are `sea`, `coast`, `land`,
  `plains`, `forest`, `hills` and `mountains` (`ocean`, `water`, `mountain`, `hill` and `woods` also work).
- Without a `legend:` line the letters are `~ sea  . plains  , land  f forest  h hills  ^ mountains`.
- **Coastal water is worked out by the game**: sea that touches land becomes coast. Just draw sea.
- Every row must be exactly as wide as the map, and there must be as many rows as the map is tall. Indent the rows;
  the indentation is not part of the row.
- Land and plains are open ground; forest and hills slow movement and help a defender; mountains block sight, and
  tanks, artillery and anti-aircraft cannot enter them except by road.

## A power

```
power Borsk Union
  leader: Tovan Grell
  title: Marshal
  colour: red
  ai: Aggressive
  start: fixed
  stores: gold 20, steel 25, oil 10
  upgrades: Military I, Roads
  city Borsk 33,9 capital
  city Kolm 29,16
  base Rask 24,10 shipyard with Watchtower
  mine oil 30,13
  units at Borsk: 2 army, artillery
  units at 28,8: 4 army, 2 tank
  units in Rask: submarine
```

A scenario has **2 to 8 powers**, one for each of the game's colours. On the New Game form the human picks which
power to play; the others are played by the computer.

| Line | Meaning |
|---|---|
| `leader: <name>` | The power's ruler. This is the name the game uses for the power. Without it, the power's own name is used. |
| `title: <title>` | Put before the leader's name wherever the game would say "Emperor": ENN's news ("Marshal Tovan Grell has declared war on Queen Maren Vell"), the welcome, the Diplomacy window. Without a title line, ENN names the leader alone, or the country when there is no leader either. |
| `colour: <colour>` | One of `blue`, `red`, `green`, `yellow`, `orange`, `purple`, `cyan`, `pink` (`color:` works too). Two powers may not share a colour. Without the line, the power takes the first colour nobody has, in the order the powers are listed. A power keeps its colour whichever power the human plays. |
| `ai: <style>` | How the computer plays it: `Balanced` (the default), `Aggressive`, `Defensive`, `Buildup`, `Naval` or `Aerial`. |
| `start: fixed` | The power starts with the cities, bases, mines and units listed under it. This is the default. |
| `start: random` | The power is given the standard start of a random game (a city, two armies and a tank) on free land somewhere on the map, chosen by the map seed and kept away from everything else. |
| `start: random region <x1,y1> <x2,y2>` | The standard start, inside that rectangle (corners included). |
| `capital: <name>` | The name of a random start's city. Without it, the city takes the power's name. Only for `start: random`. |
| `stores: <resource> <amount>, ...` | What is in the power's treasury at the start: `gold`, `steel`, `oil`, `uranium`. Anything not listed starts as a new game does: 10 gold, and none of the rest. |
| `upgrades: <upgrade>, ...` | Upgrades for the whole empire, already bought: `Military I`, `Military II`, `High Technology`, `High Technology 2`, `Market`, `Roads`, `Highways`. Each needs what it needs in play: Military II needs Military I, Highways need Roads, High Technology 2 needs High Technology. They cost the power nothing. |
| `city <name> <x,y> [capital] [with <upgrade>, ...]` | A city. `capital` puts it first among the power's holdings: the map opens on it, and Next City starts there. A power has at most one. `with` gives the city upgrades of its own (below). |
| `base <name> <x,y> [shipyard] [with <upgrade>, ...]` | A base. `shipyard` lets it build and keep ships; it must touch the sea. |
| `mine <resource> <x,y> [name]` | A mine already dug on a `steel`, `oil` or `uranium` deposit (the deposit is put there for it), connected by a supply line to the power's nearest city or base. If a `resource` line names the same square, it must be the same kind. |
| `units at <x,y>: <units>` | Units on the map at that square. A square holds at most 3 units; the rest go on the nearest free squares around it they can stand on (up to 4 squares away), never on another power's units or holdings. |
| `units at <city or base>: <units>` | The same, starting on that holding's square. |
| `units in <city or base>: <units>` | Units kept inside the holding: aircraft in its airport (6), ships in a base's shipyard (3), foot units (armies, sappers, spies, miners) in its barracks (10), and tanks, artillery and anti-aircraft in its motor pool (no limit). |

Every power with `start: fixed` needs at least one city or base. Holdings go on land, one to a square, anywhere on
the map. A power with `start: random` may not have cities, bases, mines or units at squares, but may keep units in
its random city with `units in <capital>: ...`.

### Units

A list of units is how many of each, separated by commas: `6 army, 3 tank, 2 artillery`. A missing number is one
(`army, 2 tank`). The units a scenario may place are:

Army, Tank, Artillery, Anti-Aircraft, Sapper, Miner, Spy, Fighter, Bomber, Tanker, Patrol Boat, Destroyer,
Submarine, Transport, Carrier, Battleship.

- Land units stand on land, ships on sea. Tanks, artillery and anti-aircraft cannot stand on mountains.
- **Aircraft always start in a city or base** (`units in`), where they refuel.
- Ships kept inside need a base with a shipyard; otherwise put them on a sea square with `units at x,y`.
- Satellites, the orbital station, shuttles, repair missions and ICBMs cannot be placed: they are launched in play.
- Every unit is given a home, which keeps a few of its units for nothing (upkeep): the holding it was placed at or
  in, or else its power's nearest city or base. A large army costs upkeep from the first round, as it would in play.
- Military I and II, if the power has them, give its armies and tanks their extra life from the start.

### City and base upgrades

On a `city` or `base` line, after `with`: `Industry`, `Fortify`, `Watchtower`, `Housing`, `Treasury`,
`Missile Defence` (which needs the power to have High Technology). Conscript, Repair and the Hydrogen Bomb are done
in play, so a scenario cannot start with them.

## A neutral country

```
neutral Free City of Tarn
  city Tarn 41,6 garrison army, artillery
```

A neutral country is grey, takes no turns, never attacks and builds nothing; its cities defend themselves and can
be taken. It is not one of the 8 powers. Its only lines are cities: `city <name> <x,y> [garrison <units>]`. The
garrison is land units: up to 3 stand on the city's square and fight first, and the rest are kept inside, where they
strengthen the walls and are lost with the city.

## Feelings

```
feelings:
  Avaria <-> Kestrel League 65
  Borsk Union -> Avaria 20
  Borsk Union <-> Kestrel League 40 drift -1/5
  Borsk Union -> Free City of Tarn 40
  default 35
  default neutral 50
```

Every power has a feeling towards each other power, from 0 to 100. **From 50 up it is on that power's side** and
will not attack it; below 50 it is hostile, the more so the nearer 0. Two powers each at 50 or more towards the other
are allies: they share what they see. Feelings change in play: attacks, captures and nuclear strikes lower them,
and two powers with a common enemy warm to each other.

| Line | Meaning |
|---|---|
| `A -> B <feeling>` | A's feeling towards B. |
| `A <-> B <feeling>` | Both ways. |
| `... drift <amount>/<rounds>` | After either form: the feeling also moves by `amount` every `rounds` rounds, for the whole game. `drift -1/4` lowers it by 1 every 4 rounds; a pact can be made to wear out. Two powers both below 30 towards the same third power also gain 1 towards each other every 3 rounds, so a pact between them needs a drift faster than `-1/3` to break while their enemy lives. A feeling below 50 with a downward drift gains nothing that way, so the broken pact stays broken. |
| `default <feeling>` | Every pair of powers not listed. Without it, 30 (hostile, as a random game starts). |
| `default neutral <feeling>` | Every feeling towards or from a neutral country not listed. Without it, 50: a neutral is nobody's target unless the file sets a power's feeling towards it below 50. |

A pair may be set only once (a `<->` line sets both directions). Feelings towards neutral countries decide whom the
computer attacks; a neutral's own feelings matter only for the news when it is attacked.

## What the game does with it

- The power the human picks becomes the human's; every other power is played by the computer, as its `ai:` line
  says. Difficulty, zoom, animation speed and art style come from the New Game form; the map type, size, opponents,
  starting resources and commander name there are greyed out, because the file decides them. The map seed is used
  only when a power starts at random.
- A captured city or base **keeps its scenario name** (in a random game a capture renames it after the captor).
- A scenario game saves and loads like any other.
