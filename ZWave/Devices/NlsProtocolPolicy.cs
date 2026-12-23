// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Linq;
using ZWave.CommandClasses;
using ZWave.Enums;

namespace ZWave.Devices
{
    /// <summary>
    /// Decisions of a host Security 2 stack for Network Layer Security (Security 2 Command Class, version 2).
    /// Pure functions on <see cref="NlsContext"/>, used by the SecurityManager and testable without a radio.
    /// </summary>
    public static class NlsProtocolPolicy
    {
        /// <summary>
        /// S2 Message Encapsulation header without extensions (4 bytes) plus MAC (8 bytes).
        /// </summary>
        public const int S2Overhead = 12;

        public static bool IsS2(SecuritySchemes scheme)
        {
            return scheme == SecuritySchemes.S2_ACCESS ||
                   scheme == SecuritySchemes.S2_AUTHENTICATED ||
                   scheme == SecuritySchemes.S2_UNAUTHENTICATED;
        }

        /// <summary>
        /// NLS State Report to a received NLS State Get, or null if the Get is ignored.
        /// The Get is accepted only securely (CC:009F.02.11.11.001) and as unicast to the own node.
        /// </summary>
        public static byte[] BuildStateReportResponse(NlsContext context, SecuritySchemes rxScheme, bool unicastToSelf)
        {
            if (context == null || !context.NlsCapable || !unicastToSelf || !IsS2(rxScheme))
            {
                return null;
            }
            var report = new COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT();
            report.properties1 = new COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT.Tproperties1
            {
                capability = 1, // CC:009F.02.00.11.002
                nlsState = context.OwnNlsState == 1 ? (byte)1 : (byte)0,
                reserved = 0
            };
            return report;
        }

        /// <summary>
        /// Handles a received NLS State Set. Only a secure unicast with the value 1 enables NLS
        /// (CC:009F.02.13.11.002, CC:009F.02.00.11.019).
        /// </summary>
        /// <returns>true if NLS has been enabled by this command</returns>
        public static bool HandleStateSet(NlsContext context, SecuritySchemes rxScheme, bool unicastToSelf, byte value)
        {
            if (context == null || !context.NlsCapable || !unicastToSelf || !IsS2(rxScheme))
            {
                return false;
            }
            return context.HandleStateSet(value);
        }

        /// <summary>
        /// NLS Node List Report to a received NLS Node List Get, or null if the Get is ignored.
        /// Answered by an NLS-capable SIS or Primary Controller with NLS enabled only, and only securely
        /// (CC:009F.02.0F.11.001, CC:009F.02.10.11.001).
        /// </summary>
        public static byte[] BuildNodeListResponse(NlsContext context, SecuritySchemes rxScheme, bool unicastToSelf,
            ushort startNodeId, bool requesterIsLongRange)
        {
            if (context == null || !context.NlsCapable || !context.IsSisOrPrimary || context.OwnNlsState != 1 ||
                !unicastToSelf || !IsS2(rxScheme))
            {
                return null;
            }
            int maxPayload = requesterIsLongRange ? context.MaxPayloadLongRange : context.MaxPayloadClassic;
            var nodes = context.Registry.Snapshot();
            foreach (var own in nodes.Where(n => n.NodeId == context.OwnNodeId))
            {
                own.GrantedKeys = context.OwnGrantedKeys;
            }
            return NlsNodeListCodec.BuildReport(nodes, startNodeId, maxPayload - S2Overhead);
        }

        /// <summary>
        /// The Z-Wave Protocol command a reply answers, or null if the command is no reply or can have more than one cause.
        /// </summary>
        public static byte? GetRequestOfReply(byte[] protocolCommand)
        {
            if (protocolCommand == null || protocolCommand.Length < 2 || protocolCommand[0] != 0x01)
            {
                return null;
            }
            switch (protocolCommand[1])
            {
                case 0x06: return 0x05; // Range Info, Get Nodes in Range.
                case 0x13: return 0x12; // Set SUC ACK, Set SUC.
                case 0x1A: return 0x19; // Reserved IDs, Reserve Node IDs.
                case 0x20: return 0x1F; // Nodes Exist Reply, Nodes Exist.
                default: return null;
            }
        }

        /// <summary>
        /// Whether a received, S2 decrypted protocol command is given to the Z-Wave module (Transfer Protocol CC, 0x69).
        /// From an NLS-enabled node only in its highest granted Security Class (CC:009F.02.00.11.006), from other nodes always.
        /// </summary>
        public static bool ShouldTransferToFirmware(bool nodeNlsEnabled, SecuritySchemes rxScheme, SecuritySchemes highestGranted)
        {
            if (!nodeNlsEnabled)
            {
                return true;
            }
            return IsS2(rxScheme) && rxScheme == highestGranted;
        }
    }
}
