# Overnight plan

Branch: `overnight/revival` (pushed to GitHub, `master` is untouched). Status is updated as work lands.
Legend: `[ ]` to do, `[~]` in progress, `[x]` done and checked, `[!]` blocked or needs a decision.

## Phase 0: Baseline and engine

- [x] Windows player build works again (editor-only `using` lines broke it)
- [x] Move to Unity 6000.7.1f1 and from Mirror 66 to Mirror 96.11.6
- [x] Command-line scripts for compile, tests and builds, so every change can be checked

## Rewrites decided on

- Unit simulation: from one networked GameObject per unit to a standalone server simulation (`Assets/Game/Sim`)
- Replication: from per-object sync to delta snapshots of what each player can see (`Assets/Game/Protocol`)
- Mirror is only left for the old game in `Assets/MyAssets/Scripts`. The new game uses its transport library kcp2k directly
- Rendering: instanced units with one shared shader, new models generated in Blender (`Tools/Blender`)
- Models from the internet are placeholders. They get replaced over time, not tonight
- Art direction: realistic and detailed, no low-poly. A new model only replaces an existing one if it looks at least as good next to it

## Phase 1: Bugs found by reading the code

All fixed. `Tools/unity.sh run LegacySmoke.Run` plays a hosted match and confirms home base, turret
ownership and damage, unit combat, capture and an error-free log. The rest compiles but was not played with two
clients, because the new networking replaces it.

Crashes and exceptions
- [x] `Targetable.Update` removes from a list while looping over it
- [x] `BuildingEnemyRadar.manageTarget` indexes an empty list when all enemies in it are dead
- [x] `PlayerScript` reads `connectionToClient.connectionId` on units that no player owns
- [x] `UnitSelectionHandler` and `UnitCommander` keep using selected units after they die
- [x] `UnitSelectionHandler` reads `NetworkClient.connection.identity` before it exists
- [x] `MyNetworkManager.Update` uses `cube` without checking it; `OnServerAddPlayer` assumes bases exist

Wrong behaviour
- [x] `Unit` and `Turret` subscribe to `ServerOnDie` again in `OnDestroy` instead of unsubscribing
- [x] Home base fallback never runs (`retries == 10`, limit is 100) and picks randomly instead of by index
- [x] The camera moves to the new player's base on the host, not on that player's own client
- [x] Clients call the server-only `BaseState.getBaseState`, so neutral bases show as enemies
- [x] A base strips its owner's authority every frame while conquerable
- [x] Two APCs in range at once can both capture the same base
- [x] Missile target is only sent to clients, so a dedicated server never moves the missile
- [x] Missile destroy logic runs server-only code on clients and can deal damage twice
- [x] Turret aim check ignores negative angles, so turrets fire while facing away
- [x] `Targeter.clearTarget` leaves the old target setter in place
- [x] Clicks on the UI and minimap also start a unit selection
- [x] Name colours use 0-255 values where Unity expects 0-1

Trust and performance
- [x] Clients send a `turretUpdate` command every frame for every base they own
- [x] `CmdSetTarget`, `CmdSpawnUnit` and `CmdSpawnTurret` trust client input
- [x] Radars allocate and scan the whole physics world every frame
- [x] Base and turret colours are re-applied every frame instead of on change

## Phase 2: Safety net

- [x] Tests for the simulation (122), networking, sessions, AI and clans (48): `dotnet test` in `Tools/SimTests` and `Tools/SessionTests`
- [x] The real game plays itself in the editor and takes pictures: `Tools/unity.sh run Rts.Client.Editor.PlayTest.Run`
- [x] The finished build tests itself: `Tools/selftest.sh` (menu, battles, 2,000 ships, own match, capture, chat) and `Tools/nettest.sh` (server goes down and comes back)
- [x] The finished build is also played with a simulated mouse and keyboard (`Tools/selftest.sh "" -hands`), and plays 12 matches in a row to look for leaks (`-soak`)
- [x] Second look over all new code, and the bugs found there fixed

## Phase 3: Core RTS loop

- [x] Resources: income per owned base, storage, server-side costs
- [x] Unit production queue with build times, progress and cancel
- [x] Turret building and repair with costs, base upgrades
- [x] All numbers in one place (`Assets/Game/Sim/GameData.cs`)
- [x] Formation movement
- [x] Attack-move, stop, hold position, patrol, follow, capture
- [x] Control groups, double-click to select a type, shift-queue orders
- [x] Smarter targeting: distance, damage type and priority
- [x] Win and lose conditions
- [x] Balance measured with equal-cost battles: `Tools/AiArena ... duel`

## Phase 4: AI opponents

- [x] AI players that use the same orders and the same view as a person
- [x] Economy, build decisions, scouting, attack waves, defence, capture
- [x] Four difficulty levels, each clearly better than the last, without cheating
- [x] AI against AI without graphics: `Tools/AiArena/check.sh`

## Phase 5: Feel and interface

- [x] HUD: resources, selection panel, production queue, alerts, player list
- [x] Main menu: solo, host, join, watch, continue, settings
- [x] Minimap
- [x] List of first steps for new players
- [x] Fog of war
- [x] Keyboard camera movement, smooth zoom
- [x] Fire, smoke, beams, trails, wrecks, battle damage on hulls
- [x] Sound effects and music that follows the action
- [x] Planets in the background, made from maps of real ones
- [x] Turrets and upgrades rise as a frame that gets its plates, with welding sparks

## Phase 6: Towards the MMO

- [x] Dedicated server with command-line options (`Server/`)
- [x] Clients only receive what they can see
- [x] Save and load, autosave, continue
- [x] The game reconnects by itself, and players get their bases back
- [x] Open matches on the local network show up in the join page (tested on one PC only)
- [x] Load test: 60 network players and 12 AIs, 2 to 2.5 ms per tick
- [x] More and better ships (`Tools/Blender`): two designs for each of the six ship types, three stations, three turrets

## Phase 7: Social (last priority)

- [x] Chat window: all, clan, private
- [x] AI players that chat like people: small local language model, with prewritten lines as fallback (220 tests, `Tools/ChatLab/README.md` compares nine models)
- [x] Clans: create, join, invite, lead; AI players answer, and found clans among themselves in larger matches

## After the first play test

- [x] Pictures of the ships instead of icons, on buttons and on the map
- [x] Range and fire arc of the ship or turret under the pointer
- [x] Fire arcs per ship: nobody turns to fire at what is inside its arc
- [x] Diamond formation
- [x] Growing circle for orders
- [x] Home bases are safe; captured bases are protected for five minutes
- [x] Wider zoom, half-size ships and turrets, larger bases, 50% more room between them
- [x] High fire rate with low damage; siege guns stay slow and heavy. More smoke
- [x] Shields with five levels
- [x] Structures that are upgraded one by one: refinery, reactor, storage, shield, shipyard, and a radar to build
- [x] Ships are built in the open on a pad, as an outline that fills in, then fly out

## Special bases and larger ships

- [x] Ship classes from light aircraft (S) to capital (XL)
- [x] Neutral capital, void and support bases away from home bases: 1 in 30, 1 in 30, 1 in 10, at least one of each. Capital and void ones have all six turrets
- [x] Capital base: dreadnought, super dreadnought, two carriers that rebuild their craft
- [x] Void base: void energy, wormholes, three void warships that pass shields and disable ships
- [x] Support base: jammer, radar, shield, stealth and repair ships
- [x] Shields are faint bubbles that light up where they are hit
- [x] Interface shows names, pictures and numbers instead of sentences
- [x] Computer players conquer special bases and use their ships
- [x] Own models for the 14 new ships and three stations

## After the second play test

- [x] Lasers stay on a moving target; the capture circle fills without steps
- [x] Any number of ships on order, counted per type and paid for while they are built
- [x] Upgrades pay for themselves two to three times faster, and a level 5 base earns as much as seven new ones
- [x] Smaller panel for selected ships
- [x] Right-drag spreads ships along a line; a diamond turns and moves as one
- [x] Owner's name above each base; green for own bases, blue for the clan, red for enemies, a double ring for homes
- [x] Shields work and recharge while they are upgraded; three times their hit points, and three times the storage from level 2
- [x] Marker of an order half as large
- [x] New ships fly to the nearest group near their hangar and join it, its control groups too
- [x] A group keeps its formation and everyone their place in it, until it is spread, split or gets others
- [x] Home bases can be defeated: 500,000 hit points behind turrets and shield, then a conqueror takes them
- [x] Population cap 2,000, large ships need a little less of it, void shots cost half
- [x] One minute before a new turret can stand where one was destroyed, unless the base is captured
- [x] Weapons do the same damage to every ship, artillery five times as much to turrets; no more armour classes
- [x] Turrets repair 1% of their hit points every second and do four times the damage
- [x] Dreadnoughts and carriers with three times the hit points and damage
- [x] Much stronger base shields at high levels: 5,000 to 210,000 hit points
- [x] A station upgrade is cancelled with a right click only
- [x] Minimap with squares of one size for bases and small dots for ships, in the colours of the bases
- [x] Every base shows in the fog of war, grey and dim, and tells only its kind; the server keeps the rest to itself
- [x] Bases 50% further apart, homes at least three bases apart, and at least eight bases per player, so more players get a larger map

## To do

- [ ] Artillery sees less far than it shoots, and less far than turrets shoot, so it needs scouts or radar to use its range. Its sight is long for now, which makes it easier to test whether it outranges turrets (`Vision` in `GameData`, and the check there that ships see as far as they shoot)
