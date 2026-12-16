// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Linq;
using NUnit.Framework;
using ZWave.Devices;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsCoverageTests
    {
        // Table 4.22, ALWAYS covered
        [TestCase(0x0C, true)]
        [TestCase(0x0D, true)]
        [TestCase(0x0E, true)]
        [TestCase(0x10, false)]
        [TestCase(0x12, false)]
        [TestCase(0x13, false)]
        [TestCase(0x15, false)]
        [TestCase(0x19, false)]
        [TestCase(0x1A, false)]
        [TestCase(0x1F, false)]
        [TestCase(0x20, false)]
        [TestCase(0x24, true)]
        [TestCase(0x25, true)]
        public void Always(int cmd, bool supervised)
        {
            AssertEntry(0x01, cmd, NlsCoverageKind.Always, supervised, false);
        }

        // Table 4.23, covered after secure bootstrapping
        [TestCase(0x04, true)]
        [TestCase(0x05, false)]
        [TestCase(0x06, false)]
        [TestCase(0x07, false)]
        [TestCase(0x09, true)]
        [TestCase(0x0A, true)]
        [TestCase(0x0B, false)]
        [TestCase(0x0F, true)]
        [TestCase(0x11, false)]
        [TestCase(0x14, true)]
        public void AfterBootstrap(int cmd, bool supervised)
        {
            AssertEntry(0x01, cmd, NlsCoverageKind.AfterBootstrap, supervised, false);
        }

        // Tables 4.24 and 4.26, NOT covered
        [TestCase(0x01, 0x01, false)]
        [TestCase(0x01, 0x02, false)]
        [TestCase(0x04, 0x01, true)]
        [TestCase(0x04, 0x02, true)]
        public void NotCovered(int cc, int cmd, bool longRange)
        {
            AssertEntry(cc, cmd, NlsCoverageKind.NotCovered, false, longRange);
        }

        // Table 4.25, NEVER covered
        [TestCase(0x03)]
        [TestCase(0x08)]
        [TestCase(0x16)]
        [TestCase(0x17)]
        [TestCase(0x18)]
        [TestCase(0x22)]
        [TestCase(0x23)]
        [TestCase(0x26)]
        [TestCase(0x27)]
        [TestCase(0x28)]
        public void Never(int cmd)
        {
            AssertEntry(0x01, cmd, NlsCoverageKind.Never, false, false);
        }

        // Table 4.27, Long Range NEVER covered
        [TestCase(0x00)]
        [TestCase(0x03)]
        [TestCase(0x23)]
        [TestCase(0x26)]
        [TestCase(0x27)]
        [TestCase(0x28)]
        [TestCase(0x29)]
        [TestCase(0x2A)]
        public void LongRangeNever(int cmd)
        {
            AssertEntry(0x04, cmd, NlsCoverageKind.Never, false, true);
        }

        [Test]
        public void Nop_IsNever_ForAnyCommandByte()
        {
            Assert.AreEqual(NlsCoverageKind.Never, NlsCoverage.Lookup(0x00, 0x00).Kind);
            Assert.AreEqual(NlsCoverageKind.Never, NlsCoverage.Lookup(new byte[] { 0x00 }).Kind);
        }

        [TestCase(0x01, 0x21)]
        [TestCase(0x04, 0x05)]
        [TestCase(0x20, 0x01)]
        public void Unknown(int cc, int cmd)
        {
            var e = NlsCoverage.Lookup((byte)cc, (byte)cmd);
            Assert.AreEqual(NlsCoverageKind.Unknown, e.Kind);
            Assert.IsFalse(e.Supervised);
        }

        [Test]
        public void Lookup_ShortPayload_IsUnknown()
        {
            Assert.AreEqual(NlsCoverageKind.Unknown, NlsCoverage.Lookup(new byte[] { 0x01 }).Kind);
            Assert.AreEqual(NlsCoverageKind.Unknown, NlsCoverage.Lookup(null).Kind);
        }

        [Test]
        public void All_HasEveryTableRowOnce()
        {
            Assert.AreEqual(13 + 10 + 2 + 11 + 2 + 8, NlsCoverage.All.Count);
            Assert.AreEqual(NlsCoverage.All.Count, NlsCoverage.All.Select(e => (e.CommandClass << 8) | e.Command).Distinct().Count());
            Assert.IsTrue(NlsCoverage.All.All(e => !string.IsNullOrEmpty(e.Name)));
        }

        static void AssertEntry(int cc, int cmd, NlsCoverageKind kind, bool supervised, bool longRange)
        {
            var e = NlsCoverage.Lookup((byte)cc, (byte)cmd);
            Assert.AreEqual(kind, e.Kind);
            Assert.AreEqual(supervised, e.Supervised);
            Assert.AreEqual(longRange, e.LongRange);
            Assert.AreEqual((byte)cc, e.CommandClass);
            Assert.AreEqual((byte)cmd, e.Command);
        }
    }
}
