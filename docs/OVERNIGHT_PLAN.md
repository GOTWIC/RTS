# Overnight plan

Branch: `overnight/revival` (pushed to GitHub, `master` is untouched). Status is updated as work lands.
Legend: `[ ]` to do, `[~]` in progress, `[x]` done and checked, `[!]` blocked or needs a decision.

## Phase 0: Baseline and engine

- [ ] Get a Windows player build working (editor-only `using` lines currently break it)
- [x] Move to Unity 6000.7.1f1 and from Mirror 66 to Mirror 96.11.6
- [x] Command-line scripts for compile, tests and builds, so every change can be checked

## Rewrites decided on

- Unit simulation: from one networked GameObject per unit to a standalone server simulation (`Assets/Game/Sim`)
- Replication: from per-object sync to delta snapshots of what each player can see (`Assets/Game/Protocol`)
- Mirror stays as transport and session layer only, on its current version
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

- [ ] Edit mode tests for pure logic (damage, targeting choice, base assignment, costs)
- [ ] Play mode tests that host a match and check spawning, combat and capture
- [ ] Automated smoke test of the built player

## Phase 3: Core RTS loop

- [ ] Resources: income per owned base, storage, server-side costs
- [ ] Unit production queue with build times, progress and cancel
- [ ] Turret building and repair with costs
- [ ] Data-driven unit and turret stats (ScriptableObjects)
- [ ] Formation movement, so groups stop fighting over one point
- [ ] Attack-move, stop, hold position and patrol orders
- [ ] Control groups, double-click to select a type, shift-queue orders
- [ ] Smarter targeting: closest, weakest or highest threat
- [ ] Win and lose conditions, match summary

## Phase 4: AI opponents

- [ ] Server-side AI players that own bases like a real player
- [ ] Economy and build decisions
- [ ] Scouting, attack waves, defence and base capture
- [ ] Difficulty levels
- [ ] AI against AI matches run without graphics, used to find bugs and balance problems

## Phase 5: Feel and interface

- [ ] HUD: resources, selection panel, production queue, alerts
- [ ] Working main menu: solo against AI, host, join, settings
- [ ] Minimap: units, camera view, attack alerts, right-click orders
- [ ] Fog of war
- [ ] Keyboard camera movement, smoother zoom, jump to base
- [ ] Hit, death and capture effects with pooling

## Phase 6: Towards the MMO

- [ ] Dedicated server build and command-line options
- [ ] Interest management, so clients only receive what is near them
- [ ] Save and load the world on the server
- [ ] Reconnecting players get their bases back
- [ ] Load test with many simulated units and clients
- [ ] More ship variety beyond one model per role

## Phase 7: Social (last priority)

- [ ] Chat: global, team, clan and private, with rate limits and muting
- [ ] AI players that chat like people: compare small local language models, with prewritten lines as fallback
- [ ] Clans: create, invite, join, leave, roles, shared vision and no friendly fire
