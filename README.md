# RTAccess

A screen-reader accessibility mod for **Warhammer 40,000: Rogue Trader**, for blind and
visually-impaired players. It speaks the game's menus, character creation, dialogue, exploration,
loot, turn-based combat, and the whole void-travel layer — the sector map, star systems, and voidship
battles — and adds a custom keyboard layer over the game's UI, spatial audio for the world around
you, and review "buffers" for inspecting characters in detail.

> **Status: pre-alpha.** Under active development and not yet feature-complete — expect rough edges,
> gaps, and breaking changes. Bug reports are very welcome; that's what this stage is for.

This mod is a sibling of [**Wrath Access**](https://github.com/bradjrenshaw/wotr-access) (the same
kind of mod for *Pathfinder: Wrath of the Righteous*) and reuses many of its patterns. It loads
through **Unity Mod Manager**, which ships bundled with Rogue Trader — so there's nothing extra to
install first.

## What works

- **Speech** through your screen reader (NVDA, JAWS, etc.) via Prism, with a stopgap fallback voice
  if Prism isn't available.
- **Custom keyboard navigation** in mouse mode, with key-repeat matching your OS settings.
- **Menus and first run**: the main menu, the first-launch settings wizard, terms of use, credits,
  feedback, the DLC & Mods window, save / load, and the game's own settings. The mod's **own settings
  live inside the game's Mods window**, so you never have to touch Unity Mod Manager's overlay.
- **Character creation**, **level-up**, respec / retrain, and change appearance.
- **Service windows**: inventory and equipment, cargo, the character sheet, journal, the
  encyclopedia / codex, the local map, formation editor, vendors and trade, ship customization,
  colony management, and augmentations.
- **Exploration**: an always-on tile cursor you move around the world, a categorized **scanner** of
  everything in the area (including unexplored frontier and shootable scenery), **wall tones** and an
  object **sonar**, room classification with named exits, and move-to orders.
- **Dialogue**, book events, tutorial popups, and the in-game log / character barks.
- **Turn-based combat** and **targeting**: per-turn status readouts, the action bar led by
  availability, cover / vantage checks from a tile, hit odds and line-of-sight, hazard warnings on a
  path, a **move preview** you plant and then confirm, and pre-combat **deployment**.
- **Void travel and space**: the sector map with warp-route creation and upgrades, star-system maps,
  planetary exploration, anomalies and expeditions, and **voidship combat** — movement with inertia,
  weapon arcs, shields, bridge posts, and the end-of-battle popup.
- **Review buffers** (Alt+arrows) for reading a unit's details line by line — name, HP, defenses,
  and every buff / debuff, with the game's own tooltip detail one key away.
- **RT-specific readouts**: momentum, the veil / psychic-phenomena pressure, profit factor, and
  turn / objective timers.

The mod follows the game's language setting; English (enGB) is included and is the complete string
set — other languages can be dropped in as a folder.

## Character level-up

Open **Level Up** on the character sheet and choose an archetype. The game can also
reopen your current archetype directly. Use **Tab** and **Shift+Tab** to move between
four areas while advancing.

1. **Current advancement** — browse with Up and Down. Space reads details. Enter
   stages a choice and leaves you on it. Page Down advances, including through
   automatic improvements. Page Up goes back.
2. **Progression overview** — Left and Right collapse and expand ranks. Enter on
   a choice opens its options. You can inspect future ranks without spending them.
3. **Character statistics** — compare current and preview characteristics and skills.
4. **Review and confirm** — review the ranks being gained. Enter on a choice to
   revisit it. Only **Confirm level up** applies the changes. If the game asks for
   a familiar's name, finish that dialog to complete the level-up.

Page Down after the last advancement takes you to Review. Escape backs out to
the archetype list, with the game's discard prompt when applicable.

In a talent list, use **Ctrl+Up/Down** to jump categories and **Left/Right** to
collapse or expand them. **G** switches between source and type. **F** toggles a
favourite for this character. **Shift+F** switches the favourites filter on or off.
**U** toggles the game's visibility setting for unavailable options. **Ctrl+F**
searches names and descriptions. Enter finishes editing. Clear the field to see
the full list again, or switch grouping to clear the search.

## Settings

RTAccess has its own settings, and they are reached **through the game's own menus** rather than
Unity Mod Manager's inaccessible on-screen overlay: open **DLC & Mods** from the main menu, find the
**RTAccess** row in the mods list, and activate its **Settings** action. Three categories:

- **Exploration** — the camera follow, the sonar and wall tones (mode, volume, cadence, range), the
  fog-boundary cue, and room-change announcements.
- **Audio** — master volume and the stereo-realism switches.
- **Announcements** — how much is spoken, and per-element overrides.

Settings are stored separately from the mod itself, so updating never resets them.

## Requirements

- Warhammer 40,000: Rogue Trader on **Windows** (Steam).
- A **screen reader** (NVDA, JAWS, ...) or the built-in fallback voice.

## Install and update

Rogue Trader comes with **Unity Mod Manager** built in, so there's no separate loader to install and
no manager overlay to open — you manage mods from the game's own **DLC & Mods** menu. **Close the
game first**, then:

1. Get the RTAccess build — either a release zip, or one you build yourself (see
   [Building](#building-developers)). It is a folder named `RTAccess` containing `RTAccess.dll`,
   `Info.json`, the `assets/` folder, and the bundled `prism.dll`.
2. Extract the `RTAccess` folder into the game's mod folder:
   `%USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager\`
   (so you end up with `…\UnityModManager\RTAccess\RTAccess.dll`).
3. Start the game. **New mods are enabled by default**, so RTAccess is active on the next launch —
   you don't have to turn anything on. If you ever need to, the toggle is in the main menu under
   **DLC & Mods**.

To **update**, close the game and replace the `RTAccess` folder with the newer build. Your RTAccess
settings are stored separately, so updating never resets them.

### Enabling without sight (the bootstrap problem)

The mod has to be enabled *before* it can make the menus speak, so the first-run steps above are
designed to need **no on-screen navigation**: dropping the folder in is enough, because Unity Mod
Manager turns newly-added mods on by default.

If RTAccess ever ends up disabled (for example someone toggled it off, or a tester left it off), you
can turn it back on **entirely from a text editor**, no menus required. Close the game and open:

```
%USERPROFILE%\AppData\LocalLow\Owlcat Games\Warhammer 40000 Rogue Trader\UnityModManager\Params.xml
```

Find the line for RTAccess inside `<ModParams>` and set `Enabled` to `true`:

```xml
<ModParams>
  <Mod Id="RTAccess" Enabled="true" />
</ModParams>
```

Save the file and start the game. (Deleting that whole `<Mod Id="RTAccess" ... />` line works too —
UMM re-adds it enabled on the next launch.)

## Keys

Press **Ctrl+Shift+A** to toggle accessibility focus mode.

### Anywhere

| Key | Action |
| --- | --- |
| Ctrl+Shift+A | Toggle focus mode |
| Alt+Left / Right | Pick a review buffer |
| Alt+Up / Down | Read the current buffer's lines |
| Alt+T | Read the current buffer line's detail (a buff's description / sources) |
| L | Message-log review (press again to close) |
| F12 | Speech self-test (is my speech alive?) |

### Menus and windows

| Key | Action |
| --- | --- |
| Arrow keys | Navigate / adjust the focused control |
| Tab / Shift+Tab | Move between panels |
| Ctrl+Up / Ctrl+Down | Jump between the regions of a long sheet |
| Home / End | First / last item |
| Enter | Activate |
| Shift+Enter / Ctrl+Enter | Split a stack / split it in half (inventory) |
| Backspace | Secondary action |
| Space / F1 | Read the focused item's tooltip |
| Escape | Back / close; on the bare HUD, open the game menu |
| Ctrl+P | Re-announce the current character-creation phase |

**Space** is shared: it reads the tooltip, unless the open window claims it for the action the game
puts there — collecting everything in a loot window, or starting the battle during deployment.
**F1 always reads the tooltip**, whatever is open.

### Exploring

| Key | Action |
| --- | --- |
| Arrow keys | Move the tile cursor |
| Shift+arrows | Move the cursor even when a panel would take the arrows |
| Enter | Interact at the cursor |
| Backspace | Move the party to the cursor (in combat: plant the move, then press again to commit) |
| C | Recenter the cursor on the party |
| Delete | Re-announce the cursor tile |
| X | Where am I (area, room, whether the spot is unexplored) |
| Home or / | Move the tile cursor to the scanner selection (with a cover selected, that is its cover side) |

### The scanner

| Key | Action |
| --- | --- |
| PageUp / PageDown | Previous / next item |
| Ctrl+PageUp / PageDown | Previous / next category |
| , / . / N / M / V | Cycle party / enemies / neutrals / objects / room exits (hold Shift to go back) |
| J | Cycle nearby cover positions — or, with an enemy selected, the positions you can shoot it from (Shift+J to go back) |
| O | Re-announce the current selection |
| I | Interact with the selection (or target an ability at it) |
| `\` | Move toward the selection — walks the party to it, or in combat plants the closest reachable tile toward it (press again to commit) |
| ' / Y | Inspect the cursor's occupant / the scanner selection |
| P | Read the party |
| U | Battlefield summary (counts, reach, threat, and the fight's gauges) |

### Party and combat

| Key | Action |
| --- | --- |
| Ctrl+A | Select the whole party |
| Alt+1 … Alt+6 | Select a single party member |
| Shift+A / Shift+D | Select the previous / next party member |
| H / G | Hold position / stop |
| R | Status readout (whose turn, actions and movement left) |
| Ctrl+R | Review the acting party member's visible effects, last logged use, familiar, marked prey and tactical areas |
| Alt+R | Rotate Backline or Rear while the game offers rotation |
| J / Shift+J | With a point ability or Charge armed, browse valid aim cells near visible combatants |
| K | RT gauges — momentum, veil, profit factor, timers, objectives |
| Z | This turn's movement options (how far on foot; the facing fan for a voidship) |
| Semicolon | Cover / vantage from the cursor tile |
| Space | Start the battle during deployment |

### Audio

| Key | Action |
| --- | --- |
| Ctrl+F1 | Cycle wall tones (off → when moving → continuous) |
| Ctrl+F2 | Cycle the sonar (off → when moving → continuous) |

### Sector map only

| Key | Action |
| --- | --- |
| Tab / Shift+Tab | Cycle Connected systems, All visible systems, Route planner, Rumours, Status and actions |
| Up / Down | Browse the current zone |
| Right / Left in Connected systems | Explore from the selected system / retrace your exploration history |
| Left / Right on the first row of All visible systems | Change category |
| Ctrl+F | Search visible system names. Enter applies, empty Enter clears, Escape cancels |
| Backslash | Preview a route to the selected system |
| Left / Right on the first row of Route planner | Switch between Shortest and Safest |
| Space on a system | Read the shortest charted jump count, links and system dossier |
| S | Scan for routes from the ship |
| Enter | Open system actions, expand a rumour or review the last scan |
| M / Shift+M | Step through the warp links leading off the anchor system |
| / | Re-anchor the walk on the selected system |
| C | Back to the system you're currently in |

### Formation editor only (while the placement field is focused)

| Key | Action |
| --- | --- |
| W / A / S / D | Step the formation cursor (hold Shift to glide) |
| , / Shift+, | Review the next / previous member |
| / | Move the cursor to the reviewed member |
| C | Recentre the cursor |
| Alt+1 … Alt+6 | Grab the Nth member of the list |

### The game's own keys, relocated

The game's bare-letter shortcuts are moved to **Ctrl+letter** so the bare letters are free for
exploration; the game's on-screen hints update to match.

| Key | What it does |
| --- | --- |
| Ctrl+C | Character sheet |
| Ctrl+I | Inventory |
| Ctrl+J | Journal |
| Ctrl+M | Local map |
| Ctrl+L | Encyclopedia |
| Ctrl+N | Formation |
| Ctrl+V | Ship customization |
| Ctrl+Y | Colony management |
| Ctrl+B | Cargo management |
| Ctrl+U | Augmentations |
| Ctrl+X | Swap weapon set (the game gives no audio for this one yet) |

## Getting started

Launch the game with the mod enabled. Only PC (mouse mode) is supported; controller mode is not.

### The in-game UI

Navigation works as you'd expect. Use the **arrow keys** to move within the current panel and
**Tab / Shift+Tab** to move between panels. **Enter** is your primary action (usually a left-click);
**Backspace** is the secondary action. **Space** or **F1** reads the focused element's tooltip.
**Escape** backs out of a window or dialogue; on the bare exploration HUD, with nothing focused, it
opens the game's own menu instead.

### The cursor and the scanner

Rogue Trader is a mouse-driven CRPG. Instead of emulating a 2-D mouse pointer, the mod gives you a
**tile cursor** you move around the world with the **arrow keys** (Shift+arrows always move the
cursor even when a panel would otherwise take the arrows). Sounds you hear are placed relative to
this cursor — treat it as an audio camera. Press **Enter** to interact with whatever is at the
cursor, **Backspace** to send your selected party there, and **C** to recenter the cursor on the
party leader.

Alongside it is the **scanner**: a categorized, distance-sorted browse of everything in the area.
Use **PageUp / PageDown** to step through items and **Ctrl+PageUp / PageDown** to switch category —
party, enemies, neutrals, containers, corpses, doors, area exits, points of interest, search points,
traps, mechanisms, destructible scenery, hazards, buff zones, **unexplored space** (the fog edges
where exploration can still continue), and **cover**. Press **I** to interact with the current scanner
selection — including targeting an ability at it, or shooting a destructible to open a path — **O** to
hear the selection again, and **Home** or **/** to jump the tile cursor to it.

You can also cycle quickly through nearby things: **.** enemies, **,** party, **N** neutrals,
**M** interactable objects, **V** the current room's exits, **J** cover positions (hold **Shift** on
any of these to go backwards).

For a **ground ability**, the last target you choose with the scanner or tile cursor is the
one **O** describes and **I** or **Enter** confirms. Before you make a choice for the current
step, **I** uses the scanner selection and **Enter** uses the cursor. **Backspace** cancels.
For a multi-step command, listen for the next targeting prompt after each choice.

With an attack template armed, **.** cycles placements centred on visible enemies.
**Delete** reads the cursor tile and **O** gives the detailed preview. With a point ability
or Charge armed, **J** and **Shift+J** browse legal targets on or around visible combatants.
Use the arrows for other cells. These are aim points. The game decides the final movement.

### Archetype cues in ground combat

- **Grand Strategist** — Choose Frontline, Backline or Rear. Use **J** or the arrows to
  preview coverage, **Alt+R** to rotate where available, and **Enter** to place the area.
  Occupant names describe who stands inside. The ability tooltip explains the effects.
- **Assassin** — Enemy review announces visible openings by compass direction. “Same side”
  describes the acting character's position relative to a marker. When browsing firing
  positions with **J**, the same cue describes the proposed position.
- **Class effects and familiars** — **Ctrl+R** reads the acting party member's visible
  buff icons and the last item or ability use in the combat log. It also reads their
  visible familiar's wounds, relative position and effects when available. **O** on a
  reviewed unit gives its visible effects. Use **Alt+T** on a buff in the review buffer
  to read its tooltip.
- **Ctrl+PageUp / Ctrl+PageDown** include tactical areas, marked prey and enemies with
  visible damage-over-time effects. Use **PageUp / PageDown** to browse the entries.

Under **Speech**, the optional repeated combat bark setting suppresses repeats of the
same line for 30 seconds. It starts off. Combat log review remains available with **L**.

**J** is the positioning key. On your turn in combat — and during the pre-battle deployment phase —
it cycles the tiles near the cursor that give you cover, nearest first, naming which sides they cover
("half cover north, 4 tiles wide") and, when there are enemies about, what that spot would actually be
worth: the cover you'd have from the nearest enemy, how many you'd be in range of, and how many would
threaten you. Tiles beyond this turn's movement are still listed, marked "unreachable", so you can plan
a position before you can reach it. Once you like one, press **Home** or **/** to move the tile cursor
onto that cover side and **Backspace** to go there. Like the game's own cover overlay, cover is only
shown on your turn: outside combat J is simply silent, and during a fight it tells you when it can't
answer yet.

**With an enemy selected** (cycle to one with **.**), J changes gear and answers the question that
actually decides a fight: *where can I stand so I can shoot that?* It searches every tile you can
reach this turn, keeps the ones your weapon — or the ability you have armed — can genuinely fire from,
and offers them **safest first**:

> "Full cover, 45 percent, 5 tiles north, 5 north, costs 4 of 6 movement. 1 of 3."

The list is trade-offs, not tiles: positions are collapsed so you hear the three or four options that
genuinely differ (behind full cover at worse odds, half cover at better odds, in the open at the best
odds) rather than the forty cells that would all technically work. Each one plants the tile cursor, so
**Backspace** goes there, **;** reads the full vantage from it, and once the move is planted **.**
tells you what *else* you could hit from there.

**\\** is the shortcut when you don't want to browse: it goes straight to the safest firing position
(press again to confirm, as with any move). If you can already shoot from where you stand it says so
instead of marching you anywhere, and if nothing you can reach can hit the target it tells you that
too — "No firing position this turn. Closest approach 5 tiles north-east, still 4 tiles short" — so a
hopeless approach ends in one keypress rather than minutes of hunting.

When several units share a name, each gets a stable number — "Cultist 1", "Cultist 2" —
kept for the whole area, so the same number always means the same individual in every readout
(scanner, aim, initiative, buffers). Press **X** for "where am I" (area, the room you're in, and whether the spot is still
unexplored), **U** for a battlefield summary, and **'** / **Y** to inspect the cursor's occupant or
the scanner selection in full.

### Review buffers

Buffers let you read a character's details line by line without leaving what you're doing. Use
**Alt+Left / Right** to switch buffer and **Alt+Up / Down** to move through its lines — name, hit
points, defenses, then every buff and debuff. On a buff line, **Alt+T** opens the game's own tooltip
for it (the full description, and which sources are overriding it when a bonus doesn't stack).

There are two buffers: the **selected unit** (whoever you've selected — inside Inventory or the
character sheet, the character the window is showing) and the **reviewed unit** — the unit you last
pointed at with either review tool: the tile cursor (a unit standing on the cursor's tile) or the
scanner keys (cycle with **,** / **.** / **N**). Whichever you used last wins; if it isn't on a unit,
the other one fills in. The reviewed-unit buffer is how you read *anyone*, friend or enemy, and the
way to read another party member during combat, where the game locks character switching to the
acting unit.

### Spatial audio

Think of the tile cursor as an audio camera. **Wall tones** play a tone for each nearby wall in the
four cardinal directions, louder as a wall gets closer — cycle them with **Ctrl+F1**. The **sonar**
periodically pings nearby things, each with a sound for its type, placed by distance and direction —
cycle it with **Ctrl+F2**. Both cycle off → when moving → continuous, and both are **on ("when
moving") by default**: they play while you move and fall silent when you stop. A short tone also
marks the moment the cursor crosses the edge of what your party can currently see, and landing on a
scanner item pings it where it stands.

Everything above is tunable in the mod's settings (see [Settings](#settings)) — a master volume, the
sonar's range and cadence, wall-tone volume and tone set, and the stereo-realism switches. If the
soundscape is too much, set both to **Off** there or with the keys above.

### Party, orientation, and combat

Press **Ctrl+A** to select the whole party or **Alt+1**–**Alt+6** for a single member; **Shift+A /
Shift+D** step through members. **H** holds position and **G** stops. **P** reads the party and
**K** reads the RT-specific gauges — momentum, the veil, profit factor, and any turn or objective
timers. During turn-based combat the game locks character switching to the acting unit — the mod
says so if you try; use the reviewed-unit buffer to read the others.

In **turn-based combat** you'll hear whose turn it is; press **R** at any time for a status readout
(actions and movement remaining) and **Z** for how far the acting unit can move this turn. Move the
cursor onto a tile and press **Semicolon** to hear the cover, range, and threat the acting unit would
have from there before committing.

Moving in combat is a **two-step preview**, the same one a sighted player gets. The first
**Backspace** on a tile plants the move — you hear the distance, what it costs, and whether the path
provokes — and every readout from then on answers *from that planned tile*, so you can cycle enemies
and check cover before deciding. A second **Backspace** on the same tile commits it; **Escape**
cancels. The plan doesn't expire, so take as long as you like between the two presses.

You don't have to hunt for the right tile by hand: in combat, press **I** on anything you've cycled
to — an enemy, a chest, a ladder — and the acting unit plants an **approach**: the move preview lands
on the reachable tile closest to it (you hear where it stops and what it costs); press **I** again to
go. This follows ladders automatically — the movement range already continues across them — which is
also why a ladder itself isn't clickable during combat: you cross it by moving, and the mod says so
if you try.

During pre-combat **deployment**, place characters with the cursor and press **Space** to start the
battle.

### Space, the sector map, and voidship combat

The **sector map** opens on your ship. Down lists its direct connections nearest first.
Right explores the selected system's neighbours. Left retraces your steps. Bearings and
difficulties here describe the links from the system you're exploring. **C** returns to
the ship. Browsing never moves it. Enter always offers actions from the ship's real position.

In **All visible systems**, use Home to reach the category selector. Filter by quests,
colonies, rumours, unvisited systems, new discoveries or systems with no known links.
**Ctrl+F** starts a fresh name search across all categories. Down reads the matches.
“No direct route” can still mean a longer journey is possible. Press **Space** to hear
the shortest charted jump count, or **backslash** to plan a journey.

In **Route planner**, Shortest minimizes jumps. Safest minimizes deadly legs first,
then dangerous legs, then unsafe legs, then jumps. Down reviews each leg. Enter on
the first leg opens its actions. Choose Travel to make one jump. Later legs are for
review only. After arrival the plan updates from the new location. Select Clear
destination to stop planning. Planning never spends Navigator's Resource.

In **Rumours**, Enter expands a marker and Down lists visible systems whose dossiers
place them in its range. In **Status and actions**, expand the last scan to review
new systems and newly charted routes, including routes to systems you already knew.
The game's separate Known star systems panel lists visited systems and their resources.

**Voidship battles** work like ground combat with a ship's physics on top: movement carries inertia,
so **Z** reads the fan of end positions grouped by the facing you'd arrive at, and the cursor tells
you whether a tile is reachable this turn. Weapons, abilities, and bridge posts are separate panels
reached with **Tab**, enemy readouts name the firing arc you'd be in, and the end-of-battle popup is
navigable.

### Dialogue, the log, and tutorials

Conversations are presented as a transcript you can read through — what's been said, the current
line, and your answer choices (including skill-check options). Storybook / book events work the same
way, and speech never interrupts itself so lines don't cut each other off. Ambient character lines
(barks) and narrative log messages are spoken as they happen; press **L** to open the log review and
read past messages by channel. Tutorial popups are read out as they appear.

To skip a cutscene, hold **Enter** for 1.5 seconds. Release it early to cancel.
If you changed **Skip Cutscene** in the game's controls, hold your assigned key instead.
Some scenes cannot be skipped.

### Co-op

Use **Multiplayer** to host or join by lobby code. In game, open **Escape → Roles** to review character
assignments. The host applies changes by closing the Roles screen.

- In dialogue, **Enter** on an answer or its number key chooses it for the player controlling the
  Rogue Trader. Other players use the same keys to vote. Vote for another answer to move your vote,
  or vote for the same answer again to withdraw it. Browsing an answer reads its voters.
- On the surface action bar, **Alt+P** suggests the focused ability. Both players hear the suggestion.
- In exploration or on the local map, **Alt+P** pings the current tile or the object you last browsed.
  **Shift+P** moves the review cursor to the latest map ping. In the scanner, use **Ctrl+Page Up/Down**
  to find **Co-op pings**, then **Page Up/Down** to browse the latest ping from each player in this area.

## Notes and limitations

- **Pre-alpha**: some screens are partial, and keys and behaviour may change between builds. Much of
  the newest coverage is built from the game's own code and compile-verified but not yet walked
  through in a real playthrough — story- and campaign-gated windows especially.
- The game's built-in bug-report window still needs keyboard and speech support.
- **Report bugs** with as much detail as you can — where you were, what you pressed, and what you
  heard versus what you expected.

## Building (developers)

The mod targets `net481` (.NET Framework 4.8.1) and builds against the game's own assemblies. Clone
with submodules — the native speech library is built from source, not committed:

```
git clone --recurse-submodules https://github.com/<owner>/WH40KRTAccess.git
# already cloned? git submodule update --init third_party/prism
```

Then, with the .NET SDK and the 4.8.1 targeting pack:

```
dotnet build Access.slnx -c Debug
```

A Debug build compiles `RTAccess.dll` and the `Deploy` target copies the whole mod folder (dll +
`Info.json` + manifest + `assets/` + `prism.dll` + `Mono.CSharp.dll` + `NAudio.dll`) into the UMM
mods folder and zips it — **the game must be closed** or the copy fails on the locked DLL.

`prism.dll` is compiled from the `third_party/prism` submodule as part of the build. That needs
**CMake 3.24+** and **Visual Studio Build Tools with the C++ workload** (the Windows SDK's `midl.exe`
generates Prism's NVDA RPC stubs). The step short-circuits in about 0.15s once built, and only re-runs
when the submodule moves; `just prism --force` rebuilds on demand. On a machine without the C++
toolchain, set `RTACCESS_SKIP_PRISM=1` (or `-p:SkipPrismBuild=true`) — a Debug build then warns and
falls back to the SAPI stopgap voice, while a Release build refuses to produce a speechless zip.

`dotnet build -c Release` produces the player build (the dev harness is compiled out). To compile
without touching the deployed DLL while the game is running:

```
dotnet msbuild src/RTAccess/RTAccess.csproj -t:Compile -p:Configuration=Debug
```

`scripts/dev-game.ps1` (and the `/dev-game` workflow) wrap the close → build → launch → verify cycle.
See [`AGENTS.md`](AGENTS.md) for the full architecture, game facts, and conventions.

## Credits

- **[Wrath Access](https://github.com/bradjrenshaw/wotr-access)** by Bradley Renshaw (zlib) — the
  sibling Pathfinder mod and the authoritative prior art for nearly every subsystem here. Much of
  RTAccess's code is ported from it: the graph navigation core, settings, input, review buffers,
  the scanner geometry and the audio engine, and all of the mod's sounds are its recordings.
- Code that reached RTAccess through Wrath Access, from earlier accessibility mods:
  **[Say the Spire 2](https://github.com/bradjrenshaw/say-the-spire2)** (Bradley Renshaw),
  **OniAccess** (Rashad Naqeeb, MIT), **[Tanglebeep](https://github.com/ahicks92/tanglebeep)**
  (Austin Hicks) and **[Factorio Access](https://github.com/Factorio-Access/FactorioAccess)** (MIT).
- **SpeechMod** (Osmodium, MIT) — the prior-art Rogue Trader TTS mod the hook map was built from.
- Bundled third-party components: **Prism** (`prism.dll`, screen-reader speech) and **NAudio**,
  each redistributed under its own license.

Full license texts and what came from where are in [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).

## License

RTAccess is released under the **MIT License** — see [`LICENSE`](LICENSE). Code ported from other
mods stays under its original license (zlib for Wrath Access, MIT for OniAccess and Factorio
Access), and the bundled `prism.dll` and `NAudio.dll` are third-party components, redistributed under
their own respective licenses — see [`THIRD-PARTY-NOTICES.md`](THIRD-PARTY-NOTICES.md).
