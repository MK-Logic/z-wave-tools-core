// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using ZWave.Devices;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsProtocolTraceTests
    {
        [Test]
        public void Add_Snapshot_KeepsOrder()
        {
            var trace = new NlsProtocolTrace();
            trace.Add(new NlsTraceEntry { Kind = NlsTraceKind.EncryptRequest, NodeId = 2 });
            trace.Add(new NlsTraceEntry { Kind = NlsTraceKind.Received, NodeId = 3 });
            var s = trace.Snapshot();
            Assert.AreEqual(2, s.Count);
            Assert.AreEqual(NlsTraceKind.EncryptRequest, s[0].Kind);
            Assert.AreEqual(3, s[1].NodeId);
        }

        [Test]
        public void Add_SetsTime_WhenMissing()
        {
            var trace = new NlsProtocolTrace();
            trace.Add(new NlsTraceEntry());
            Assert.AreNotEqual(default(System.DateTime), trace.Snapshot()[0].Time);
        }

        [Test]
        public void Add_OverCapacity_DropsOldest()
        {
            var trace = new NlsProtocolTrace();
            for (int i = 0; i < NlsProtocolTrace.Capacity + 10; i++)
            {
                trace.Add(new NlsTraceEntry { NodeId = (ushort)i });
            }
            var s = trace.Snapshot();
            Assert.AreEqual(NlsProtocolTrace.Capacity, s.Count);
            Assert.AreEqual(10, s[0].NodeId);
            Assert.AreEqual(NlsProtocolTrace.Capacity + 9, s.Last().NodeId);
        }

        [Test]
        public void Clear_Empties()
        {
            var trace = new NlsProtocolTrace();
            trace.Add(new NlsTraceEntry());
            trace.Clear();
            Assert.AreEqual(0, trace.Snapshot().Count);
        }

        [Test]
        public void Add_Concurrent_LosesNothing()
        {
            var trace = new NlsProtocolTrace();
            Parallel.For(0, 400, i => trace.Add(new NlsTraceEntry { NodeId = (ushort)i }));
            Assert.AreEqual(400, trace.Snapshot().Select(e => e.NodeId).Distinct().Count());
        }

        [Test]
        public void Context_HasTrace()
        {
            Assert.IsNotNull(new NlsContext().Trace);
        }
    }
}
