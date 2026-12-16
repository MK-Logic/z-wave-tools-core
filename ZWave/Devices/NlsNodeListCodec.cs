// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System;
using System.Collections.Generic;
using System.Linq;
using ZWave.CommandClasses;

namespace ZWave.Devices
{
    /// <summary>
    /// Parsed NLS Node List Report Command.
    /// </summary>
    public sealed class NlsNodeListReport
    {
        public byte NumberOfEntries;
        public List<NlsNodeEntry> Entries = new List<NlsNodeEntry>();
        /// <summary>Reserved bits 6..4 of the first byte of each entry.</summary>
        public List<byte> EntryReservedBits = new List<byte>();
        public ushort NextNodeId;
        /// <summary>Reserved bits 7..4 of the Next NLS Node ID field.</summary>
        public byte NextReservedBits;
        public bool LengthValid;
    }

    /// <summary>
    /// Encoding of the NLS Node List Get and Report Commands (Security 2 Command Class, version 2).
    /// Node IDs are 12 bit, most significant bits first, so Long Range Node IDs fit.
    /// </summary>
    public static class NlsNodeListCodec
    {
        public const int HeaderLength = 3;   // Command Class, Command, Number of entries
        public const int EntryLength = 3;    // NLS state | Reserved | Node ID MSB, Node ID LSB, Granted keys
        public const int NextIdLength = 2;   // Reserved | Next NLS Node ID MSB, Next NLS Node ID LSB

        /// <summary>
        /// CC:009F.02.0F.11.003, CC:009F.02.0F.11.006
        /// </summary>
        public static byte[] BuildGet(ushort startNodeId)
        {
            return new byte[]
            {
                COMMAND_CLASS_SECURITY_2_V2.ID,
                COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_GET.ID,
                (byte)((startNodeId >> 8) & 0x0F),
                (byte)startNodeId
            };
        }

        /// <summary>
        /// Builds the report a SIS sends for the requested Start Node ID.
        /// </summary>
        /// <param name="nodes">All nodes of the network with their NLS state and granted keys.</param>
        /// <param name="startNodeId">Requested Start Node ID.</param>
        /// <param name="maxCommandLength">Maximum length of the unencrypted command.</param>
        public static byte[] BuildReport(IReadOnlyList<NlsNodeEntry> nodes, ushort startNodeId, int maxCommandLength)
        {
            var ordered = (nodes ?? new List<NlsNodeEntry>()).OrderBy(n => n.NodeId).ToList();
            var selected = new List<NlsNodeEntry>();

            // CC:009F.02.0F.11.004: an existing Start Node ID is the first entry.
            var start = startNodeId == 0 ? null : ordered.FirstOrDefault(n => n.NodeId == startNodeId);
            if (start != null)
            {
                selected.Add(start);
            }

            // CC:009F.02.0F.11.005, CC:009F.02.10.11.006: otherwise and after the first entry only NLS enabled nodes.
            var candidates = ordered.Where(n => n.NodeId > startNodeId && n.NlsState == 1).ToList();
            if (startNodeId == 0)
            {
                candidates = ordered.Where(n => n.NlsState == 1).ToList();
            }

            // CC:009F.02.10.11.005: as many entries as the frame permits, at least one.
            int capacity = Math.Max(1, (maxCommandLength - HeaderLength - NextIdLength) / EntryLength);
            int index = 0;
            while (selected.Count < capacity && index < candidates.Count)
            {
                selected.Add(candidates[index]);
                index++;
            }

            // CC:009F.02.10.11.00D, CC:009F.02.10.11.00E
            ushort lastId = selected.Count > 0 ? selected[selected.Count - 1].NodeId : startNodeId;
            var next = ordered.FirstOrDefault(n => n.NodeId > lastId && n.NlsState == 1);
            ushort nextId = next != null ? next.NodeId : (ushort)0;

            var bytes = new List<byte>
            {
                COMMAND_CLASS_SECURITY_2_V2.ID,
                COMMAND_CLASS_SECURITY_2_V2.NLS_NODE_LIST_REPORT.ID,
                (byte)selected.Count // CC:009F.02.10.11.003, CC:009F.02.10.11.004
            };
            foreach (var entry in selected)
            {
                // CC:009F.02.10.11.007..00B: NLS state in bit 7, reserved 0, 12 bit Node ID MSB first.
                bytes.Add((byte)(((entry.NlsState & 0x01) << 7) | ((entry.NodeId >> 8) & 0x0F)));
                bytes.Add((byte)entry.NodeId);
                bytes.Add(entry.GrantedKeys);
            }
            // CC:009F.02.10.11.00C, CC:009F.02.10.11.00F
            bytes.Add((byte)((nextId >> 8) & 0x0F));
            bytes.Add((byte)nextId);
            return bytes.ToArray();
        }

        public static NlsNodeListReport ParseReport(byte[] command)
        {
            var report = new NlsNodeListReport();
            if (command == null || command.Length < HeaderLength + NextIdLength)
            {
                return report;
            }

            report.NumberOfEntries = command[2];
            int expectedLength = HeaderLength + report.NumberOfEntries * EntryLength + NextIdLength;
            if (command.Length < expectedLength)
            {
                return report;
            }

            int offset = HeaderLength;
            for (int i = 0; i < report.NumberOfEntries; i++)
            {
                byte first = command[offset];
                report.Entries.Add(new NlsNodeEntry
                {
                    NlsState = (byte)(first >> 7),
                    NodeId = (ushort)(((first & 0x0F) << 8) | command[offset + 1]),
                    GrantedKeys = command[offset + 2]
                });
                report.EntryReservedBits.Add((byte)((first >> 4) & 0x07));
                offset += EntryLength;
            }

            report.NextReservedBits = (byte)(command[offset] >> 4);
            report.NextNodeId = (ushort)(((command[offset] & 0x0F) << 8) | command[offset + 1]);
            report.LengthValid = true;
            return report;
        }

        /// <summary>
        /// Requests reports from the SIS and follows the Next NLS Node ID until it is 0.
        /// </summary>
        /// <param name="requestReport">Sends NLS Node List Get for the given Start Node ID and returns the received report, or null.</param>
        /// <param name="stopReason">end, timeout, length, loop or rounds</param>
        public static List<NlsNodeListReport> Walk(Func<ushort, byte[]> requestReport, ushort startNodeId, int maxRounds, out string stopReason)
        {
            var reports = new List<NlsNodeListReport>();
            var requested = new HashSet<ushort>();
            ushort start = startNodeId;
            for (int round = 0; round < maxRounds; round++)
            {
                requested.Add(start);
                byte[] command = requestReport(start);
                if (command == null)
                {
                    stopReason = "timeout";
                    return reports;
                }

                var report = ParseReport(command);
                if (!report.LengthValid)
                {
                    stopReason = "length";
                    return reports;
                }
                reports.Add(report);

                if (report.NextNodeId == 0)
                {
                    stopReason = "end";
                    return reports;
                }
                if (requested.Contains(report.NextNodeId))
                {
                    stopReason = "loop";
                    return reports;
                }
                start = report.NextNodeId;
            }
            stopReason = "rounds";
            return reports;
        }
    }
}
