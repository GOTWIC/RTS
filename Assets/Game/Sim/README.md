# RTS.Sim

The authoritative game simulation: plain C# 9, no Unity types, no networking. The server owns a `World`, feeds it
commands, steps it, and sends each client what that client's faction may see.

Tests: `dotnet test Tools/SimTests`, or RTS.Sim.Tests in Unity's Test Runner.
Benchmark: `dotnet run -c Release --project Tools/SimTests/Bench`.

```csharp
var world = new World(new WorldConfig { Seed = 42, FactionCount = 8 }); // generates a map
// for every command received since the last tick (faction comes from the connection, never from the message):
RejectReason reason = world.Submit(faction, Command.Move(ids, count, new Vec2(x, z)));
// TickRate times per second (default 20):
world.Step();
foreach (ref readonly SimEvent e in world.Events)
{
    SimEvent copy = e;
    if (world.FilterEvent(faction, ref copy)) Send(copy);
}
int n = world.QueryUnits(faction, new Rect2(min, max), idBuffer); // idBuffer: EntityId[]
for (int k = 0; k < n; k++)
    if (world.TryGetUnit(faction, idBuffer[k], out UnitInfo unit)) Write(unit);
```

## Ground rules

- **Single-threaded.** Call everything from one thread. Submit and query between Steps, never during one.
- **Viewer.** Methods with a `viewer` parameter return only what that faction can see. `World.ServerView` (-1) sees
  everything: never send its results to a client. An unknown viewer sees nothing.
- **Factions.** 0 is `World.Neutral`, 1..`MaxFactionId` are players (human or AI, the simulation does not care).
- **Coordinates.** `Vec2(X, Z)` is Unity's (x, 0, z). `Facing` is a unit vector; yaw is `atan2(X, Z)`.
- **EntityId** is one `uint` (`Value`), safe to send. `default` is `None`. A stale id never resolves to a newer entity.
- **Buffers.** List-filling methods take a `Span<T>` (an array converts by itself), write from index 0, and return
  how many entries they wrote. They do not clear the rest. When the return value equals the buffer length, there may be
  more. Order is deterministic, but not sorted by distance.
- **Allocation.** Nothing allocates except where marked *allocates*. The event buffer grows to its peak size once.
- **Errors.** Only the constructor, `TryLoad` with a bad config, `Save` to a failing stream, and `GetAsteroid` out of
  range throw. Bad ids and arguments give `false`, 0, `None` or a `RejectReason`.

## World

### Lifecycle and state

| Member | Meaning |
|---|---|
| `World(WorldConfig config)` | New match. *Allocates.* Throws `ArgumentException` for a bad config. Generates a map when `config.Map` is null |
| `void Step()` | Advances one tick |
| `ReadOnlySpan<SimEvent> Events` | Unfiltered events of the last Step, and of calls made just before it. Valid until the next Step |
| `int Tick`, `int TickRate`, `double Time` | Current tick, ticks per second, simulated seconds |
| `float MapHalfSize` | The map spans plus and minus this on both axes |
| `int UnitCount`, `ProjectileCount`, `BaseCount`, `AsteroidCount`, `MaxFactionId` | Totals (unfiltered) |
| `WorldConfig Config`, `GameData Data` | As passed in. Read only |
| `Asteroid GetAsteroid(int index)` | Position and radius. Asteroids are public knowledge |
| `WeaponDef GetWeapon(int weaponIndex)` | Weapon behind `SimEvent.Item` or `ProjectileInfo.Weapon`. Null if unknown |
| `MatchInfo GetMatch()` | Over or not, winner and winning alliance, domination leader and progress |

### Commands

| Member | Meaning |
|---|---|
| `RejectReason Submit(int factionId, in Command command)` | Checks and applies at once. `None` means accepted. A rejection also raises `OrderRejected` for the sender |

Build commands with the static methods of `Command`: `Move`, `AttackMove`, `Patrol`, `Attack`, `Stop`, `HoldPosition`,
`Capture`, `Follow`, `Train`, `CancelTraining`, `SetRally`, `ClearRally`, `BuildTurret`, `CancelTurret`, `UpgradeBase`,
`CancelUpgrade`, `UpgradeStructure`, `CancelStructure`, `OpenWormhole`. The `Units` array is not kept, so reuse it.

- All fields may be garbage from a hostile client. When decoding, cap the array length you allocate yourself.
- Units in the list that are dead or not the sender's are skipped. `NoValidUnits` if none remain.
- Positions outside the map are clamped to it. NaN and infinity are rejected.
- `InvalidTarget` covers "does not exist", "is hidden from you" and "wrong side" on purpose.
- `Queued = true` appends behind the current order (up to `MaxQueuedOrders`). Hold and Patrol give way to the queue,
  Follow ends when its target is gone, Capture when the base is taken.
- Attack skips unarmed units and Capture skips everything but Conquerors. `WrongUnitType` if none are left.
- Nothing limits how many commands a client sends per second. The network layer has to.

### Units and projectiles

| Member | Meaning |
|---|---|
| `bool TryGetUnit(int viewer, EntityId id, out UnitInfo info)` | False if dead or hidden. Order fields only for the owner and ServerView (`HasOrders`) |
| `int QueryUnits(int viewer, Vec2 center, float radius, Span<EntityId> results, QueryFilter filter = QueryFilter.All)` | Visible units whose centre is in the circle |
| `int QueryUnits(int viewer, in Rect2 area, Span<EntityId> results, QueryFilter filter = QueryFilter.All)` | Same for a rectangle |
| `int GetFactionUnits(int faction, Span<EntityId> results)` | All units of a faction, in slot order. Not filtered: for the owner and the server |
| `bool TryGetProjectile(int viewer, EntityId id, out ProjectileInfo info)` | False if gone or hidden |
| `int QueryProjectiles(int viewer, Vec2 center, float radius, Span<EntityId> results)` | Visible projectiles in the circle |
| `int QueryProjectiles(int viewer, in Rect2 area, Span<EntityId> results)` | Same for a rectangle |

`QueryFilter`: `All`, `Own` (viewer's own), `Allied` (own and allies), `Enemies` (everyone else, neutral included).
With ServerView every filter acts as `All`.

### Bases

| Member | Meaning |
|---|---|
| `bool TryGetBase(int viewer, int baseIndex, out BaseInfo info)` | False only for a bad index. Position is always set; owner and tier are the last seen ones; see `IsExplored`, `IsVisible`, `HasPrivateInfo`. Computer players use what they last saw; people are sent only the kind of a base they do not see now (`BaseView`) |
| `bool TryGetTurret(int viewer, int baseIndex, int slot, out TurretInfo info)` | False if the slot is empty or the turret is hidden. Slots 0..5 (`World.TurretSlots`) |
| `bool TryGetTurret(int viewer, EntityId id, out TurretInfo info)` | Same by id |
| `int GetProductionQueue(int viewer, int baseIndex, Span<QueueEntry> results)` | Types with their numbers; the first is in production. 0 entries unless the viewer owns the base |
| `Vec2 GetTurretPosition(int baseIndex, int slot)` | Where a slot is. Public knowledge |

Base ids are fixed: `EntityId.ForBase(baseIndex)`.

### Fog of war

| Member | Meaning |
|---|---|
| `bool IsVisible(int viewer, Vec2 position)` | Seen right now. Includes what allies see |
| `bool IsExplored(int viewer, Vec2 position)` | Seen now or earlier |
| `FogState GetFog(int viewer, Vec2 position)` | `Unexplored`, `Explored` or `Visible` |
| `int FogWidth`, `float FogCellSize` | The fog is a square grid of FogWidth x FogWidth cells, starting at (-half, -half), row by row along X |
| `int CopyFog(int viewer, Span<byte> results)` | `FogState` per cell. Returns cells written, or 0 if the buffer is smaller than FogWidth² |

The unit of vision is the fog cell (50 x 50 by default), so sight ends up to about half a cell off the exact circle.
Fog is refreshed every `VisionInterval` ticks (default 5, so up to 0.25 s old).

### Events

| Member | Meaning |
|---|---|
| `bool FilterEvent(int viewer, ref SimEvent e)` | False if the viewer must not learn of it. Otherwise blanks the fields it must not see (for example the id of a hidden shooter), so pass a copy |

Field meaning per type is documented on `SimEventType`.

### Factions, alliances and players

| Member | Meaning |
|---|---|
| `bool TryGetFaction(int faction, out FactionInfo info)` | Resources, income, population, counts, `FactionStats`, controller, alliance. Not filtered: private to that faction |
| `bool TryAddFaction(FactionController controller, out int faction, int baseIndex = -1)` | Late joiner. Gets a neutral base (the most remote one by default), start turrets, units and resources. False when no id or neutral base is left |
| `bool RemoveFaction(int faction, bool regarrison = true)` | Gone for good: units vanish, bases turn neutral. Raises `FactionEliminated` with Item 1 |
| `bool SetController(int faction, FactionController controller)` | Label only, for example Human to None on disconnect and back on reconnect. The faction keeps everything, and its units keep their orders |
| `bool AreAllied(int a, int b)` | The only side check in the simulation. True for the same faction or a shared alliance id |
| `int GetAlliance(int faction)`, `bool SetAlliance(int faction, int alliance)` | 0 is none. Takes effect at once: shared vision, no targeting, no damage, mutual repair. Allies win together |

A dropped player: call `SetController(faction, None)` and keep the faction, or hand it to an AI with `Ai`. Call
`RemoveFaction` once you give up on them.

### Trusted server calls

`EntityId SpawnUnit(UnitType, int faction, Vec2)`, `bool KillUnit(EntityId)`, `bool SetUnitHp(EntityId, float)`,
`bool SetResources(int faction, float metal, float energy)`, `bool SetBaseOwner(int baseIndex, int faction)`,
`EntityId AddTurret(int baseIndex, int slot, TurretType)`, `bool RemoveTurret(int baseIndex, int slot)`.
Free and unchecked: never reachable from a client.

### Persistence

| Member | Meaning |
|---|---|
| `byte[] Save()` | Whole world with version and checksum. *Allocates* |
| `void Save(Stream stream)` | Same, written to a stream. *Allocates* |
| `static bool TryLoad(byte[] data, WorldConfig config, out World world, out LoadError error)` | *Allocates.* Never throws for bad data. Use the config of the original match; its Map and Seed are ignored |
| `ulong ComputeStateHash()` | Hash of everything that is saved. Reuses a buffer after the first call. Takes about as long as Save |

A loaded world continues exactly like the original. Save between Steps. Not saved: `Events`, `Config`, `Data`.

## Rules worth knowing

All numbers are in `GameData`.

- **Capture.** A base without a finished turret is conquerable. A Conqueror inside `CaptureRadius` takes it after
  `CaptureTime`, if it is parked there or has a Capture order for that base. Passing through on another order does not
  count, because a capture uses the Conqueror up. Any hostile unit in the circle contests: progress decays. A turret
  finished in time cancels the capture. The new owner gets one free turret; queue, upgrade and rally point are cleared
  without a refund.
- **Home bases** have `HomeBaseHp` hit points of their own besides turrets and shield, and can be taken once all of that
  is gone. Ships with an Attack order on the base shoot the turrets first, then the station; by themselves only idle
  ones shoot at it. It repairs itself after `HomeBaseQuietTime`, or `HomeBaseDownTime` once it is down. Who takes it
  gets an ordinary base. With `SafeHomeBases` nothing can hurt or take them. Either way they don't count for Domination
  or Conquest, which are decided by the bases in between.
- **Protection.** For `CaptureProtection` seconds after a capture no turret of the base can be hurt. Turrets built in
  that time share what is left of it; they don't extend it.
- **Turret repairs.** A finished turret gets `TurretRepairShare` of its hit points back every second, under fire too.
- **Turret slots.** After a turret was destroyed its slot stays empty for `TurretRebuildDelay` (`NotReady`), so the
  defender cannot replace it at once. Who takes the base can build in every slot right away. Cancelled construction leaves it free, and turrets that come for free ignore it.
- **Structures.** Every base has a refinery, reactor, storage, shield generator and shipyard at level 1 or higher, and
  can build a radar. Each is upgraded on its own; the tier of the station limits the level. All numbers are in
  `GameData.Structures`.
- **Shields** take `ShieldReduction` of the damage to turrets out of their own hit points. They recharge all the time, at
  half speed until `ShieldQuietTime` seconds passed without damage. At 0 the shield is off for `ShieldDownTime`, then
  comes back with `ShieldRestartShare`. During an upgrade of the generator it is never off: it recharges from 0 at once.
- **Fire arcs.** A weapon fires at anything within `FireArcDegrees` around the bow and only turns for targets outside.
- **Fixed places.** A group keeps its formation, and everyone their place in it, for all later orders. Only spreading it
  along a path, sending less than 70% of it, or sending others along makes a new one.
- **New ships.** Without a rally point, a ship built by a person flies to the nearest own ship within `JoinRange` of the
  hangar and takes a free place next to it, in its formation if it has one (`UnitJoined`). Computer players send theirs.
- **Formation.** Groups fly in a diamond, front ranks first, each ship at the pace that brings all of them in together.
  Ordered on, a group that stands in formation turns and travels as one body. An order with a `Path` spreads the ships evenly along it.
  Extra large ships fly alone, side by side and each at its own speed; a group of smaller ships escorts at most one of them.
- **Turrets under construction** can be shot, and do not protect the base until finished.
- **Counters.** Frigates beat fighters, fighters beat artillery, artillery beats frigates and turrets.
- **Vision matters for shooting.** A side only targets what it (or an ally) sees. Artillery outranges its own sight,
  so it needs a spotter.
- **Resources.** Income stops at the storage cap. Refunds may go above it. Any number of ships can wait at a base; each is
  paid for while it is built, and grows slower when money runs short. The next one starts once the population cap has room.
- **Movement.** Moving units pass through each other softly; resting units spread out until they no longer overlap.
- **Elimination.** No bases and no Conquerors. The remaining units are removed.
- **Alliances** win LastStanding (shown as Conquest) and Domination together.

## Files

`World.cs` holds the state and the tick order. The other `World.*.cs` files each hold one system: Units (orders and
targets), Movement, Combat, Bases, Factions (economy, alliances, victory), Vision, Commands, Queries, Persistence.
Whoever adds state must add it to `SyncState` in `World.Persistence.cs` and raise `SaveVersion` (skip it for a lower `StateStream.Version`, so that older saves still load); saving, loading and
hashing then all follow.

## Other types

- `WorldConfig`, `MatchRules`, `MapSettings`, `MapDefinition`, `BaseSpawn`, `Asteroid`: setup.
- `GameData` (`UnitDef`, `TurretDef`, `WeaponDef`, `BaseTierDef`): every gameplay number. `GameData.CreateDefault()`.
- `MapGenerator.Generate(MapSettings settings, float mapHalfSize, int factionCount, GameData data, ulong seed)`:
  returns a `MapDefinition`. *Allocates.*
- `UnitInfo`, `ProjectileInfo`, `BaseInfo`, `TurretInfo`, `FactionInfo`, `FactionStats`, `MatchInfo`: plain structs.
- **Kinds of bases.** `GameData.BaseKinds`: every base builds the standard ships, a capital, void or support base also
  those with that `BuiltAt`. They start neutral, away from home bases; the map has at least one of each.
- **Carriers** launch craft at what comes into `Hangar.Range` and rebuild lost ones. Craft take no orders, cost no
  population and fall apart soon after their carrier is lost.
- **Void energy** is made and stored by void bases only. Void weapons use it up, pass shields and disable ships for
  `DisableSeconds`, but not turrets.
- **Wormholes** cost `WormholeShare` of what one void base stores and stay open for `WormholeTime`. Moving to an end means
  going through (`OrderType.Enter`). Anyone may use them, in both directions, except extra large ships.
- **Jammers** hide everything around them from enemies that are not very close, radar or not.
- **Cloaked ships** are hidden from enemies until they fire, and again `CloakDelay` seconds after the last shot.
