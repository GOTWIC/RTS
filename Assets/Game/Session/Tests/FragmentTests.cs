using System;
using System.Collections.Generic;
using NUnit.Framework;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session.Tests
{
    public class FragmentTests
    {
        private static List<byte[]> Split(uint sequence, byte[] data)
        {
            var packets = new List<byte[]>();
            Fragments.Send(sequence, new ArraySegment<byte>(data), new byte[ProtocolInfo.MaxPacket], p => packets.Add(p.ToArray()));
            return packets;
        }

        private static byte[] Data(int size, int seed)
        {
            var data = new byte[size];
            new Random(seed).NextBytes(data);
            return data;
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(Fragments.PartSize)]
        [TestCase(Fragments.PartSize + 1)]
        [TestCase(Fragments.PartSize * Fragments.MaxParts)]
        public void SplitsAndRestoresInAnyOrder(int size)
        {
            byte[] data = Data(size, 1);
            List<byte[]> packets = Split(7, data);
            packets.Reverse();
            var assembler = new FragmentAssembler();
            for (int i = 0; i < packets.Count; i++)
            {
                Assert.LessOrEqual(packets[i].Length, ProtocolInfo.MaxPacket);
                bool done = assembler.TryAdd(new ArraySegment<byte>(packets[i]), out ArraySegment<byte> result);
                Assert.AreEqual(i == packets.Count - 1, done);
                if (done) { CollectionAssert.AreEqual(data, result.ToArray()); }
            }
        }

        [Test]
        public void TheLargestSnapshotCanBeSent()
        {
            var random = new Random(5);
            var visible = new List<EntityState>();
            for (int i = 0; i < SnapshotFormat.MaxEntities; i++)
            {
                visible.Add(new EntityState
                {
                    Id = (uint)(i * 7 + 1) | (uint)random.Next(1, 16000) << 16, Kind = (byte)random.Next(20), Owner = (ushort)random.Next(1, 200),
                    X = (ushort)random.Next(65536), Z = (ushort)random.Next(65536), Heading = (byte)random.Next(256)
                });
            }
            ArraySegment<byte> data = new SnapshotEncoder().Encode(1, visible);
            Assert.LessOrEqual(data.Count, Fragments.MaxParts * Fragments.PartSize);
        }

        [Test]
        public void AWholeFleetFitsInOneOrder()
        {
            int most = new WorldConfig().MaxUnitsPerCommand;
            Assert.GreaterOrEqual(most, GameData.CreateDefault().MaxPopulation);
            var ids = new EntityId[most];
            for (int i = 0; i < most; i++) { ids[i] = new EntityId(1u << 30 | 1u << 16 | (uint)i); }
            var writer = new BitWriter();
            Wire.WriteCommand(writer, Command.Move(ids, most, new Vec2(5f, 6f)));
            ArraySegment<byte> data = writer.Finish();
            Assert.Less(data.Count, 16 * 1024);
            var reader = new BitReader(data);
            Assert.IsTrue(Wire.TryReadCommand(ref reader, most, out Command read));
            Assert.AreEqual(most, read.UnitCount);
        }

        [Test]
        public void NewerSnapshotReplacesAnIncompleteOne()
        {
            List<byte[]> old = Split(1, Data(3000, 1));
            byte[] data = Data(2500, 2);
            var assembler = new FragmentAssembler();
            Assert.IsFalse(assembler.TryAdd(new ArraySegment<byte>(old[0]), out _));
            bool done = false;
            foreach (byte[] packet in Split(2, data))
            {
                done = assembler.TryAdd(new ArraySegment<byte>(packet), out ArraySegment<byte> result);
                if (done) { CollectionAssert.AreEqual(data, result.ToArray()); }
                Assert.IsFalse(assembler.TryAdd(new ArraySegment<byte>(old[1]), out _));
                Assert.IsFalse(assembler.TryAdd(new ArraySegment<byte>(packet), out _), "duplicates complete nothing");
            }
            Assert.IsTrue(done);
        }

        [Test]
        public void GarbageNeverThrows()
        {
            var random = new Random(3);
            var assembler = new FragmentAssembler();
            for (int i = 0; i < 20000; i++)
            {
                var data = new byte[random.Next(0, 1300)];
                random.NextBytes(data);
                Assert.DoesNotThrow(() => assembler.TryAdd(new ArraySegment<byte>(data), out _));
            }
        }
    }
}
