using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
            World = new WorldConfig { Seed = 3, FactionCount = 4, MaxFactions = 8, MapHalfSize = 900, MapSettings = new MapSettings { BaseCount = 16, AsteroidFields = 4 } }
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
