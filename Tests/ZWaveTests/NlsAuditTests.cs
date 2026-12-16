// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZWave.Devices;
using ZWave.Enums;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsAuditTests
    {
        const ushort Dut = 5;
        const ushort Ctt = 1;
        const string Never = "CC:009F.02.00.11.013";
        const string NeverLr = "CC:009F.02.00.11.016";
        const string Supervised = "CC:009F.02.00.11.010";

        static readonly List<NlsTraceEntry> NoTrace = new List<NlsTraceEntry>();
        static readonly List<NlsAirFrame> NoAir = new List<NlsAirFrame>();

        static NlsTraceEntry Rx(ushort src, bool supervised, params byte[] payload)
        {
            return new NlsTraceEntry { Kind = NlsTraceKind.Received, NodeId = src, Scheme = SecuritySchemes.S2_ACCESS, Payload = payload, Supervised = supervised };
        }

        static NlsAirFrame Air(ushort src, bool secure, params byte[] payload)
        {
            return new NlsAirFrame { SrcNodeId = src, DstNodeId = Ctt, IsSecure = secure, Payload = payload };
        }

        static NlsAuditResult Result(IReadOnlyList<NlsAuditResult> results, string req)
        {
            return results.Single(r => r.Req == req);
        }

        [Test]
        public void NothingObserved_NotEvaluated()
        {
            var results = NlsAudit.Evaluate(NoTrace, NoAir, Dut, false);
            Assert.IsFalse(Result(results, Never).Evaluated);
            Assert.IsFalse(Result(results, Supervised).Evaluated);
            Assert.IsTrue(results.All(r => !string.IsNullOrEmpty(r.Text)));
        }

        [Test]
        public void Never_UnsecureOnAir_Passes()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, false, 0x01, 0x16) }, Dut, false), Never);
            Assert.IsTrue(r.Evaluated);
            Assert.IsTrue(r.Passed);
        }

        [Test]
        public void Never_SecureOnAir_Fails()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x01, 0x23) }, Dut, false), Never);
            Assert.IsTrue(r.Evaluated);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Never_Nop_SecureOnAir_Fails()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x00) }, Dut, false), Never);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Never_ReceivedSecureByHost_Fails()
        {
            var r = Result(NlsAudit.Evaluate(new List<NlsTraceEntry> { Rx(Dut, false, 0x01, 0x18) }, NoAir, Dut, false), Never);
            Assert.IsTrue(r.Evaluated);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Never_FromOtherNode_Ignored()
        {
            var r = Result(NlsAudit.Evaluate(new List<NlsTraceEntry> { Rx(7, false, 0x01, 0x18) },
                new List<NlsAirFrame> { Air(7, true, 0x01, 0x23) }, Dut, false), Never);
            Assert.IsFalse(r.Evaluated);
        }

        [Test]
        public void Never_LongRange_UsesLongRangeTable()
        {
            var results = NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x04, 0x29) }, Dut, true);
            Assert.IsFalse(results.Any(x => x.Req == Never));
            var r = Result(results, NeverLr);
            Assert.IsTrue(r.Evaluated);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Never_LongRange_IgnoresMeshTable()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x01, 0x16) }, Dut, true), NeverLr);
            Assert.IsFalse(r.Evaluated);
        }

        [Test]
        public void Supervised_ReceivedWithSupervision_Passes()
        {
            var r = Result(NlsAudit.Evaluate(new List<NlsTraceEntry> { Rx(Dut, true, 0x01, 0x04, 0x00) }, NoAir, Dut, false), Supervised);
            Assert.IsTrue(r.Evaluated);
            Assert.IsTrue(r.Passed);
        }

        [Test]
        public void Supervised_ReceivedWithoutSupervision_Fails()
        {
            var r = Result(NlsAudit.Evaluate(new List<NlsTraceEntry> { Rx(Dut, false, 0x01, 0x0C, 0x00) }, NoAir, Dut, false), Supervised);
            Assert.IsTrue(r.Evaluated);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Supervised_NotSupervisedCommand_NotEvaluated()
        {
            var r = Result(NlsAudit.Evaluate(new List<NlsTraceEntry> { Rx(Dut, false, 0x01, 0x05) }, NoAir, Dut, false), Supervised);
            Assert.IsFalse(r.Evaluated);
        }

        [Test]
        public void Supervised_SecureAirFrameInSupervisionGet_Passes()
        {
            // Supervision Get, session 1, length 2: Find Nodes in Range
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x6C, 0x01, 0x01, 0x02, 0x01, 0x04) }, Dut, false), Supervised);
            Assert.IsTrue(r.Evaluated);
            Assert.IsTrue(r.Passed);
        }

        [Test]
        public void Supervised_SecureAirFrameWithoutSupervision_Fails()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, true, 0x01, 0x14) }, Dut, false), Supervised);
            Assert.IsFalse(r.Passed);
        }

        [Test]
        public void Supervised_UnsecureAirFrame_Ignored()
        {
            var r = Result(NlsAudit.Evaluate(NoTrace, new List<NlsAirFrame> { Air(Dut, false, 0x01, 0x0C) }, Dut, false), Supervised);
            Assert.IsFalse(r.Evaluated);
        }

        [Test]
        public void EncryptRequests_AreNotDutBehaviour()
        {
            var trace = new List<NlsTraceEntry> { new NlsTraceEntry { Kind = NlsTraceKind.EncryptRequest, NodeId = Dut, Payload = new byte[] { 0x01, 0x0C } } };
            var results = NlsAudit.Evaluate(trace, NoAir, Dut, false);
            Assert.IsTrue(results.All(r => !r.Evaluated));
        }

        [Test]
        public void NullInputs_NotEvaluated()
        {
            Assert.IsTrue(NlsAudit.Evaluate(null, null, Dut, false).All(r => !r.Evaluated));
        }
    }
}
