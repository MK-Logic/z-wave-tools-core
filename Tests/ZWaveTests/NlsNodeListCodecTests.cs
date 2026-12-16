// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZWave.Devices;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsNodeListCodecTests
    {
        const int Unlimited = 200;

        static List<NlsNodeEntry> Nodes(params (ushort id, byte state, byte keys)[] nodes)
        {
            return nodes.Select(n => new NlsNodeEntry { NodeId = n.id, NlsState = n.state, GrantedKeys = n.keys }).ToList();
        }

        [Test]
        public void BuildGet_Puts4MsbIntoFirstByte_ReservedZero()
        {
            CollectionAssert.AreEqual(new byte[] { 0x9F, 0x0F, 0x01, 0x23 }, NlsNodeListCodec.BuildGet(0x0123));
            CollectionAssert.AreEqual(new byte[] { 0x9F, 0x0F, 0x00, 0x05 }, NlsNodeListCodec.BuildGet(5));
            CollectionAssert.AreEqual(new byte[] { 0x9F, 0x0F, 0x0F, 0xA0 }, NlsNodeListCodec.BuildGet(0x0FA0));
        }

        [Test]
        public void BuildReport_EmptyList_HasNoEntries_AndNextZero()
        {
            CollectionAssert.AreEqual(new byte[] { 0x9F, 0x10, 0x00, 0x00, 0x00 },
                NlsNodeListCodec.BuildReport(Nodes(), 0, Unlimited));
        }

        [Test]
        public void BuildReport_ExistingStartNode_IsFirst_EvenWithNlsOff_ThenOnlyNlsNodes()
        {
            var nodes = Nodes((1, 1, 0x84), (2, 0, 0x01), (3, 0, 0x01), (4, 1, 0x02));

            var report = NlsNodeListCodec.ParseReport(NlsNodeListCodec.BuildReport(nodes, 2, Unlimited));

            CollectionAssert.AreEqual(new ushort[] { 2, 4 }, report.Entries.Select(e => e.NodeId).ToArray());
            Assert.AreEqual(0, report.Entries[0].NlsState);
            Assert.AreEqual(1, report.Entries[1].NlsState);
            Assert.AreEqual(0, report.NextNodeId);
        }

        [Test]
        public void BuildReport_StartZero_BeginsAtFirstNlsNode()
        {
            var nodes = Nodes((1, 0, 0x84), (2, 1, 0x01), (6, 1, 0x02));

            var report = NlsNodeListCodec.ParseReport(NlsNodeListCodec.BuildReport(nodes, 0, Unlimited));

            CollectionAssert.AreEqual(new ushort[] { 2, 6 }, report.Entries.Select(e => e.NodeId).ToArray());
        }

        [Test]
        public void BuildReport_MissingStartNode_BeginsAtNextNlsNode()
        {
            var nodes = Nodes((1, 1, 0x84), (3, 0, 0x01), (9, 1, 0x02));

            var report = NlsNodeListCodec.ParseReport(NlsNodeListCodec.BuildReport(nodes, 2, Unlimited));

            CollectionAssert.AreEqual(new ushort[] { 9 }, report.Entries.Select(e => e.NodeId).ToArray());
            Assert.AreEqual(0x02, report.Entries[0].GrantedKeys);
        }

        [Test]
        public void BuildReport_MissingStartNode_NoFollowingNlsNode_CountZero_NextZero()
        {
            var nodes = Nodes((1, 1, 0x84), (3, 0, 0x01));

            CollectionAssert.AreEqual(new byte[] { 0x9F, 0x10, 0x00, 0x00, 0x00 },
                NlsNodeListCodec.BuildReport(nodes, 2, Unlimited));
        }

        [Test]
        public void BuildReport_Pages_ByMaxLength_AndPointsToNextNlsNode()
        {
            var nodes = Nodes((1, 1, 0x84), (2, 1, 0x01), (3, 0, 0x01), (4, 1, 0x02), (5, 1, 0x04));
            int maxLength = NlsNodeListCodec.HeaderLength + 2 * NlsNodeListCodec.EntryLength + NlsNodeListCodec.NextIdLength;

            byte[] bytes = NlsNodeListCodec.BuildReport(nodes, 0, maxLength);
            var report = NlsNodeListCodec.ParseReport(bytes);

            Assert.AreEqual(maxLength, bytes.Length);
            Assert.AreEqual(2, report.NumberOfEntries);
            CollectionAssert.AreEqual(new ushort[] { 1, 2 }, report.Entries.Select(e => e.NodeId).ToArray());
            Assert.AreEqual(4, report.NextNodeId);
        }

        [Test]
        public void BuildReport_TooSmallLength_StillCarriesOneEntry()
        {
            var nodes = Nodes((1, 1, 0x84), (2, 1, 0x01));

            var report = NlsNodeListCodec.ParseReport(NlsNodeListCodec.BuildReport(nodes, 0, 4));

            Assert.AreEqual(1, report.NumberOfEntries);
            Assert.AreEqual(2, report.NextNodeId);
        }

        [Test]
        public void BuildReport_LongRangeIds_Encode12BitMsbFirst_ReservedZero()
        {
            var nodes = Nodes((256, 1, 0x02), (1000, 1, 0x04), (4000, 1, 0x02));

            byte[] bytes = NlsNodeListCodec.BuildReport(nodes, 0, Unlimited);

            CollectionAssert.AreEqual(new byte[]
            {
                0x9F, 0x10, 0x03,
                0x81, 0x00, 0x02,
                0x83, 0xE8, 0x04,
                0x8F, 0xA0, 0x02,
                0x00, 0x00
            }, bytes);
            var report = NlsNodeListCodec.ParseReport(bytes);
            CollectionAssert.AreEqual(new ushort[] { 256, 1000, 4000 }, report.Entries.Select(e => e.NodeId).ToArray());
            Assert.IsTrue(report.EntryReservedBits.All(r => r == 0));
            Assert.AreEqual(0, report.NextReservedBits);
            Assert.IsTrue(report.LengthValid);
        }

        [Test]
        public void BuildReport_NextNodeId_LongRange()
        {
            var nodes = Nodes((1, 1, 0x84), (2, 1, 0x01), (700, 1, 0x02));
            int maxLength = NlsNodeListCodec.HeaderLength + 2 * NlsNodeListCodec.EntryLength + NlsNodeListCodec.NextIdLength;

            byte[] bytes = NlsNodeListCodec.BuildReport(nodes, 0, maxLength);

            Assert.AreEqual(0x02, bytes[bytes.Length - 2]);
            Assert.AreEqual(0xBC, bytes[bytes.Length - 1]);
        }

        [Test]
        public void ParseReport_Truncated_IsInvalid()
        {
            var report = NlsNodeListCodec.ParseReport(new byte[] { 0x9F, 0x10, 0x02, 0x80, 0x01, 0x84 });

            Assert.IsFalse(report.LengthValid);
        }

        [Test]
        public void ParseReport_ReadsReservedBits()
        {
            var report = NlsNodeListCodec.ParseReport(new byte[] { 0x9F, 0x10, 0x01, 0xF0, 0x01, 0x84, 0x30, 0x00 });

            Assert.IsTrue(report.LengthValid);
            Assert.AreEqual(1, report.Entries[0].NlsState);
            Assert.AreEqual(0x07, report.EntryReservedBits[0]);
            Assert.AreEqual(0x03, report.NextReservedBits);
            Assert.AreEqual(1, report.Entries[0].NodeId);
        }

        [Test]
        public void Walk_FollowsNextNodeId_UntilZero()
        {
            var nodes = Nodes((1, 1, 0x84), (2, 1, 0x01), (3, 0, 0x01), (4, 1, 0x02), (300, 1, 0x02));
            int maxLength = NlsNodeListCodec.HeaderLength + 2 * NlsNodeListCodec.EntryLength + NlsNodeListCodec.NextIdLength;
            var requested = new List<ushort>();

            var reports = NlsNodeListCodec.Walk(start =>
            {
                requested.Add(start);
                return NlsNodeListCodec.BuildReport(nodes, start, maxLength);
            }, 0, 10, out string stopReason);

            Assert.AreEqual("end", stopReason);
            CollectionAssert.AreEqual(new ushort[] { 0, 4 }, requested);
            CollectionAssert.AreEqual(new ushort[] { 1, 2, 4, 300 }, reports.SelectMany(r => r.Entries).Select(e => e.NodeId).ToArray());
        }

        [Test]
        public void Walk_StopsOnTimeout_LoopAndRounds()
        {
            NlsNodeListCodec.Walk(start => null, 0, 10, out string timeout);
            Assert.AreEqual("timeout", timeout);

            byte[] looping = { 0x9F, 0x10, 0x01, 0x80, 0x05, 0x01, 0x00, 0x05 };
            NlsNodeListCodec.Walk(start => looping, 0, 10, out string loop);
            Assert.AreEqual("loop", loop);

            ushort next = 1;
            NlsNodeListCodec.Walk(start =>
            {
                next++;
                return new byte[] { 0x9F, 0x10, 0x00, (byte)(next >> 8), (byte)next };
            }, 0, 3, out string rounds);
            Assert.AreEqual("rounds", rounds);

            NlsNodeListCodec.Walk(start => new byte[] { 0x9F, 0x10, 0x02, 0x80 }, 0, 10, out string length);
            Assert.AreEqual("length", length);
        }
    }
}
