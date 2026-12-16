// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System;
using System.Linq;
using NUnit.Framework;
using ZWave.Devices;
using ZWave.Enums;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsContextTests
    {
        static NlsContext CapableController()
        {
            var nls = new NlsContext { OwnNodeId = 1, NlsCapable = true };
            nls.OnNetworkReset(true);
            return nls;
        }

        [Test]
        public void NewContext_IsDisabled_AndNotSisOrPrimary()
        {
            var nls = new NlsContext();

            Assert.AreEqual(0, nls.OwnNlsState);
            Assert.IsFalse(nls.IsSisOrPrimary);
            Assert.IsFalse(nls.NlsCapable);
            Assert.AreEqual(0, nls.Registry.Snapshot().Count);
        }

        [Test]
        public void NetworkReset_CapableController_EnablesItself_AndListsItself()
        {
            var nls = CapableController();

            Assert.AreEqual(1, nls.OwnNlsState);
            Assert.IsTrue(nls.IsSisOrPrimary);
            var own = nls.Registry.Get(1);
            Assert.IsNotNull(own);
            Assert.AreEqual(1, own.NlsState);
        }

        [Test]
        public void NetworkReset_NotCapableController_StaysDisabled_ButIsPrimary()
        {
            var nls = new NlsContext { OwnNodeId = 1 };

            nls.OnNetworkReset(true);

            Assert.AreEqual(0, nls.OwnNlsState);
            Assert.IsTrue(nls.IsSisOrPrimary);
        }

        [Test]
        public void NetworkReset_EndDevice_DisablesNls_AndClearsRegistry()
        {
            var nls = new NlsContext { OwnNodeId = 5, NlsCapable = true };
            nls.HandleStateSet(1);
            nls.Registry.Set(9, 1, 0x80);

            nls.OnNetworkReset(false);

            Assert.AreEqual(0, nls.OwnNlsState);
            Assert.IsFalse(nls.IsSisOrPrimary);
            Assert.IsNull(nls.Registry.Get(9));
        }

        [Test]
        public void JoinedNetwork_DisablesNls_ClearsRegistry_AndDropsRole()
        {
            var nls = CapableController();
            nls.Registry.Set(7, 1, 0x80);

            nls.OnJoinedNetwork();

            Assert.AreEqual(0, nls.OwnNlsState);
            Assert.IsFalse(nls.IsSisOrPrimary);
            Assert.IsNull(nls.Registry.Get(7));
        }

        [Test]
        public void BecameSis_EnablesNls_WhenCapable()
        {
            var nls = new NlsContext { OwnNodeId = 2, NlsCapable = true };
            nls.OnJoinedNetwork();

            nls.OnBecameSis();

            Assert.IsTrue(nls.IsSisOrPrimary);
            Assert.AreEqual(1, nls.OwnNlsState);
        }

        [Test]
        public void CapableSetter_SelfEnables_WhenAlreadyPrimary()
        {
            var nls = new NlsContext { OwnNodeId = 1 };
            nls.OnNetworkReset(true);
            Assert.AreEqual(0, nls.OwnNlsState);

            nls.NlsCapable = true;
            Assert.AreEqual(1, nls.OwnNlsState);

            nls.NlsCapable = false;
            Assert.AreEqual(0, nls.OwnNlsState);
        }

        [TestCase((byte)0x01, 1, true)]
        [TestCase((byte)0x00, 0, false)]
        [TestCase((byte)0x02, 0, false)]
        [TestCase((byte)0xFF, 0, false)]
        public void HandleStateSet_OnlyValue1_Enables(byte value, int expectedState, bool expectedChanged)
        {
            var nls = new NlsContext { NlsCapable = true };

            bool changed = nls.HandleStateSet(value);

            Assert.AreEqual(expectedChanged, changed);
            Assert.AreEqual(expectedState, nls.OwnNlsState);
        }

        [Test]
        public void HandleStateSet_CannotDisable()
        {
            var nls = new NlsContext { NlsCapable = true };
            nls.HandleStateSet(1);

            nls.HandleStateSet(0);

            Assert.AreEqual(1, nls.OwnNlsState);
        }

        [Test]
        public void ShouldEnableJoiningNode_RequiresAllConditions()
        {
            var nls = CapableController();
            Assert.IsTrue(nls.ShouldEnableJoiningNode(true));
            Assert.IsFalse(nls.ShouldEnableJoiningNode(false));

            nls.TestSuppressNlsAutoEnable = true;
            Assert.IsFalse(nls.ShouldEnableJoiningNode(true));
            nls.TestSuppressNlsAutoEnable = false;

            var joined = CapableController();
            joined.OnJoinedNetwork();
            joined.HandleStateSet(1);
            Assert.IsFalse(joined.ShouldEnableJoiningNode(true), "not SIS/Primary");

            var disabled = new NlsContext { OwnNodeId = 1 };
            disabled.OnNetworkReset(true);
            Assert.IsFalse(disabled.ShouldEnableJoiningNode(true), "not capable");
        }

        [Test]
        public void ShouldEnableJoiningNode_FalseWhenOwnStateIs0()
        {
            var nls = CapableController();
            nls.SetOwnStateForTest(0);

            Assert.IsFalse(nls.ShouldEnableJoiningNode(true));
        }

        [Test]
        public void NodeLifecycle_BootstrapEnableRemove()
        {
            var nls = CapableController();

            nls.OnNodeBootstrapped(300, 0x87, true);
            Assert.AreEqual(0, nls.Registry.Get(300).NlsState);
            Assert.AreEqual(0x87, nls.Registry.Get(300).GrantedKeys);

            nls.OnNodeNlsEnabled(300);
            Assert.AreEqual(1, nls.Registry.Get(300).NlsState);

            Assert.IsTrue(nls.Registry.Remove(300));
            nls.OnNodeRemoved(300);
            Assert.IsNull(nls.Registry.Get(300));
        }

        [Test]
        public void Snapshot_IsAscending()
        {
            var nls = new NlsContext();
            nls.Registry.Set(300, 1, 0x02);
            nls.Registry.Set(5, 0, 0x01);
            nls.Registry.Set(40, 1, 0x04);

            CollectionAssert.AreEqual(new ushort[] { 5, 40, 300 }, nls.Registry.Snapshot().Select(e => e.NodeId).ToArray());
        }

        [Test]
        public void AdvertiseNlsSupportInKex_HonoursOverride_AndClearTestOverrides()
        {
            var nls = new NlsContext { NlsCapable = true };
            Assert.IsTrue(nls.AdvertiseNlsSupportInKex);

            nls.TestSuppressJoiningNlsSupport = true;
            nls.TestSuppressNlsAutoEnable = true;
            Assert.IsFalse(nls.AdvertiseNlsSupportInKex);

            nls.ClearTestOverrides();
            Assert.IsTrue(nls.AdvertiseNlsSupportInKex);
            Assert.IsFalse(nls.TestSuppressNlsAutoEnable);
        }

        [Test]
        public void NetworkViewPoint_KeepsOwnNodeIdInSync()
        {
            var network = new NetworkViewPoint();

            network.NodeTag = new NodeTag(17);

            Assert.IsNotNull(network.Nls);
            Assert.AreEqual(17, network.Nls.OwnNodeId);
        }

        [Test]
        public void NodeListReport_OwnEntryHasTheKeysOfTheController()
        {
            var network = new NetworkViewPoint { NodeTag = new NodeTag(1) };
            network.Nls.NlsCapable = true;
            network.Nls.OnNetworkReset(true);

            var all = NlsNodeListCodec.ParseReport(NlsProtocolPolicy.BuildNodeListResponse(network.Nls, SecuritySchemes.S2_ACCESS, true, 0, false));
            Assert.AreEqual(1, all.Entries[0].NodeId);
            Assert.AreEqual(0x87, all.Entries[0].GrantedKeys);

            network.IsEnabledS0 = false;
            var withoutS0 = NlsNodeListCodec.ParseReport(NlsProtocolPolicy.BuildNodeListResponse(network.Nls, SecuritySchemes.S2_ACCESS, true, 0, false));
            Assert.AreEqual(0x07, withoutS0.Entries[0].GrantedKeys);
        }

        [TestCase("9F0F0003", "NLS_NODE_LIST_GET", " (Start Node ID 3)")]
        [TestCase("9F10018002070000", "NLS_NODE_LIST_REPORT", " (Node 2: NLS 1, keys 0x07; Next Node ID 0)")]
        [TestCase("9F10000000", "NLS_NODE_LIST_REPORT", " (no entries; Next Node ID 0)")]
        [TestCase("9F1003", "NLS_NODE_LIST_REPORT", " (invalid length)")]
        [TestCase("9F11", "NLS_STATE_GET", "")]
        [TestCase("9F1203", "NLS_STATE_REPORT", " (NLS State 1, Capability 1)")]
        [TestCase("9F1302", "NLS_STATE_SET", " (0x02)")]
        [TestCase("6C0101060104010100", null, " (Find Nodes in Range)")]
        [TestCase("6C01010320010F", null, "")]
        [TestCase("9F01", null, "")]
        [TestCase("2003FF", null, "")]
        public void FrameText(string hex, string name, string details)
        {
            byte[] payload = Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray();
            Assert.AreEqual(name, NlsFrameText.Name(payload));
            Assert.AreEqual(details, NlsFrameText.Details(payload));
        }
    }
}
