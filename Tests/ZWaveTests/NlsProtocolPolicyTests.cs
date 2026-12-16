// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections.Generic;
using NUnit.Framework;
using ZWave.CommandClasses;
using ZWave.Devices;
using ZWave.Enums;

namespace ZWaveTests
{
    [TestFixture]
    public class NlsProtocolPolicyTests
    {
        static NlsContext Sis(ushort ownId = 1)
        {
            var nls = new NlsContext { OwnNodeId = ownId, NlsCapable = true };
            nls.OnNetworkReset(true);
            return nls;
        }

        [TestCase(SecuritySchemes.NONE)]
        [TestCase(SecuritySchemes.S0)]
        [TestCase(SecuritySchemes.S2_TEMP)]
        public void StateReport_NotS2_IsNotAnswered(SecuritySchemes rx)
        {
            Assert.IsNull(NlsProtocolPolicy.BuildStateReportResponse(Sis(), rx, true));
        }

        [Test]
        public void StateReport_NotUnicastToSelf_IsNotAnswered()
        {
            Assert.IsNull(NlsProtocolPolicy.BuildStateReportResponse(Sis(), SecuritySchemes.S2_ACCESS, false));
        }

        [Test]
        public void StateReport_NotNlsCapable_IsNotAnswered()
        {
            var nls = new NlsContext { OwnNodeId = 1 };
            Assert.IsNull(NlsProtocolPolicy.BuildStateReportResponse(nls, SecuritySchemes.S2_ACCESS, true));
        }

        [Test]
        public void StateReport_ReportsCapabilityAndOwnState()
        {
            var joined = new NlsContext { OwnNodeId = 5, NlsCapable = true };
            joined.OnJoinedNetwork();

            COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT off = NlsProtocolPolicy.BuildStateReportResponse(joined, SecuritySchemes.S2_AUTHENTICATED, true);
            Assert.AreEqual(1, off.properties1.capability);
            Assert.AreEqual(0, off.properties1.nlsState);

            COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT on = NlsProtocolPolicy.BuildStateReportResponse(Sis(), SecuritySchemes.S2_UNAUTHENTICATED, true);
            Assert.AreEqual(1, on.properties1.capability);
            Assert.AreEqual(1, on.properties1.nlsState);
            Assert.AreEqual(0, on.properties1.reserved);
        }

        [Test]
        public void StateSet_OnlySecureUnicastValueOneEnables()
        {
            var nls = new NlsContext { OwnNodeId = 5, NlsCapable = true };
            nls.OnJoinedNetwork();

            Assert.IsFalse(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.NONE, true, 1));
            Assert.IsFalse(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.S2_ACCESS, false, 1));
            Assert.IsFalse(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.S2_ACCESS, true, 0));
            Assert.IsFalse(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.S2_ACCESS, true, 2));
            Assert.AreEqual(0, nls.OwnNlsState);

            Assert.IsTrue(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.S2_ACCESS, true, 1));
            Assert.AreEqual(1, nls.OwnNlsState);
            Assert.IsFalse(NlsProtocolPolicy.HandleStateSet(nls, SecuritySchemes.S2_ACCESS, true, 1), "already enabled");
        }

        [Test]
        public void NodeList_RequiresSecureSisOrPrimaryWithNlsEnabled()
        {
            var sis = Sis();
            sis.OnNodeBootstrapped(2, 0x04, true);
            sis.OnNodeNlsEnabled(2);

            Assert.IsNotNull(NlsProtocolPolicy.BuildNodeListResponse(sis, SecuritySchemes.S2_ACCESS, true, 0, false));
            Assert.IsNull(NlsProtocolPolicy.BuildNodeListResponse(sis, SecuritySchemes.NONE, true, 0, false));
            Assert.IsNull(NlsProtocolPolicy.BuildNodeListResponse(sis, SecuritySchemes.S2_ACCESS, false, 0, false));

            var joined = new NlsContext { OwnNodeId = 5, NlsCapable = true };
            joined.OnJoinedNetwork();
            joined.HandleStateSet(1);
            Assert.IsNull(NlsProtocolPolicy.BuildNodeListResponse(joined, SecuritySchemes.S2_ACCESS, true, 0, false), "not SIS or Primary");

            var notCapable = new NlsContext { OwnNodeId = 1 };
            notCapable.OnNetworkReset(true);
            Assert.IsNull(NlsProtocolPolicy.BuildNodeListResponse(notCapable, SecuritySchemes.S2_ACCESS, true, 0, false));
        }

        [Test]
        public void NodeList_UsesTheRegistryAndThePayloadOfTheRequester()
        {
            var sis = Sis();
            for (ushort id = 2; id <= 20; id++)
            {
                sis.OnNodeBootstrapped(id, 0x04, true);
                sis.OnNodeNlsEnabled(id);
            }
            sis.MaxPayloadClassic = 46;
            sis.MaxPayloadLongRange = 100;

            var classic = NlsNodeListCodec.ParseReport(NlsProtocolPolicy.BuildNodeListResponse(sis, SecuritySchemes.S2_ACCESS, true, 0, false));
            var longRange = NlsNodeListCodec.ParseReport(NlsProtocolPolicy.BuildNodeListResponse(sis, SecuritySchemes.S2_ACCESS, true, 0, true));

            Assert.AreEqual((46 - NlsProtocolPolicy.S2Overhead - 5) / 3, classic.NumberOfEntries);
            Assert.Greater(longRange.NumberOfEntries, classic.NumberOfEntries);
            Assert.AreEqual(1, classic.Entries[0].NodeId, "own node first");
        }

        [TestCase(false, SecuritySchemes.NONE, SecuritySchemes.S2_ACCESS, true)]
        [TestCase(false, SecuritySchemes.S2_UNAUTHENTICATED, SecuritySchemes.S2_ACCESS, true)]
        [TestCase(true, SecuritySchemes.S2_ACCESS, SecuritySchemes.S2_ACCESS, true)]
        [TestCase(true, SecuritySchemes.S2_AUTHENTICATED, SecuritySchemes.S2_ACCESS, false)]
        [TestCase(true, SecuritySchemes.S2_UNAUTHENTICATED, SecuritySchemes.S2_AUTHENTICATED, false)]
        [TestCase(true, SecuritySchemes.NONE, SecuritySchemes.S2_ACCESS, false)]
        [TestCase(true, SecuritySchemes.S2_TEMP, SecuritySchemes.S2_ACCESS, false)]
        public void TransferToFirmware_DropsLowerClassesOfNlsNodes(bool nodeNls, SecuritySchemes rx, SecuritySchemes highest, bool expected)
        {
            Assert.AreEqual(expected, NlsProtocolPolicy.ShouldTransferToFirmware(nodeNls, rx, highest));
        }

        [Test]
        public void Events_OwnAndNodeEnabled_AreRaisedOncePerChange()
        {
            var own = 0;
            var nodes = new List<ushort>();
            var nls = new NlsContext { OwnNodeId = 1, NlsCapable = true };
            nls.OwnEnabled += () => own++;
            nls.NodeEnabled += id => nodes.Add(id);

            nls.OnNetworkReset(true);
            nls.HandleStateSet(1);
            Assert.AreEqual(1, own);

            nls.OnNodeBootstrapped(7, 0x04, true);
            nls.OnNodeNlsEnabled(7);
            nls.OnNodeNlsEnabled(7);
            nls.OnNodeNlsEnabled(9, 0x02); // unknown node, enabled from outside (firmware NVM, NLS State Report)
            CollectionAssert.AreEqual(new ushort[] { 7, 9 }, nodes);
            Assert.AreEqual(0x02, nls.Registry.Get(9).GrantedKeys);
        }

        [Test]
        public void Facade_OwnNodeMapsToOwnState_OtherNodesToTheRegistry()
        {
            var network = new NetworkViewPoint();
            network.NodeTag = new NodeTag(1);
            network.Nls.NlsCapable = true;
            network.Nls.OnNetworkReset(true);
            network.SetSecuritySchemes(5, new[] { SecuritySchemes.S2_ACCESS, SecuritySchemes.S2_UNAUTHENTICATED });

            Assert.IsTrue(network.GetNlsState(1));
            Assert.IsFalse(network.GetNlsState(5));

            network.SetNlsState(5, true);
            Assert.IsTrue(network.GetNlsState(5));
            Assert.AreEqual(0x05, network.Nls.Registry.Get(5).GrantedKeys);

            network.SetNlsState(5, false);
            Assert.IsFalse(network.GetNlsState(5));

            network.SetNlsState(1, false);
            Assert.IsTrue(network.GetNlsState(1), "NLS cannot be disabled for the own node");
        }
    }
}
