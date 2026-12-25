using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using NUnit.Framework;
using Rts.Session;
using Rts.Sim;

namespace Rts.Net.Tests
{
    public class HostTests
    {
        private static HostOptions Options(ushort port = 0) => new HostOptions
        {
            Port = port,
            HumanSlots = 2,
            World = new WorldConfig { Seed = 3, FactionCount = 4, MaxFactions = 8, MapHalfSize = 1200, MapSettings = new MapSettings { BaseCount = 16, AsteroidFields = 4 } }
        };

        private static ClientGame Play(ILink link, string name, string token)
        {
            var game = new ClientGame(link.Send);
            link.Connected += () => game.SendHello(name, token);
            link.Received += game.Receive;
            return game;
        }

        private static bool Wait(Func<bool> done, double seconds, params ILink[] links)
        {
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                foreach (ILink link in links) { link.Poll(); }
                if (done()) { return true; }
                Thread.Sleep(2);
            }
            return false;
        }

        [Test]
        public void ServersOnTheLocalNetworkAreFound()
        {
            HostOptions open = Options(17894), second = Options(17895), hidden = Options(17896);
            open.Name = "Ann's match\n";
            second.Name = new string('x', 300);
            using (var a = new ServerHost(open))
            using (new ServerHost(second))
            using (new ServerHost(hidden))
            using (var search = new ServerSearch())
            {
                bool Both() { search.Update(); return search.Found.Any(s => s.Port == 17894) && search.Found.Any(s => s.Port == 17895); }
                Assert.IsTrue(Wait(Both, 8));
                FoundServer found = search.Found.Single(s => s.Port == 17894);
                Assert.AreEqual("Ann's match", found.Name);
                Assert.AreEqual(16, found.Bases);
                Assert.IsTrue(found.Matches);
                Assert.AreEqual(40, search.Found.Single(s => s.Port == 17895).Name.Length);
                Assert.IsFalse(search.Found.Any(s => s.Port == 17896));
                using (ILink link = new NetworkLink(found.Address, found.Port))
                {
                    ClientGame game = Play(link, "Bob", "token-bob-2");
                    Assert.IsTrue(Wait(() => { search.Update(); return game.IsReady && search.Found.Any(s => s.Port == 17894 && s.Players == 1); }, 8, link));
                }
                a.Dispose();
                Assert.IsTrue(Wait(() => { search.Update(); return search.Found.All(s => s.Port != 17894); }, 10));
            }
        }

        [Test]
        public void BrokenAnswersAreIgnored()
        {
            byte[] good = Discovery.Answer(7, new FoundServer { Id = 1, Name = "Test", Port = 5, Slots = 4 });
            Assert.IsTrue(Discovery.TryReadAnswer(good, good.Length, 7, out _));
            Assert.IsFalse(Discovery.TryReadAnswer(good, good.Length, 8, out _));
            for (int length = 0; length < good.Length; length++) { Assert.IsFalse(Discovery.TryReadAnswer(good.Take(length).ToArray(), length, 7, out _)); }
            for (int length = 0; length < 200; length++) { if (length != Discovery.QuestionSize) { Assert.IsFalse(Discovery.IsQuestion(new byte[length], length, out _)); } }
            Assert.Less(good.Length, Discovery.QuestionSize);
        }

        [Test]
        public void LocalAndNetworkPlayersShareAMatch()
        {
            const ushort port = 17893;
            using (var host = new ServerHost(Options(port)))
            using (ILink local = host.ConnectLocally())
            using (ILink remote = new NetworkLink("127.0.0.1", port))
            {
                ClientGame a = Play(local, "Ann", "token-ann-1"), b = Play(remote, "Bob", "token-bob-1");
                Assert.IsTrue(Wait(() => a.Frames.Count > 3 && b.Frames.Count > 3 && a.Players.Count == 4 && b.Economy.Metal > 0, 8, local, remote));
                Assert.AreNotEqual(a.Faction, b.Faction);
                string heard = null;
                a.ChatArrived += m => { if (m.From == b.Faction) { heard = m.Text; } };
                b.SendChat(ChatChannel.All, "hello");
                BaseView home = b.Bases.Single(v => v.IsOwnedBy(b.Faction));
                b.SendCommand(Command.Train(home.Info.Index, UnitType.Scout));
                Assert.IsTrue(Wait(() => heard == "hello" && home.Info.QueueLength == 1, 5, local, remote));
                Assert.IsNull(host.Failure);
                Assert.AreEqual(0, a.BadMessages + b.BadMessages);
            }
        }

        [Test]
        public void RefusedPlayersLearnWhyOverTheNetwork()
        {
            const ushort port = 17896;
            using (var host = new ServerHost(Options(port)))
            using (ILink local = host.ConnectLocally())
            {
                ClientGame a = Play(local, "Ann", "token-ann-1");
                Assert.IsTrue(Wait(() => a.Frames.Count > 1, 5, local));
                for (int i = 0; i < 5; i++)
                {
                    using (ILink remote = new NetworkLink("127.0.0.1", port))
                    {
                        ClientGame b = Play(remote, "Ann", "another-token");
                        bool ended = false;
                        remote.Disconnected += () => ended = true;
                        Assert.IsTrue(Wait(() => ended, 5, local, remote), "the server hangs up");
                        Assert.AreEqual(RefuseReason.NameTaken, b.Refused);
                    }
                }
            }
        }

        [Test]
        public void OneAddressCannotFillTheServer()
        {
            // Loopback has no limit, so this goes through the address this computer has in its network
            IPAddress own = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up)
                .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address)
                .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a) && !a.ToString().StartsWith("169.254"));
            if (own == null) { Assert.Ignore("this computer has no network"); }
            const ushort port = 17897;
            HostOptions options = Options(port);
            options.HumanSlots = 24;
            options.World.MaxFactions = 32;
            options.World.MapSettings.BaseCount = 40;
            options.World.MapHalfSize = MapGenerator.HalfSizeFor(40);
            using (var host = new ServerHost(options))
            {
                ILink[] links = Enumerable.Range(0, 19).Select(i => (ILink)new NetworkLink(own.ToString(), port)).ToArray();
                int gone = 0;
                ClientGame[] games = links.Select((link, i) => { link.Disconnected += () => gone++; return Play(link, "P" + i, "token-number-" + i); }).ToArray();
                Assert.IsTrue(Wait(() => games.Count(g => g.IsReady) == 16 && gone == 3, 12, links), $"{games.Count(g => g.IsReady)} in, {gone} refused");
                using (ILink here = new NetworkLink("127.0.0.1", port))
                {
                    ClientGame game = Play(here, "Host", "token-of-the-host");
                    Assert.IsTrue(Wait(() => game.IsReady, 5, links.Append(here).ToArray()), "the computer of the server itself always gets in");
                }
                foreach (ILink link in links) { link.Dispose(); }
            }
        }

        [Test]
        public void AHouseholdSharesTheLimit()
        {
            IPAddress Home(string text) => ServerHost.HouseholdOf(IPAddress.Parse(text));
            Assert.AreEqual(Home("2001:db8:1:2:aaaa::1"), Home("2001:db8:1:2:bbbb::9"));
            Assert.AreNotEqual(Home("2001:db8:1:2::1"), Home("2001:db8:1:3::1"));
            Assert.AreEqual(IPAddress.Parse("203.0.113.7"), Home("::ffff:203.0.113.7"));
            Assert.AreNotEqual(Home("203.0.113.7"), Home("203.0.113.8"));
        }

        [Test]
        public void AWrongAddressIsReported()
        {
            using (ILink link = new NetworkLink("no-such-host.invalid", 17894))
            {
                bool ended = false;
                link.Disconnected += () => ended = true;
                Assert.IsTrue(Wait(() => ended, 5, link));
                Assert.AreEqual("This address was not found.", link.Error);
            }
        }

        [Test]
        public void AFloodOfJunkDoesNotHoldUpTheMatch()
        {
            const ushort port = 17897;
            using (var host = new ServerHost(Options(port)))
            using (ILink local = host.ConnectLocally())
            using (var socket = new System.Net.Sockets.UdpClient())
            {
                ClientGame a = Play(local, "Ann", "token-ann-1");
                Assert.IsTrue(Wait(() => a.Frames.Count > 1, 5, local));
                int before = host.Current.Tick;
                var random = new Random(3);
                var clock = Stopwatch.StartNew();
                int sent = 0;
                while (clock.Elapsed.TotalSeconds < 3)
                {
                    var junk = new byte[random.Next(6, 60)];
                    random.NextBytes(junk);
                    junk[0] = 1;
                    socket.Send(junk, junk.Length, "127.0.0.1", port);
                    if (++sent % 50 == 0) { local.Poll(); Thread.Sleep(1); }
                }
                Assert.Greater(sent, 3000);
                Assert.Greater(host.Current.Tick - before, 30, "20 ticks a second for 3 seconds, reported once a second");
                using (ILink remote = new NetworkLink("127.0.0.1", port))
                {
                    ClientGame b = Play(remote, "Bob", "token-bob-1");
                    Assert.IsTrue(Wait(() => b.Frames.Count > 1, 5, local, remote));
                }
            }
        }

        [Test]
        public void UnreachableServerIsReported()
        {
            using (ILink link = new NetworkLink("127.0.0.1", 17894))
            {
                bool ended = false;
                link.Disconnected += () => ended = true;
                Assert.IsTrue(Wait(() => ended, 20, link));
                Assert.IsNotNull(link.Error);
            }
        }

        [Test]
        public void SavesOnExitAndContinues()
        {
            string path = Path.Combine(Path.GetTempPath(), "rts-test-" + Guid.NewGuid().ToString("N") + ".save");
            try
            {
                HostOptions options = Options();
                options.SavePath = path;
                int faction, tick;
                using (var host = new ServerHost(options))
                using (ILink link = host.ConnectLocally())
                {
                    ClientGame a = Play(link, "Ann", "token-ann-1");
                    Assert.IsTrue(Wait(() => a.Frames.Count > 5, 5, link));
                    faction = a.Faction;
                    tick = (int)a.Frames.Last().Tick;
                }
                HostOptions again = Options();
                using (var host = new ServerHost(again, File.ReadAllBytes(path)))
                using (ILink link = host.ConnectLocally())
                {
                    ClientGame a = Play(link, "Ann", "token-ann-1");
                    Assert.IsTrue(Wait(() => a.Frames.Count > 2, 5, link));
                    Assert.AreEqual(faction, a.Faction);
                    Assert.Greater((int)a.Frames.Last().Tick, tick);
                }
            }
            finally { File.Delete(path); File.Delete(path + ".old"); }
        }
    }
}
