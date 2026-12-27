using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session.Tests
{
    /// <summary>A server and its clients in one process, with a network that can lose and reorder packets.</summary>
    internal sealed class Loopback
    {
        private readonly List<(bool ToServer, int Connection, byte[] Data, Delivery Delivery)> wire = new List<(bool, int, byte[], Delivery)>();
        private readonly Random random = new Random(5);
        private readonly Dictionary<int, ClientGame> clients = new Dictionary<int, ClientGame>();
        private int next = 1;

        public ServerGame Server;
        public double Loss;
        public readonly List<int> Disconnected = new List<int>();

        public Loopback(ServerGame.Settings settings = null, WorldConfig config = null)
        {
            Host(new ServerGame(new World(config ?? Config()), Send, settings));
        }

        public static WorldConfig Config(int factions = 2) => new WorldConfig { Seed = 7, FactionCount = factions, MaxFactions = 8 };

        public void Send(int connection, ArraySegment<byte> data, Delivery delivery)
        {
            if (delivery == Delivery.Unreliable) { Assert.LessOrEqual(data.Count, ProtocolInfo.MaxPacket); }
            wire.Add((false, connection, data.ToArray(), delivery));
        }

        public void Host(ServerGame server)
        {
            Server = server;
            Server.Disconnect += Disconnected.Add;
        }

        public ClientGame Join(string name, string token, out int connection, bool spectate = false)
        {
            int id = connection = next++;
            var client = new ClientGame((data, delivery) => wire.Add((true, id, data.ToArray(), delivery)));
            clients.Add(id, client);
            Server.OnConnected(id);
            client.SendHello(name, token, spectate);
            Deliver();
            return client;
        }

        public void Leave(int connection) { clients.Remove(connection); Server.OnDisconnected(connection); }

        public void Deliver()
        {
            for (int i = 0; i < wire.Count; i++)
            {
                var (toServer, connection, data, delivery) = wire[i];
                if (delivery == Delivery.Unreliable && random.NextDouble() < Loss) { continue; }
                if (toServer) { Server.Receive(connection, new ArraySegment<byte>(data)); }
                else if (clients.TryGetValue(connection, out ClientGame client)) { client.Receive(new ArraySegment<byte>(data)); }
            }
            wire.Clear();
        }

        public void Run(int ticks)
        {
            for (int i = 0; i < ticks; i++) { Server.Refresh(1f / Server.World.TickRate); Server.Step(); Deliver(); }
        }
    }

    public class SessionTests
    {
        private static EntityId[] UnitsOf(World world, int faction)
        {
            var ids = new EntityId[1000];
            return ids.Take(world.GetFactionUnits(faction, ids)).ToArray();
        }

        private static void AssertSameUnits(Loopback net, ClientGame client)
        {
            ClientGame.Frame frame = client.Frames[client.Frames.Count - 1];
            var expected = new EntityId[8192];
            float h = net.Server.World.MapHalfSize;
            int n = net.Server.World.QueryUnits(client.Faction, new Rect2(new Vec2(-h, -h), new Vec2(h, h)), expected);
            CollectionAssert.AreEquivalent(expected.Take(n).Select(e => e.Value), frame.Units.Select(u => u.Id));
        }

        [Test]
        public void ClientSeesItsStart()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            ClientGame b = net.Join("Bob", "token-bob-1", out _);
            net.Run(20);
            Assert.IsTrue(a.IsReady && b.IsReady);
            Assert.AreNotEqual(a.Faction, b.Faction);
            Assert.AreEqual(net.Server.World.BaseCount, a.Bases.Length);
            Assert.AreEqual(1, a.Bases.Count(v => v.IsOwnedBy(a.Faction)));
            Assert.IsTrue(a.Bases.Single(v => v.IsOwnedBy(a.Faction)).Info.HasPrivateInfo);
            Assert.IsFalse(a.Bases.Any(v => v.IsOwnedBy(b.Faction)), "the other player's base is hidden in the fog");
            Assert.AreEqual("Bob", a.Players[b.Faction].Name);
            Assert.Greater(a.Economy.Metal, 0);
            AssertSameUnits(net, a);
            Assert.AreEqual(0, a.BadMessages + b.BadMessages + net.Server.BadMessages);
        }

        [Test]
        public void BasesInTheFogTellOnlyWhatKindTheyAre()
        {
            WorldConfig config = Loopback.Config();
            config.MapHalfSize = 1200f;
            config.Map = new MapDefinition
            {
                Bases = new[] { new BaseSpawn(new Vec2(-800f, -800f), 1, 1), new BaseSpawn(new Vec2(800f, 800f), 1, 2), new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Void) }
            };
            var net = new Loopback(null, config);
            ClientGame a = net.Join("Ann", "token-ann-1", out _), b = net.Join("Bob", "token-bob-1", out _);
            World world = net.Server.World;
            void Hidden(bool explored)
            {
                BaseInfo info = a.Bases[2].Info;
                Assert.AreEqual(BaseKind.Void, info.Kind);
                Assert.AreEqual(explored, info.IsExplored);
                Assert.IsFalse(info.IsVisible || info.IsHome || info.HasPrivateInfo);
                Assert.AreEqual((0, 0, 0u, 0), (info.Owner, info.Tier, info.Levels, info.TurretCount));
                Assert.IsTrue(a.Bases[2].Turrets.All(t => t.State == TurretState.Empty));
            }
            net.Run(10);
            Hidden(false);
            world.SetBaseOwner(2, a.Faction);
            net.Run(10);
            Assert.AreEqual((a.Faction, 2), (a.Bases[2].Info.Owner, a.Bases[2].Info.Tier));
            Assert.IsTrue(a.Bases[2].Info.IsVisible);
            // Lost, and nothing of it is remembered
            world.SetBaseOwner(2, b.Faction);
            net.Run(10);
            Hidden(true);
            Assert.IsTrue(b.Bases[2].IsOwnedBy(b.Faction));
            Assert.AreEqual(0, a.BadMessages);
        }

        [Test]
        public void OrdersMoveUnitsAndTrainMore()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            net.Run(5);
            BaseView home = a.Bases.Single(v => v.IsOwnedBy(a.Faction));
            EntityId[] own = UnitsOf(net.Server.World, a.Faction);
            net.Server.World.TryGetUnit(a.Faction, own[0], out UnitInfo before);
            a.SendCommand(Command.Move(own, own.Length, before.Position + new Vec2(before.Position.X > 0 ? -200 : 200, 0)));
            a.SendCommand(Command.Train(home.Info.Index, UnitType.Scout));
            net.Deliver();
            net.Run(6);
            Assert.AreEqual(1, home.Info.QueueLength);
            Assert.AreEqual(UnitType.Scout, home.Queue[0].Type);
            net.Run(200);
            net.Server.World.TryGetUnit(a.Faction, own[0], out UnitInfo after);
            Assert.Greater((after.Position - before.Position).Length, 60f);
            Assert.AreEqual(own.Length + 1, UnitsOf(net.Server.World, a.Faction).Length);
            AssertSameUnits(net, a);
        }

        [Test]
        public void ClientsKnowSpecialBasesAndWhatTheirShipsDo()
        {
            WorldConfig config = Loopback.Config();
            config.MapHalfSize = 1200f;
            config.Data.WormholeTime = 5f;
            config.Map = new MapDefinition
            {
                Bases = new[]
                {
                    new BaseSpawn(new Vec2(-800f, -800f), 1, 1), new BaseSpawn(new Vec2(800f, 800f), 1, 2), new BaseSpawn(Vec2.Zero, 2, 0, BaseKind.Void),
                    new BaseSpawn(new Vec2(-800f, 800f), 2, 0, BaseKind.Capital), new BaseSpawn(new Vec2(800f, -800f), 1, 0, BaseKind.Support)
                }
            };
            var net = new Loopback(null, config);
            ClientGame a = net.Join("Ann", "token-ann-1", out _), b = net.Join("Bob", "token-bob-1", out _);
            World world = net.Server.World;
            CollectionAssert.AreEqual(new[] { BaseKind.Standard, BaseKind.Standard, BaseKind.Void, BaseKind.Capital, BaseKind.Support }, b.Bases.Select(v => v.Info.Kind));
            net.Run(10);
            Assert.AreEqual(0, a.Economy.VoidStorage);

            world.SetBaseOwner(2, a.Faction);
            world.SetVoid(a.Faction, 1e6f);
            EntityId ship = world.SpawnUnit(UnitType.Wormhole, a.Faction, new Vec2(0f, -160f)), carrier = world.SpawnUnit(UnitType.Carrier, a.Faction, new Vec2(200f, 0f)),
                shield = world.SpawnUnit(UnitType.ShieldShip, a.Faction, new Vec2(-200f, 0f)), hidden = world.SpawnUnit(UnitType.Stealth, a.Faction, new Vec2(0f, 200f));
            world.SpawnUnit(UnitType.Scout, b.Faction, new Vec2(0f, 280f));
            net.Run(10);
            Assert.AreEqual(BaseKind.Void, a.Bases[2].Info.Kind);
            Assert.Greater(a.Economy.VoidStorage, 0);
            Assert.AreEqual(world.WormholePrice(a.Faction), a.Economy.WormholePrice, 0.01f);
            EntityState StateOf(ClientGame game, EntityId id) => game.Frames[game.Frames.Count - 1].Units.Single(u => u.Id == id.Value);
            Assert.AreEqual(12, UnitBits.CraftTotal(StateOf(a, carrier).Extra));
            Assert.AreEqual(1f, UnitBits.Shield(StateOf(a, shield).Extra));
            Assert.AreEqual(1f, UnitBits.Readiness(StateOf(a, ship).Extra));
            Assert.IsTrue(UnitBits.IsCloaked(StateOf(a, hidden).Flags));
            Assert.IsFalse(b.Frames[b.Frames.Count - 1].Units.Any(u => u.Id == hidden.Value));

            SimEvent? opened = null;
            a.EventArrived += e => { if (e.Type == SimEventType.WormholeOpened) { opened = e; } };
            var goal = new Vec2(-700f, -550f);
            a.SendCommand(Command.OpenWormhole(new[] { ship }, 1, goal));
            net.Deliver();
            net.Run(6);
            Assert.AreEqual(1, a.Wormholes.Count);
            Assert.IsTrue(a.Wormholes[0].SeesNear && a.Wormholes[0].SeesFar);
            Assert.Less(Vec2.Distance(a.Wormholes[0].Far, goal), 60f);
            Assert.Less(Vec2.Distance(opened.Value.TargetPosition, a.Wormholes[0].Far), 1f);
            Assert.Less(UnitBits.Readiness(StateOf(a, ship).Extra), 0.1f);
            net.Run(110);
            Assert.AreEqual(0, a.Wormholes.Count);
            Assert.AreEqual(0, a.BadMessages + b.BadMessages + net.Server.BadMessages);
        }

        [Test]
        public void EveryoneSeesWhoIsAboutToWin()
        {
            WorldConfig config = Loopback.Config();
            config.Match = new MatchRules { Mode = MatchMode.Domination, DominationShare = 0.6f, DominationSeconds = 60f };
            var net = new Loopback(null, config);
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            ClientGame b = net.Join("Bob", "token-bob-1", out _);
            net.Run(41);
            Assert.AreEqual(0, b.GoalLeader);
            int home = b.Bases.Single(v => v.IsOwnedBy(b.Faction)).Info.Index, start = a.Bases.Single(v => v.IsOwnedBy(a.Faction)).Info.Index;
            for (int i = 0; i < net.Server.World.BaseCount; i++) { if (i != home) { net.Server.World.SetBaseOwner(i, a.Faction); } }
            net.Run(20 * 10);
            Assert.AreEqual(a.Faction, b.GoalLeader);
            Assert.AreEqual(50, b.GoalSeconds, 2);
            Assert.AreEqual(b.GoalSeconds, a.GoalSeconds);
            for (int i = 0; i < net.Server.World.BaseCount; i++) { if (i != home && i != start) { net.Server.World.SetBaseOwner(i, 0); } }
            net.Run(41);
            Assert.AreEqual(0, b.GoalLeader);
            Assert.AreEqual(0, a.BadMessages + b.BadMessages);
        }

        [Test]
        public void SurvivesHeavyPacketLoss()
        {
            var net = new Loopback { Loss = 0.4 };
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            EntityId[] own = UnitsOf(net.Server.World, a.Faction);
            a.SendCommand(Command.Patrol(own, own.Length, new Vec2(0, 0)));
            net.Run(400);
            net.Loss = 0;
            net.Run(4);
            AssertSameUnits(net, a);
            Assert.AreEqual(0, a.BadMessages);
        }

        [Test]
        public void CannotCommandSomeoneElsesUnits()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            ClientGame b = net.Join("Bob", "token-bob-1", out _);
            RejectReason reason = RejectReason.None;
            a.EventArrived += e => { if (e.Type == SimEventType.OrderRejected) { reason = e.Reason; } };
            EntityId[] theirs = UnitsOf(net.Server.World, b.Faction);
            a.SendCommand(Command.Move(theirs, theirs.Length, new Vec2(0, 0)));
            net.Deliver();
            net.Run(2);
            Assert.AreEqual(RejectReason.NoValidUnits, reason);
        }

        [Test]
        public void ReturningPlayerGetsTheirFactionBack()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out int connection);
            net.Join("Bob", "token-bob-1", out _);
            net.Run(5);
            net.Leave(connection);
            net.Run(5);
            ClientGame thief = net.Join("Ann", "some-other-token", out _);
            Assert.AreEqual(RefuseReason.NameTaken, thief.Refused);
            ClientGame back = net.Join("Ann", "token-ann-1", out _);
            net.Run(5);
            Assert.AreEqual(a.Faction, back.Faction);
            Assert.AreEqual(1, back.Bases.Count(v => v.IsOwnedBy(back.Faction)));
        }

        private static WorldConfig Endless(int factions)
        {
            WorldConfig config = Loopback.Config(factions);
            config.MaxFactions = 3;
            config.Match = new MatchRules { Mode = MatchMode.Endless };
            return config;
        }

        private static void Defeat(Loopback net, int faction)
        {
            net.Server.World.RemoveFaction(faction);
            net.Run(2);
        }

        [Test]
        public void ANewPlayerNeverSharesAFactionWithItsDefeatedOwner()
        {
            var net = new Loopback(null, Endless(3));
            ClientGame a = net.Join("Ann", "token-ann-1", out int annsLine);
            net.Join("Bob", "token-bob-1", out _);
            net.Join("Cid", "token-cid-1", out _);
            net.Run(5);
            Defeat(net, a.Faction);
            Assert.AreEqual(FactionState.Eliminated, a.Players[a.Faction].State);

            bool lost = false;
            ClientGame d = net.Join("Dee", "token-dee-1", out _);
            d.EventArrived += e => lost |= e.Type == SimEventType.FactionEliminated && e.Faction == d.Faction;
            net.Run(5);
            Assert.AreEqual(a.Faction, d.Faction, "the only free id");
            Assert.AreEqual(RefuseReason.Defeated, a.Refused);
            CollectionAssert.Contains(net.Disconnected, annsLine);
            Assert.IsFalse(lost, "the defeat of the previous owner is not news for the new one");

            // The old connection ends later. That must not hand the faction to an AI
            net.Leave(annsLine);
            net.Run(5);
            Assert.IsTrue(net.Server.IsConnected(d.Faction));
            Assert.AreEqual("Dee", net.Server.NameOf(d.Faction));
            Assert.AreEqual(FactionController.Human, d.Players[d.Faction].Controller);
        }

        [Test]
        public void ADefeatedPlayerStartsOverInAnEndlessWorld()
        {
            var net = new Loopback(null, Endless(2));
            ClientGame a = net.Join("Ann", "token-ann-1", out int line);
            net.Join("Bob", "token-bob-1", out _);
            net.Run(5);
            Defeat(net, a.Faction);
            net.Leave(line);
            net.Run(5);
            ClientGame again = net.Join("Ann", "token-ann-1", out _);
            net.Run(5);
            Assert.AreEqual(RefuseReason.None, again.Refused);
            Assert.AreEqual(1, again.Bases.Count(v => v.IsOwnedBy(again.Faction)));
            Assert.Greater(UnitsOf(net.Server.World, again.Faction).Length, 0);
        }

        [Test]
        public void VisitorsDoNotFillAWorldForGood()
        {
            var net = new Loopback(null, Endless(2));
            ClientGame home = net.Join("Ann", "token-ann-1", out int annsLine);
            for (int i = 0; i < 2; i++)
            {
                net.Join("Visitor" + i, "token-visitor-" + i, out int line);
                net.Run(2);
                net.Leave(line);
            }
            net.Run(20 * 400);
            net.Leave(annsLine); // Played for more than five minutes: her place is safe
            Assert.AreEqual(RefuseReason.None, net.Join("Dee", "token-dee-1", out _).Refused);
            Assert.AreEqual(RefuseReason.None, net.Join("Eve", "token-eve-1", out _).Refused);
            net.Run(20 * 130);
            Assert.AreEqual(RefuseReason.ServerFull, net.Join("Fay", "token-fay-1", out _).Refused);
            ClientGame back = net.Join("Ann", "token-ann-1", out _);
            net.Run(5);
            Assert.AreEqual(home.Faction, back.Faction);
            Assert.AreEqual(1, back.Bases.Count(v => v.IsOwnedBy(back.Faction)));
        }

        [Test]
        public void SilentConnectionsAreClosed()
        {
            var net = new Loopback(new ServerGame.Settings { MaxConnections = 2 });
            int[] silent = Enumerable.Range(50, 10).ToArray();
            foreach (int line in silent) { net.Server.OnConnected(line); }
            Assert.AreEqual(RefuseReason.ServerFull, net.Join("Ann", "token-ann-1", out _).Refused);
            for (int i = 0; i < 11; i++) { net.Server.Refresh(1f); }
            CollectionAssert.IsSubsetOf(silent, net.Disconnected);
            Assert.AreEqual(RefuseReason.None, net.Join("Ann", "token-ann-1", out _).Refused);
        }

        [Test]
        public void AFullServerStillLetsItsPlayersBackIn()
        {
            var net = new Loopback(new ServerGame.Settings { MaxConnections = 2 }, Loopback.Config(3));
            net.Join("Ann", "token-ann-1", out _);
            net.Join("Bob", "token-bob-1", out _);
            net.Run(3);
            Assert.AreEqual(RefuseReason.ServerFull, net.Join("Cid", "token-cid-1", out _).Refused);
            // Her old line is dead, but the server has not noticed yet
            Assert.IsTrue(net.Join("Ann", "token-ann-1", out _).IsReady);
            Assert.AreEqual(2, net.Server.ConnectedPlayers);
        }

        [Test]
        public void TheOlderOfTwoWindowsLearnsWhyItWasClosed()
        {
            var net = new Loopback();
            ClientGame first = net.Join("Ann", "token-ann-1", out int line);
            net.Run(3);
            ClientGame second = net.Join("Ann", "token-ann-1", out _);
            net.Leave(line);
            net.Run(3);
            Assert.AreEqual(RefuseReason.Replaced, first.Refused);
            Assert.AreEqual(first.Faction, second.Faction);
            Assert.IsTrue(net.Server.IsConnected(second.Faction));
        }

        [Test]
        public void WhoComesBackAfterTheEndLearnsWhoWon()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out int line);
            ClientGame b = net.Join("Bob", "token-bob-1", out _);
            net.Run(5);
            Assert.IsNull(a.Ended);
            net.Server.World.RemoveFaction(b.Faction);
            net.Run(5);
            Assert.AreEqual(a.Faction, a.Ended.Value.Faction);
            net.Leave(line);
            ClientGame back = net.Join("Ann", "token-ann-1", out _);
            net.Run(2);
            Assert.AreEqual(a.Faction, back.Ended.Value.Faction);
        }

        [Test]
        public void SavedMatchContinuesWithItsPlayers()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            net.Run(50);
            byte[] save = net.Server.Save();
            ulong hash = net.Server.World.ComputeStateHash();
            Assert.IsTrue(ServerGame.TryLoad(save, Loopback.Config(), net.Send, null, null, out ServerGame loaded));
            loaded.World.SetController(a.Faction, FactionController.Human);
            Assert.AreEqual(hash, loaded.World.ComputeStateHash());
            net.Host(loaded);
            ClientGame back = net.Join("Ann", "token-ann-1", out _);
            net.Run(5);
            Assert.AreEqual(a.Faction, back.Faction);
            for (int cut = 0; cut < save.Length; cut += 97)
            {
                Assert.IsFalse(ServerGame.TryLoad(save.Take(cut).ToArray(), Loopback.Config(), net.Send, null, null, out _));
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void OnlyAMatchForOneIsContinuedWithAnotherToken(bool single)
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            net.Run(50);
            var settings = new ServerGame.Settings { SinglePlayer = single };
            Assert.IsTrue(ServerGame.TryLoad(net.Server.Save(), Loopback.Config(), net.Send, settings, null, out ServerGame loaded));
            net.Host(loaded);
            ClientGame back = net.Join("Ann B", "token-other-1", out _);
            net.Run(5);
            Assert.AreEqual(single, a.Faction == back.Faction);
        }

        [Test]
        public void ChatReachesTheRightPeopleAndIsLimited()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            ClientGame b = net.Join("Bob", "token-bob-1", out _);
            net.Run(2);
            var heard = new List<ChatMessage>();
            b.ChatArrived += heard.Add;
            a.SendChat(ChatChannel.All, "  hi\n<b>there</b>\u202e ");
            a.SendChat(ChatChannel.Team, "secret");
            a.SendChat(ChatChannel.Private, "psst", b.Faction);
            net.Deliver();
            net.Deliver();
            CollectionAssert.AreEqual(new[] { "hi <b>there</b>", "psst" }, heard.Select(m => m.Text));
            Assert.AreEqual(b.Faction, heard[1].To);
            for (int i = 0; i < 100; i++) { a.SendChat(ChatChannel.All, "spam"); }
            net.Deliver();
            net.Deliver();
            Assert.LessOrEqual(heard.Count, 8);
        }

        [Test]
        public void GarbageFromEitherSideNeverThrows()
        {
            var net = new Loopback();
            ClientGame a = net.Join("Ann", "token-ann-1", out int connection);
            net.Run(5);
            net.Server.OnConnected(99);
            var random = new Random(11);
            for (int i = 0; i < 30000; i++)
            {
                var data = new byte[random.Next(0, 200)];
                random.NextBytes(data);
                if (data.Length > 0) { data[0] = (byte)random.Next(0, 10); }
                Assert.DoesNotThrow(() => net.Server.Receive(i % 2 == 0 ? connection : 99, new ArraySegment<byte>(data)));
                Assert.DoesNotThrow(() => a.Receive(new ArraySegment<byte>(data)));
            }
            Assert.DoesNotThrow(() => net.Run(20));
        }

        [Test]
        public void SpectatorsSeeEverythingAndChangeNothing()
        {
            var net = new Loopback(new ServerGame.Settings { AllowSpectators = true });
            ClientGame watcher = net.Join("Watcher", "token-watch-1", out int connection, spectate: true);
            net.Run(20);
            Assert.IsTrue(watcher.IsSpectating);
            Assert.AreEqual(net.Server.World.UnitCount, watcher.Frames.Last().Units.Count);
            Assert.IsTrue(watcher.Bases.All(b => b.Info.IsVisible));

            EntityId[] foreign = UnitsOf(net.Server.World, 1);
            int home = watcher.Bases.First(b => b.Info.Owner == 1).Info.Index;
            watcher.SendCommand(Command.Train(home, UnitType.Scout));
            watcher.SendCommand(Command.Move(foreign, foreign.Length, new Vec2(0, 0)));
            net.Run(20);
            net.Server.World.TryGetBase(World.ServerView, home, out BaseInfo info);
            Assert.AreEqual(0, info.QueueLength);
            Assert.AreEqual(0, watcher.BadMessages);
            net.Leave(connection);
            net.Run(5);
            Assert.AreEqual(0, net.Server.ConnectedPlayers);
        }

        [Test]
        public void SpectatorsAreRefusedUnlessAllowed()
        {
            var net = new Loopback();
            ClientGame watcher = net.Join("Watcher", "token-watch-1", out _, spectate: true);
            Assert.IsFalse(watcher.IsReady);
            Assert.AreEqual(RefuseReason.NoSpectators, watcher.Refused);
        }

        [Test]
        public void ClansJoinLeaveAndSurviveSaving()
        {
            WorldConfig config = Loopback.Config(6);
            var net = new Loopback(new ServerGame.Settings { MaxClanSize = 2 }, config);
            ClientGame a = net.Join("Ann", "token-ann-1", out _), b = net.Join("Bob", "token-bob-1", out _), c = net.Join("Cid", "token-cid-1", out _);
            ClanResult refused = ClanResult.Done;
            c.ClanRefused += r => refused = r;

            a.SendClan(ClanAction.Create, 0, "Night Watch", "nw");
            net.Run(5);
            Assert.AreEqual("NW", a.MyClan.Tag);
            int clan = a.MyClan.Id;
            a.SendClan(ClanAction.SetOpen, 0);
            net.Run(5);
            c.SendClan(ClanAction.Create, 0, "night watch", "XX");
            net.Run(5);
            Assert.AreEqual(ClanResult.NameTaken, refused);

            // A closed clan: ask, see who asks (leader only), get accepted
            b.SendClan(ClanAction.Join, clan);
            net.Run(5);
            CollectionAssert.AreEqual(new[] { b.Faction }, a.Clans[clan].Requests);
            Assert.AreEqual(0, c.Clans[clan].Requests.Length);
            Assert.IsTrue(b.Clans[clan].AskedByMe);
            Assert.IsFalse(net.Server.World.AreAllied(a.Faction, b.Faction));
            a.SendClan(ClanAction.Invite, b.Faction);
            net.Run(5);
            Assert.IsTrue(net.Server.World.AreAllied(a.Faction, b.Faction));
            Assert.IsTrue(a.AreAllied(a.Faction, b.Faction));

            c.SendClan(ClanAction.Join, clan);
            net.Run(5);
            Assert.AreEqual(ClanResult.ClanFull, refused);
            c.SendClan(ClanAction.Kick, a.Faction);
            net.Run(5);
            Assert.AreEqual(ClanResult.NotInClan, refused);

            // Saved with name and leader
            Assert.IsTrue(ServerGame.TryLoad(net.Server.Save(), Loopback.Config(6), net.Send, null, null, out ServerGame loaded));
            var again = new Loopback(null, Loopback.Config(6));
            Assert.IsTrue(ServerGame.TryLoad(net.Server.Save(), Loopback.Config(6), again.Send, null, null, out loaded));
            again.Host(loaded);
            ClientGame back = again.Join("Ann", "token-ann-1", out _);
            again.Run(5);
            Assert.AreEqual("Night Watch", back.MyClan.Name);
            Assert.AreEqual(back.Faction, back.MyClan.Leader);
            Assert.AreEqual(2, back.MyClan.Members.Length);

            // The leader leaves: the other one takes over, and a new clan has to wait
            a.SendClan(ClanAction.Leave);
            net.Run(5);
            Assert.IsNull(a.MyClan);
            Assert.AreEqual(b.Faction, b.MyClan.Leader);
            Assert.IsFalse(net.Server.World.AreAllied(a.Faction, b.Faction));
            ClanResult early = ClanResult.Done;
            a.ClanRefused += r => early = r;
            a.SendClan(ClanAction.Create, 0, "Second Try", "ST");
            net.Run(5);
            Assert.AreEqual(ClanResult.TooSoon, early);
            Assert.AreEqual(0, a.BadMessages + b.BadMessages + c.BadMessages + net.Server.BadMessages);
        }

        private sealed class IdleBrain : IBrain
        {
            public string Name => "Idle";
            public void Think(World world, int faction) { }
        }

        private sealed class NamedBrain : IBrain
        {
            public NamedBrain(string name) { Name = name; }
            public string Name { get; }
            public void Think(World world, int faction) { }
        }

        private static int ClanMembers(ClientGame game) => game.Clans.Values.Sum(c => c.Members.Length);

        [Test]
        public void AiPlayersFormClansAmongThemselves()
        {
            var net = new Loopback(new ServerGame.Settings { SubstituteBrain = _ => new IdleBrain() }, Loopback.Config(8));
            for (int f = 1; f <= 6; f++) { net.Server.SetBrain(f, new NamedBrain("Pilot " + f)); }
            ClientGame a = net.Join("Ann", "token-ann-1", out _), b = net.Join("Bob", "token-bob-1", out int bob);
            var news = new List<string>();
            a.ChatArrived += m => news.Add(m.Text);
            // Bob is away with a computer looking after his bases. That is no reason to sign him up
            net.Leave(bob);
            net.Run(20 * 230);
            Assert.AreEqual(0, a.Clans.Count, "not in the first minutes");
            net.Run(20 * 1200);
            Assert.Greater(a.Clans.Count, 0);
            Assert.IsTrue(news.Any(n => n.Contains("founded the clan")));
            Assert.IsFalse(a.Clans.Values.Any(c => c.Members.Contains(a.Faction) || c.Members.Contains(b.Faction)));
            Assert.IsTrue(a.Clans.Values.All(c => c.Members.Length >= 2 && c.Members.Length <= a.MaxClanSize && !c.Open));
            int sides = 8 - ClanMembers(a) + a.Clans.Count;
            Assert.GreaterOrEqual(sides, 3);
        }

        [Test]
        public void NobodyFormsClansInSmallMatchesOrWhenTurnedOff()
        {
            foreach ((int players, bool allowed) in new[] { (4, true), (8, false) })
            {
                var net = new Loopback(new ServerGame.Settings { AiClans = allowed }, Loopback.Config(players));
                for (int f = 2; f <= players; f++) { net.Server.SetBrain(f, new NamedBrain("Pilot " + f)); }
                ClientGame a = net.Join("Ann", "token-ann-1", out _);
                net.Run(20 * 900);
                Assert.AreEqual(0, a.Clans.Count);
            }
        }

        [Test]
        public void AiPlayersAnswerInvitations()
        {
            var net = new Loopback(new ServerGame.Settings { MaxClanSize = 8 }, Loopback.Config(8));
            for (int f = 2; f <= 8; f++) { net.Server.SetBrain(f, new IdleBrain()); }
            ClientGame a = net.Join("Ann", "token-ann-1", out _);
            var news = new List<string>();
            a.ChatArrived += m => news.Add(m.Text);
            a.SendClan(ClanAction.Create, 0, "Open Hands", "OH");
            for (int f = 2; f <= 8; f++) { a.SendClan(ClanAction.Invite, f); }
            net.Run(20 * 13);
            int members = a.MyClan.Members.Length - 1, declined = news.Count(n => n.Contains("declined"));
            Assert.AreEqual(7, members + declined);
            Assert.Greater(members, 0);
            Assert.Greater(declined, 0);
        }
    }
}
