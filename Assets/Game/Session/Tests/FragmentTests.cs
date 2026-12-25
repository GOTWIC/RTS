using System;
using System.Collections.Generic;
using NUnit.Framework;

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
