using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Rts.Protocol.Tests
{
    public class ProtocolTests
    {
        private static ArraySegment<byte> Copy(ArraySegment<byte> data) => new ArraySegment<byte>(data.ToArray());

        private static EntityState RandomState(Random random, uint id) => new EntityState
        {
            Id = id, Kind = (byte)random.Next(12), Owner = (ushort)random.Next(120), X = (ushort)random.Next(65536),
            Z = (ushort)random.Next(65536), Heading = (byte)random.Next(256), Hp = (byte)random.Next(1, 256), Flags = (byte)random.Next(256), Extra = (byte)(random.Next(4) == 0 ? random.Next(256) : 0)
        };

        // Moves, damages, adds and removes entities like a battle does
        private static void Evolve(Random random, List<EntityState> world, ref uint nextId)
        {
            for (int i = world.Count - 1; i >= 0; i--)
            {
                if (random.Next(100) < 3) { world.RemoveAt(i); continue; }
                EntityState s = world[i];
                if (random.Next(100) < 70)
                {
                    s.X = (ushort)(s.X + random.Next(-40, 41));
                    s.Z = (ushort)(s.Z + random.Next(-40, 41));
                    s.Heading = (byte)(s.Heading + random.Next(-9, 10));
                }
                if (random.Next(100) < 10) { s.Hp = (byte)random.Next(1, 256); }
                if (random.Next(100) < 2) { s.Owner = (ushort)random.Next(65536); }
                if (random.Next(100) < 2) { s.Flags = (byte)random.Next(256); s.Extra = (byte)random.Next(256); s.Kind = (byte)random.Next(256); }
                world[i] = s;
            }
            for (int i = random.Next(6); i > 0; i--) { world.Insert(random.Next(world.Count + 1), RandomState(random, nextId)); nextId += (uint)random.Next(1, 500); }
        }

        private static void AssertSame(List<EntityState> expected, IReadOnlyList<EntityState> actual)
        {
            CollectionAssert.AreEqual(expected.OrderBy(e => e.Id).ToList(), actual.ToList());
        }

        [Test]
        public void BitsRoundTrip()
        {
            var random = new Random(1);
            var values = new List<(uint value, int bits)>();
            var writer = new BitWriter(16);
            for (int i = 0; i < 5000; i++)
            {
                int bits = random.Next(1, 33);
                uint value = (uint)random.Next() ^ ((uint)random.Next() << 8);
                if (bits < 32) { value &= (1u << bits) - 1; }
                values.Add((value, bits));
                writer.Write(value, bits);
            }
            var reader = new BitReader(Copy(writer.Finish()));
            foreach ((uint value, int bits) in values) { Assert.AreEqual(value, reader.Read(bits)); }
            Assert.IsFalse(reader.Failed);
        }

        [Test]
        public void VariableLengthNumbersRoundTrip()
        {
            int[] signed = { 0, 1, -1, 7, -8, 127, -128, 32767, -32768, int.MaxValue, int.MinValue };
            uint[] unsigned = { 0, 15, 16, 255, 256, 65535, 65536, uint.MaxValue };
            var writer = new BitWriter();
            foreach (int v in signed) { writer.WriteSignedVar(v); }
            foreach (uint v in unsigned) { writer.WriteVar(v); }
            var reader = new BitReader(Copy(writer.Finish()));
            foreach (int v in signed) { Assert.AreEqual(v, reader.ReadSignedVar()); }
            foreach (uint v in unsigned) { Assert.AreEqual(v, reader.ReadVar()); }
        }

        [Test]
        public void ReadingPastTheEndFailsWithoutThrowing()
        {
            var reader = new BitReader(new ArraySegment<byte>(new byte[2]));
            reader.Read(16);
            Assert.IsFalse(reader.Failed);
            Assert.AreEqual(0, reader.Read(1));
            Assert.IsTrue(reader.Failed);
        }

        [Test]
        public void QuantizedValuesStayClose()
        {
            var quantizer = new Quantizer(2400);
            for (float v = -2400; v <= 2400; v += 13.37f) { Assert.AreEqual(v, quantizer.Position(quantizer.Position(v)), 0.04f); }
            for (float a = -7; a < 7; a += 0.1f)
            {
                double difference = Math.IEEERemainder(a - Quantizer.Angle(Quantizer.Angle(a)), 2 * Math.PI);
                Assert.AreEqual(0, difference, 0.013);
            }
            Assert.AreEqual(1, Quantizer.Fraction(0.0001f), "alive units never show zero health");
            Assert.AreEqual(0, Quantizer.Fraction(0f));
            Assert.AreEqual(0, quantizer.Position(float.NaN));
            Assert.AreEqual(65535, quantizer.Position(1e9f));
        }

        [Test]
        public void ReliableConnectionReproducesEverySnapshot()
        {
            var random = new Random(2);
            var world = new List<EntityState>();
            uint nextId = 1;
            var encoder = new SnapshotEncoder();
            var decoder = new SnapshotDecoder();
            for (uint tick = 1; tick < 400; tick++)
            {
                Evolve(random, world, ref nextId);
                Assert.IsTrue(decoder.TryDecode(Copy(encoder.Encode(tick, world))));
                AssertSame(world, decoder.Entities);
                encoder.Acknowledge(decoder.Tick);
            }
        }

        // Every accepted snapshot has to be exact, whatever the network does to the packets
        [TestCase(0.1)]
        [TestCase(0.5)]
        [TestCase(0.95)]
        public void LossDelayAndReorderingNeverCorruptState(double loss)
        {
            var random = new Random(3);
            var world = new List<EntityState>();
            uint nextId = 1;
            var encoder = new SnapshotEncoder();
            var decoder = new SnapshotDecoder();
            var truth = new Dictionary<uint, List<EntityState>>();
            var packets = new List<(uint at, ArraySegment<byte> data)>();
            var acks = new List<(uint at, uint tick)>();
            int accepted = 0;

            for (uint tick = 1; tick < 3000; tick++)
            {
                Evolve(random, world, ref nextId);
                truth[tick] = new List<EntityState>(world);
                ArraySegment<byte> data = Copy(encoder.Encode(tick, world));
                if (random.NextDouble() >= loss) { packets.Add((tick + (uint)random.Next(6), data)); }

                foreach (var packet in packets.Where(p => p.at <= tick).ToList())
                {
                    packets.Remove(packet);
                    if (!decoder.TryDecode(packet.data)) { continue; }
                    accepted++;
                    AssertSame(truth[decoder.Tick], decoder.Entities);
                    if (random.NextDouble() >= loss) { acks.Add((tick + (uint)random.Next(6), decoder.Tick)); }
                }
                foreach (var ack in acks.Where(a => a.at <= tick).ToList()) { acks.Remove(ack); encoder.Acknowledge(ack.tick); }
            }
            Assert.Greater(accepted, (int)(3000 * (1 - loss) * 0.3), "the client keeps receiving updates");
        }

        [Test]
        public void GarbageIsRejectedOrHarmless()
        {
            var random = new Random(4);
            var world = Enumerable.Range(1, 60).Select(i => RandomState(random, (uint)i)).ToList();
            for (int round = 0; round < 4000; round++)
            {
                var encoder = new SnapshotEncoder();
                var decoder = new SnapshotDecoder();
                Assert.IsTrue(decoder.TryDecode(Copy(encoder.Encode(1, world))));
                encoder.Acknowledge(1);
                byte[] data = encoder.Encode(2, world).ToArray();
                if (round % 3 == 0) { data = new byte[random.Next(200)]; random.NextBytes(data); }
                else if (round % 3 == 1) { Array.Resize(ref data, random.Next(data.Length)); }
                else { for (int i = 0; i < 4; i++) { data[random.Next(data.Length)] ^= (byte)(1 << random.Next(8)); } }

                Assert.DoesNotThrow(() => decoder.TryDecode(new ArraySegment<byte>(data)));
                for (int i = 1; i < decoder.Entities.Count; i++) { Assert.LessOrEqual(decoder.Entities[i - 1].Id, decoder.Entities[i].Id); }
            }
        }

        [Test]
        public void MadeUpAcknowledgementsAreIgnored()
        {
            var random = new Random(5);
            var world = Enumerable.Range(1, 20).Select(i => RandomState(random, (uint)i)).ToList();
            var encoder = new SnapshotEncoder();
            var decoder = new SnapshotDecoder();
            encoder.Acknowledge(77);
            encoder.Acknowledge(uint.MaxValue);
            Assert.IsTrue(decoder.TryDecode(Copy(encoder.Encode(1, world))));
            encoder.Acknowledge(500);
            Assert.IsTrue(decoder.TryDecode(Copy(encoder.Encode(2, world))));
            AssertSame(world, decoder.Entities);
        }

        [Test]
        public void MovingArmyIsCheap()
        {
            var random = new Random(6);
            var world = Enumerable.Range(1, 400).Select(i => RandomState(random, (uint)i)).ToList();
            var encoder = new SnapshotEncoder();
            int full = encoder.Encode(1, world).Count;
            encoder.Acknowledge(1);
            int idle = encoder.Encode(2, world).Count;
            for (int i = 0; i < world.Count; i++)
            {
                EntityState s = world[i];
                s.X += 27; s.Z += 14; s.Heading += 2; // about 2 units of travel
                world[i] = s;
            }
            int moving = encoder.Encode(3, world).Count;
            TestContext.WriteLine($"400 units: full {full} bytes, idle {idle}, all moving {moving} ({moving * 8f / 400:0.0} bits each)");
            Assert.Less(idle, 70);
            Assert.Less(moving, 1900);
        }
    }
}
