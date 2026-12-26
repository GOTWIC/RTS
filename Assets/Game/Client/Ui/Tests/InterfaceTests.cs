using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rts.Session;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client.Ui.Tests
{
    public sealed class TextTests
    {
        private readonly TextBuffer text = new TextBuffer();

        [TestCase(0, "0")]
        [TestCase(999, "999")]
        [TestCase(1000, "1,000")]
        [TestCase(1234567, "1,234,567")]
        [TestCase(-4321, "-4,321")]
        public void NumbersAreGrouped(long value, string expected) => Assert.AreEqual(expected, text.Clear().Add(value).ToString());

        [TestCase(0, "0:00")]
        [TestCase(59, "0:59")]
        [TestCase(605, "10:05")]
        [TestCase(3661, "1:01:01")]
        public void ClockShowsHoursOnlyWhenNeeded(int seconds, string expected) => Assert.AreEqual(expected, text.Clear().AddClock(seconds).ToString());

        [TestCase(2f, 2, "2")]
        [TestCase(2.5f, 2, "2.5")]
        [TestCase(0.25f, 2, "0.25")]
        public void ShortNumbersDropZeros(float value, int decimals, string expected) => Assert.AreEqual(expected, text.Clear().AddShort(value, decimals).ToString());

        [Test]
        public void LongTextIsKept()
        {
            string longer = new string('x', 5000);
            Assert.AreEqual(longer, text.Clear().Add(longer).ToString());
        }

        [Test]
        public void EveryRefusalIsExplained()
        {
            var seen = new HashSet<string>();
            foreach (ClanResult result in Enum.GetValues(typeof(ClanResult)))
            {
                string words = Words.Refusal(result);
                if (result == ClanResult.Done) { Assert.IsNull(words); continue; }
                Assert.AreNotEqual("That didn't work.", words, result.ToString());
                Assert.IsTrue(seen.Add(words), result.ToString());
            }
        }

        [TestCase("Northwind", "NW", true)]
        [TestCase("  Northwind  ", " NW ", true)]
        [TestCase("No", "NW", false)]
        [TestCase("Northwind", "N", false)]
        [TestCase("Northwind", "NORTH", false)]
        [TestCase("Northwind", "N!", false)]
        [TestCase("A name that is much too long", "NW", false)]
        [TestCase(null, null, false)]
        public void ClanNamesAreChecked(string name, string tag, bool good) => Assert.AreEqual(good, ClanNews.WhyNotName(name, tag) == null);

        [TestCase("play.example.org", "7777", "play.example.org", 7777)]
        [TestCase(" 192.168.0.10:7001 ", "7777", "192.168.0.10", 7001)]
        [TestCase("::1", "7777", "::1", 7777)]
        [TestCase("[fe80::1]:900", "", "fe80::1", 900)]
        public void AddressesAreRead(string address, string port, string host, int number)
        {
            Assert.IsTrue(MainMenu.TryParseAddress(address, port, out string h, out ushort p, out string why), why);
            Assert.AreEqual(host, h);
            Assert.AreEqual(number, p);
        }

        [TestCase("", "7777")]
        [TestCase("a b", "7777")]
        [TestCase("host", "0")]
        [TestCase("host", "70000")]
        [TestCase("host", "")]
        [TestCase("http://host", "80")]
        public void BadAddressesAreExplained(string address, string port)
        {
            Assert.IsFalse(MainMenu.TryParseAddress(address, port, out _, out _, out string why));
            Assert.IsNotEmpty(why);
        }
    }

    public sealed class SmoothShareTests
    {
        [Test]
        public void StepsOfTheServerBecomeOneMovement()
        {
            var share = new SmoothShare();
            const float Frame = 1f / 60f, Speed = 1f / 12f;
            float last = 0f, told = 0f;
            for (int frame = 0; frame < 600; frame++)
            {
                float real = frame * Frame * Speed;
                // Five times a second, as for bases
                if (frame % 12 == 0) { told = real; }
                float shown = share.Step(1, told, Frame);
                if (frame > 60)
                {
                    float moved = shown - last;
                    Assert.That(moved, Is.InRange(Frame * Speed * 0.6f, Frame * Speed * 1.5f), "it stops or jumps");
                    Assert.AreEqual(real, shown, 0.02f);
                }
                last = shown;
            }
        }

        [Test]
        public void ItStopsWithTheServerAndStartsAfreshForSomethingElse()
        {
            var share = new SmoothShare();
            for (int frame = 0; frame < 120; frame++) { share.Step(1, frame / 12 * 0.05f, 1f / 60f); }
            for (int frame = 0; frame < 120; frame++) { share.Step(1, 0.45f, 1f / 60f); }
            Assert.AreEqual(0.45f, share.Shown, 0.001f);
            Assert.AreEqual(0.1f, share.Step(2, 0.1f, 1f / 60f));
            Assert.AreEqual(0f, share.Step(2, 0f, 1f / 60f));
        }
    }

    public sealed class SelectionTests
    {
        [Test]
        public void ANewShipJoinsTheControlGroupsAndTheSelectedGroupOfAnother()
        {
            var selection = new Selection();
            selection.Set(new uint[] { 1, 2, 3 });
            selection.StoreGroup(4);
            selection.Set(new uint[] { 8, 9 });
            selection.StoreGroup(5);
            selection.Join(20, 2);
            Assert.AreEqual(4, selection.GroupSize(4));
            Assert.AreEqual(2, selection.GroupSize(5));
            CollectionAssert.AreEqual(new uint[] { 8, 9 }, selection.Units);
            selection.Join(21, 9);
            selection.Join(21, 9);
            CollectionAssert.AreEqual(new uint[] { 8, 9, 21 }, selection.Units);
            // One ship that is looked at stays the only one
            selection.Set(new uint[] { 9 });
            selection.Join(22, 9);
            Assert.AreEqual(1, selection.Units.Count);
            Assert.AreEqual(4, selection.GroupSize(5));
        }
    }

    public sealed class AlertQueueTests
    {
        private AlertQueue queue;

        [SetUp]
        public void SetUp() => queue = new AlertQueue();

        [Test]
        public void RepeatsJoinTheFirst()
        {
            Assert.IsTrue(queue.Add(AlertKind.UnitReady, 1, "Fighter ready", 0f));
            Assert.IsFalse(queue.Add(AlertKind.UnitReady, 1, "Fighter ready", 3f));
            Assert.AreEqual(1, queue.Alerts.Count);
            Assert.AreEqual(2, queue.Alerts[0].Count);
        }

        [Test]
        public void OtherSubjectsStaySeparate()
        {
            queue.Add(AlertKind.BaseAttacked, 1, "a", 0f);
            queue.Add(AlertKind.BaseAttacked, 2, "b", 0f);
            queue.Add(AlertKind.BaseLost, 1, "c", 0f);
            Assert.AreEqual(3, queue.Alerts.Count);
            Assert.AreEqual("c", queue.Alerts[0].Title);
        }

        [Test]
        public void HitsDoNotRedrawTheList()
        {
            queue.Add(AlertKind.BaseAttacked, 1, "a", 0f);
            int version = queue.Version;
            for (int i = 0; i < 100; i++) { queue.Add(AlertKind.BaseAttacked, 1, "a", i * 0.1f); }
            Assert.AreEqual(version, queue.Version);
        }

        [Test]
        public void AlertsLeaveAfterTheLastRepeat()
        {
            queue.Add(AlertKind.BaseAttacked, 1, "a", 0f);
            queue.Add(AlertKind.BaseAttacked, 1, "a", 10f);
            queue.Expire(10f + AlertQueue.Lifetime(AlertKind.BaseAttacked) - 0.1f);
            Assert.AreEqual(1, queue.Alerts.Count);
            queue.Expire(10f + AlertQueue.Lifetime(AlertKind.BaseAttacked) + 0.1f);
            Assert.AreEqual(0, queue.Alerts.Count);
        }

        [Test]
        public void UrgentAlertsOutliveOthersInAFullStack()
        {
            queue.Add(AlertKind.BaseLost, 1, "lost", 0f);
            queue.Add(AlertKind.UnitReady, 1, "ready", 0f);
            for (int i = 0; i < AlertQueue.Capacity - 1; i++) { queue.Add(AlertKind.BaseAttacked, i, "attack", 1f); }
            Assert.AreEqual(AlertQueue.Capacity, queue.Alerts.Count);
            Assert.AreEqual("lost", queue.Alerts[AlertQueue.Capacity - 1].Title);
        }

        [Test]
        public void LatestPlaceSurvivesDismissal()
        {
            queue.Add(AlertKind.BaseAttacked, 1, "a", 0f, new Vector3(5f, 0f, 7f));
            queue.Add(AlertKind.PlayerOut, 3, "out", 1f);
            queue.Dismiss(queue.Alerts[1].Id);
            Assert.AreEqual(new Vector3(5f, 0f, 7f), queue.Latest.Place);
        }
    }

    public sealed class LayoutTests
    {
        private static readonly Rect Map = new Rect(10f, 20f, 200f, 200f);

        [Test]
        public void MapCornersFit()
        {
            Assert.AreEqual(new Vector2(10f, 20f), MapSpace.ToMap(-1000f, 1000f, 1000f, Map));
            Assert.AreEqual(new Vector2(210f, 220f), MapSpace.ToMap(1000f, -1000f, 1000f, Map));
            Assert.AreEqual(new Vector2(110f, 120f), MapSpace.ToMap(0f, 0f, 1000f, Map));
        }

        [Test]
        public void MapPointsComeBack()
        {
            var world = new Vector3(-345f, 0f, 678f);
            Vector3 back = MapSpace.ToWorld(MapSpace.ToMap(world.x, world.z, 1000f, Map), 1000f, Map);
            Assert.Less((back - world).magnitude, 0.01f);
        }

        [Test]
        public void PointsOutsideStayOnTheMap() => Assert.AreEqual(new Vector3(-1000f, 0f, -1000f), MapSpace.ToWorld(new Vector2(-50f, 900f), 1000f, Map));

        [Test]
        public void LinesAreCutAtTheEdge()
        {
            Vector2 a = new Vector2(-90f, 120f), b = new Vector2(310f, 120f);
            Assert.IsTrue(MapSpace.Clip(ref a, ref b, Map));
            Assert.AreEqual(10f, a.x, 0.01f);
            Assert.AreEqual(210f, b.x, 0.01f);
            Vector2 c = new Vector2(0f, 0f), d = new Vector2(300f, 0f);
            Assert.IsFalse(MapSpace.Clip(ref c, ref d, Map));
        }

        [Test]
        public void EveryScreenHasRoom([Values(1280, 1366, 1920, 2560, 3440, 3840, 1024)] int width, [Values(720, 768, 1080, 1440, 2160)] int height, [Values(0.8f, 1f, 1.3f)] float user)
        {
            Vector2 size = UiScale.LayoutSize(width, height, user);
            Assert.GreaterOrEqual(size.x, UiScale.MinWidth - 0.5f);
            Assert.GreaterOrEqual(size.y, UiScale.MinHeight - 0.5f);
            Assert.AreEqual((float)width / height, size.x / size.y, 0.01f);
        }

        [Test]
        public void FullHdIsOneToOne() => Assert.AreEqual(new Vector2(1920f, 1080f), UiScale.LayoutSize(1920f, 1080f, 1f));
    }
}
