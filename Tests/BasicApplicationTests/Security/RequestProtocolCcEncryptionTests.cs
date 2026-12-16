/// SPDX-License-Identifier: BSD-3-Clause
/// SPDX-FileCopyrightText: Z-Wave Alliance https://z-wavealliance.org
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZWave;
using ZWave.BasicApplication;
using ZWave.BasicApplication.Operations;
using ZWave.Devices;
using ZWave.Enums;
using ZWave.Security;

namespace BasicApplicationTests.Security
{
    /// <summary>
    /// Host side of Request Protocol CC Encryption (0x6C): encrypt, send with 0xAC, report the result with 0x6C.
    /// </summary>
    [TestFixture]
    public class RequestProtocolCcEncryptionTests : TestBase
    {
        // Delete Return Route as sent by the module after an inclusion.
        private static readonly byte[] ProtocolCommand = { 0x01, 0x14, 0x00, 0x00, 0x08 };
        private static readonly byte[] Metadata = { 0x00, 0x00, 0x05, 0x00, 0x00, 0x00, 0x03 };

        private SecurityManager _manager;
        private List<ActionBase> _executed;

        [SetUp]
        public void SetUp()
        {
            _transport.SetUpModulesNetwork(_ctrlFirst.SessionId, _ctrlSecond.SessionId);
            _ctrlFirst.MemoryGetId();
            _ctrlSecond.MemoryGetId();
            _manager = SetUpSecurity(_ctrlFirst, NKEY1_S2_C0, NKEY1_S2_C1, NKEY1_S2_C2, NKEY1_S0);
            SetUpSecurity(_ctrlSecond, NKEY1_S2_C0, NKEY1_S2_C1, NKEY1_S2_C2, NKEY1_S0);
            _ctrlFirst.Network.IsEnabledS2_ACCESS = true;
            _ctrlSecond.Network.IsEnabledS2_ACCESS = true;
            _ctrlFirst.Network.SetSecuritySchemes(NODE_ID_2, SecuritySchemeSet.ALLS2);
            _ctrlSecond.Network.SetSecuritySchemes(NODE_ID_1, SecuritySchemeSet.ALLS2);
            _ctrlFirst.SendData(NODE_ID_2, CreateDataAsBasicSet(), TXO); // synchronizes the SPAN
            _executed = new List<ActionBase>();
        }

        private void Request(byte useSupervision, byte sessionId)
        {
            var listener = _manager.CreateRequestProtocolCcEncryptionOperation(_executed.Add);
            listener.ReceivedCallback(new RequestProtocolCcEncryptionData(NODE_ID_2, ProtocolCommand, Metadata, useSupervision, sessionId));
        }

        private void CompleteSend(TransmitStatuses status)
        {
            var send = _executed.OfType<ControllerNodeSendProtocolDataOperation>().Last();
            send.SpecificResult.TransmitStatus = status;
            send.CompletedCallback(send);
        }

        private RequestProtocolCcEncryptionCallbackOperation Callback =>
            _executed.OfType<RequestProtocolCcEncryptionCallbackOperation>().SingleOrDefault();

        [TestCase((byte)0)]
        [TestCase((byte)1)]
        [TestCase((byte)255)]
        public void SentRequest_IsAnsweredAsVerified_ForEverySessionId(byte sessionId)
        {
            Request(0x01, sessionId);
            Assert.IsNull(Callback);

            CompleteSend(TransmitStatuses.CompleteOk);

            Assert.IsNotNull(Callback);
            Assert.AreEqual(sessionId, Callback.SessionId);
            Assert.AreEqual((byte)TransmitStatuses.CompleteVerified, Callback.TxStatus);
        }

        [Test]
        public void FailedRequest_IsAnsweredWithTheFailure_AfterAllAttempts()
        {
            Request(0x01, 0);
            for (int i = 0; i < 3; i++)
            {
                Assert.IsNull(Callback);
                CompleteSend(TransmitStatuses.CompleteNoAcknowledge);
            }

            Assert.IsNotNull(Callback);
            Assert.AreEqual((byte)TransmitStatuses.CompleteNoAcknowledge, Callback.TxStatus);
        }

        [TestCase((byte)0x00, false)]
        [TestCase((byte)0x01, true)]
        public void UseSupervision_IsReadFromBit0(byte useSupervision, bool supervised)
        {
            Request(useSupervision, 0);
            int length = _executed.OfType<ControllerNodeSendProtocolDataOperation>().Single().Data.Length;
            const int s2Overhead = 4 + 8; // header and MAC
            const int supervisionGetHeader = 4;

            Assert.AreEqual(supervised, _manager.SecurityManagerInfo.Network.Nls.Trace.Snapshot().Last().Supervised);
            Assert.AreEqual(s2Overhead + ProtocolCommand.Length + (supervised ? supervisionGetHeader : 0), length);
        }
    }
}
