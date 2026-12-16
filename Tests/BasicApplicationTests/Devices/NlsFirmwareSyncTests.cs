// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using ZWave;
using ZWave.BasicApplication.Devices;
using ZWave.BasicApplication.Enums;
using ZWave.BasicApplication.Operations;
using ZWave.Devices;

namespace BasicApplicationTests.Devices
{
    [TestFixture]
    public class NlsFirmwareSyncTests
    {
        List<ActionBase> _sent;

        NetworkViewPoint Network(bool supports0x6A)
        {
            var network = new NetworkViewPoint(null);
            network.NodeTag = new NodeTag(1);
            network.Nls.OwnNodeId = 1;
            network.SupportedSerialApiCommands = new BitArray(256);
            network.SupportedSerialApiCommands[(byte)CommandTypes.CmdZWaveEnableNodeNls] = supports0x6A;
            return network;
        }

        NlsFirmwareSync Sync(NetworkViewPoint network)
        {
            _sent = new List<ActionBase>();
            return new NlsFirmwareSync(network, a => _sent.Add(a));
        }

        IEnumerable<ushort> SentNodeIds()
        {
            return _sent.OfType<EnableNodeNlsOperation>().Select(o => o.NodeId.Id);
        }

        [Test]
        public void OwnEnabled_Sends0x6A_ForOwnNode()
        {
            var network = Network(true);
            Sync(network);
            network.Nls.NlsCapable = true;
            network.Nls.HandleStateSet(1);
            CollectionAssert.AreEqual(new ushort[] { 1 }, SentNodeIds());
        }

        [Test]
        public void NodeEnabled_Sends0x6A_ForThatNode()
        {
            var network = Network(true);
            Sync(network);
            network.Nls.OnNodeNlsEnabled(9, 0x02);
            CollectionAssert.AreEqual(new ushort[] { 9 }, SentNodeIds());
        }

        [Test]
        public void WithoutFirmwareSupport_SendsNothing()
        {
            var network = Network(false);
            Sync(network);
            network.Nls.NlsCapable = true;
            network.Nls.HandleStateSet(1);
            network.Nls.OnNodeNlsEnabled(9, 0x02);
            Assert.AreEqual(0, _sent.Count);
        }

        [Test]
        public void FirmwareNodes_AreNotSentBack()
        {
            var network = Network(true);
            Sync(network);
            network.SetNlsStateFromFirmware(9);
            Assert.AreEqual(0, _sent.Count);
            Assert.IsTrue(network.GetNlsState(9));
        }

        [Test]
        public void Attach_MovesToTheNewNetwork()
        {
            var first = Network(true);
            var sync = Sync(first);
            var second = Network(true);
            sync.Attach(second);
            first.Nls.OnNodeNlsEnabled(9, 0x02);
            second.Nls.OnNodeNlsEnabled(10, 0x02);
            CollectionAssert.AreEqual(new ushort[] { 10 }, SentNodeIds());
        }

        [Test]
        public void Dispose_Unsubscribes()
        {
            var network = Network(true);
            Sync(network).Dispose();
            network.Nls.OnNodeNlsEnabled(9, 0x02);
            Assert.AreEqual(0, _sent.Count);
        }
    }
}
