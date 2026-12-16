// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Linq;
using ZWave.CommandClasses;

namespace ZWave.Devices
{
    /// <summary>
    /// Readable text of the NLS commands (Security 2 Command Class, version 2) and of protocol commands in a Supervision Get, for logs.
    /// Every other command returns null or an empty text.
    /// </summary>
    public static class NlsFrameText
    {
        const byte SupervisionCommandClass = 0x6C;
        const byte SupervisionGet = 0x01;
        const int SupervisionHeaderLength = 4;
        const byte FirstApplicationCommandClass = 0x20;

        /// <summary>
        /// Command name, or null if the payload is no NLS command.
        /// </summary>
        public static string Name(byte[] payload)
        {
            if (payload == null || payload.Length < 2 || payload[0] != COMMAND_CLASS_SECURITY_2_V2.ID)
            {
                return null;
            }
            switch (payload[1])
            {
                case COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_GET.ID: return "NLS_NODE_LIST_GET";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_REPORT.ID: return "NLS_NODE_LIST_REPORT";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_GET.ID: return "NLS_STATE_GET";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT.ID: return "NLS_STATE_REPORT";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_SET.ID: return "NLS_STATE_SET";
                default: return null;
            }
        }

        /// <summary>
        /// Decoded fields in parentheses with a leading space, or an empty text.
        /// </summary>
        public static string Details(byte[] payload)
        {
            if (payload != null && payload.Length >= SupervisionHeaderLength + 2 && payload[0] == SupervisionCommandClass &&
                payload[1] == SupervisionGet && payload[SupervisionHeaderLength] < FirstApplicationCommandClass)
            {
                return " (" + NlsCoverage.Lookup(payload[SupervisionHeaderLength], payload[SupervisionHeaderLength + 1]).Name + ")";
            }
            if (Name(payload) == null)
            {
                return string.Empty;
            }
            switch (payload[1])
            {
                case COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_GET.ID:
                    return payload.Length < 4 ? " (invalid length)" :
                        " (Start Node ID " + (((payload[2] & 0x0F) << 8) | payload[3]) + ")";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_REPORT.ID:
                    return " (" + NodeList(NlsNodeListCodec.ParseReport(payload)) + ")";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_REPORT.ID:
                    return payload.Length < 3 ? " (invalid length)" :
                        " (NLS State " + ((payload[2] >> 1) & 0x01) + ", Capability " + (payload[2] & 0x01) + ")";
                case COMMAND_CLASS_SECURITY_2_V2.NLS_STATE_SET.ID:
                    return payload.Length < 3 ? " (invalid length)" : " (0x" + payload[2].ToString("X2") + ")";
                default:
                    return string.Empty;
            }
        }

        public static string NodeList(NlsNodeListReport report)
        {
            if (!report.LengthValid)
            {
                return "invalid length";
            }
            return (report.Entries.Count == 0 ? "no entries" : string.Join(", ", report.Entries.Select(e =>
                "Node " + e.NodeId + ": NLS " + e.NlsState + ", keys 0x" + e.GrantedKeys.ToString("X2")))) +
                "; Next Node ID " + report.NextNodeId;
        }
    }
}
