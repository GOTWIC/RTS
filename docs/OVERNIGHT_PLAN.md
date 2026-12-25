# Overnight plan

Branch: `overnight/revival` (local only, not pushed). Status is updated as work lands.
Legend: `[ ]` to do, `[~]` in progress, `[x]` done and checked, `[!]` blocked or needs a decision.

## Phase 0: Baseline and engine

- [ ] Import and compile on the installed editor (2022.2.2f1), record every error
- [ ] Get a Windows player build working (editor-only `using` lines currently break it)
- [~] Move to Unity 6000.7.1f1 and from Mirror 66 to Mirror 96.11.6
- [ ] Command-line scripts for compile, tests and builds, so every change can be checked

## Rewrites decided on

- Unit simulation: from one networked GameObject per unit to a standalone server simulation (`Assets/Game/Sim`)
- Replication: from per-object sync to delta snapshots of what each player can see (`Assets/Game/Protocol`)
- Mirror stays as transport and session layer only, on its current version
- Rendering: instanced units with one shared shader, new models generated in Blender (`Tools/Blender`)
- Models from the internet are placeholders. They get replaced over time, not tonight

## Phase 1: Bugs found by reading the code

Crashes and exceptions
- [ ] `Targetable.Update` removes from a list while looping over it
- [ ] `BuildingEnemyRadar.manageTarget` indexes an empty list when all enemies in it are dead
- [ ] `PlayerScript` reads `connectionToClient.connectionId` on units that no player owns
- [ ] `UnitSelectionHandler` and `UnitCommander` keep using selected units after they die
- [ ] `UnitSelectionHandler` reads `NetworkClient.connection.identity` before it exists
- [ ] `MyNetworkManager.Update` uses `cube` without checking it; `OnServerAddPlayer` assumes bases exist

Wrong behaviour
- [ ] `Unit` and `Turret` subscribe to `ServerOnDie` again in `OnDestroy` instead of unsubscribing
- [ ] Home base fallback never runs (`retries == 10`, limit is 100) and picks randomly instead of by index
- [ ] The camera moves to the new player's base on the host, not on that player's own client
- [ ] Clients call the server-only `BaseState.getBaseState`, so neutral bases show as enemies
- [ ] A base strips its owner's authority every frame while conquerable
- [ ] Two APCs in range at once can both capture the same base
- [ ] Missile target is only sent to clients, so a dedicated server never moves the missile
- [ ] Missile destroy logic runs server-only code on clients and can deal damage twice
- [ ] Turret aim check ignores negative angles, so turrets fire while facing away
- [ ] `Targeter.clearTarget` leaves the old target setter in place
- [ ] Clicks on the UI and minimap also start a unit selection
- [ ] Name colours use 0-255 values where Unity expects 0-1

Trust and performance
- [ ] Clients send a `turretUpdate` command every frame for every base they own
- [ ] `CmdSetTarget`, `CmdSpawnUnit` and `CmdSpawnTurret` trust client input
- [ ] Radars allocate and scan the whole physics world every frame
- [ ] Base and turret colours are re-applied every frame instead of on change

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
