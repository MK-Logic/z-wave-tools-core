// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections.Generic;

namespace ZWave.Devices
{
    public enum NlsCoverageKind
    {
        /// <summary>Not listed in the NLS coverage tables.</summary>
        Unknown,
        /// <summary>Table 4.22: always covered by NLS.</summary>
        Always,
        /// <summary>Table 4.23: covered by NLS after secure bootstrapping.</summary>
        AfterBootstrap,
        /// <summary>Tables 4.24 and 4.26: always available non-securely (CC:009F.02.00.11.011, CC:009F.02.00.11.014).</summary>
        NotCovered,
        /// <summary>Tables 4.25 and 4.27: always used non-securely (CC:009F.02.00.11.013, CC:009F.02.00.11.016).</summary>
        Never
    }

    public sealed class NlsCoverageEntry
    {
        public byte CommandClass { get; set; }
        public byte Command { get; set; }
        public NlsCoverageKind Kind { get; set; }
        /// <summary>Sent securely, the command MUST be Supervision encapsulated (CC:009F.02.00.11.010).</summary>
        public bool Supervised { get; set; }
        /// <summary>Z-Wave Long Range Command Class (0x04).</summary>
        public bool LongRange { get; set; }
        public string Name { get; set; }
    }

    /// <summary>
    /// Network layer commands covered by NLS, Security 2 Command Class version 2, tables 4.22 to 4.27.
    /// </summary>
    public static class NlsCoverage
    {
        public const byte NoOperationCommandClass = 0x00;
        public const byte ProtocolCommandClass = 0x01;
        public const byte LongRangeCommandClass = 0x04;

        static readonly List<NlsCoverageEntry> _all = new List<NlsCoverageEntry>();
        static readonly Dictionary<int, NlsCoverageEntry> _byKey = new Dictionary<int, NlsCoverageEntry>();

        static NlsCoverage()
        {
            // Table 4.22
            Add(ProtocolCommandClass, 0x0C, NlsCoverageKind.Always, true, "Assign Return Route");
            Add(ProtocolCommandClass, 0x0D, NlsCoverageKind.Always, true, "New Node Registered");
            Add(ProtocolCommandClass, 0x0E, NlsCoverageKind.Always, true, "New Range Registered");
            Add(ProtocolCommandClass, 0x10, NlsCoverageKind.Always, false, "Automatic Controller Update Start");
            Add(ProtocolCommandClass, 0x12, NlsCoverageKind.Always, false, "Set SUC");
            Add(ProtocolCommandClass, 0x13, NlsCoverageKind.Always, false, "Set SUC ACK");
            Add(ProtocolCommandClass, 0x15, NlsCoverageKind.Always, false, "Static Route Request");
            Add(ProtocolCommandClass, 0x19, NlsCoverageKind.Always, false, "Reserve Node IDs");
            Add(ProtocolCommandClass, 0x1A, NlsCoverageKind.Always, false, "Reserved IDs");
            Add(ProtocolCommandClass, 0x1F, NlsCoverageKind.Always, false, "Nodes Exist");
            Add(ProtocolCommandClass, 0x20, NlsCoverageKind.Always, false, "Nodes Exist Reply");
            Add(ProtocolCommandClass, 0x24, NlsCoverageKind.Always, true, "Assign Return Route Priority");
            Add(ProtocolCommandClass, 0x25, NlsCoverageKind.Always, true, "Assign SUC Return Route Priority");
            // Table 4.23
            Add(ProtocolCommandClass, 0x04, NlsCoverageKind.AfterBootstrap, true, "Find Nodes in Range");
            Add(ProtocolCommandClass, 0x05, NlsCoverageKind.AfterBootstrap, false, "Get Nodes in Range");
            Add(ProtocolCommandClass, 0x06, NlsCoverageKind.AfterBootstrap, false, "Range Info");
            Add(ProtocolCommandClass, 0x07, NlsCoverageKind.AfterBootstrap, false, "Command Complete");
            Add(ProtocolCommandClass, 0x09, NlsCoverageKind.AfterBootstrap, true, "Transfer Node Information");
            Add(ProtocolCommandClass, 0x0A, NlsCoverageKind.AfterBootstrap, true, "Transfer Range Information");
            Add(ProtocolCommandClass, 0x0B, NlsCoverageKind.AfterBootstrap, false, "Transfer End");
            Add(ProtocolCommandClass, 0x0F, NlsCoverageKind.AfterBootstrap, true, "Transfer New Primary Controller Complete");
            Add(ProtocolCommandClass, 0x11, NlsCoverageKind.AfterBootstrap, false, "SUC Node ID");
            Add(ProtocolCommandClass, 0x14, NlsCoverageKind.AfterBootstrap, true, "Assign SUC Return Route");
            // Table 4.24
            Add(ProtocolCommandClass, 0x01, NlsCoverageKind.NotCovered, false, "Node Information Frame");
            Add(ProtocolCommandClass, 0x02, NlsCoverageKind.NotCovered, false, "Request Node Information Frame");
            // Table 4.25
            Add(NoOperationCommandClass, 0x00, NlsCoverageKind.Never, false, "No Operation");
            Add(ProtocolCommandClass, 0x03, NlsCoverageKind.Never, false, "Assign IDs");
            Add(ProtocolCommandClass, 0x08, NlsCoverageKind.Never, false, "Transfer Presentation");
            Add(ProtocolCommandClass, 0x16, NlsCoverageKind.Never, false, "Lost");
            Add(ProtocolCommandClass, 0x17, NlsCoverageKind.Never, false, "Accept Lost");
            Add(ProtocolCommandClass, 0x18, NlsCoverageKind.Never, false, "NOP Power");
            Add(ProtocolCommandClass, 0x22, NlsCoverageKind.Never, false, "Set NWI Mode");
            Add(ProtocolCommandClass, 0x23, NlsCoverageKind.Never, false, "Exclude Request");
            Add(ProtocolCommandClass, 0x26, NlsCoverageKind.Never, false, "SmartStart Included Node Information");
            Add(ProtocolCommandClass, 0x27, NlsCoverageKind.Never, false, "SmartStart Prime");
            Add(ProtocolCommandClass, 0x28, NlsCoverageKind.Never, false, "SmartStart Inclusion Request");
            // Table 4.26
            Add(LongRangeCommandClass, 0x01, NlsCoverageKind.NotCovered, false, "Long Range Node Information Frame");
            Add(LongRangeCommandClass, 0x02, NlsCoverageKind.NotCovered, false, "Long Range Request Node Information Frame");
            // Table 4.27
            Add(LongRangeCommandClass, 0x00, NlsCoverageKind.Never, false, "Long Range No Operation");
            Add(LongRangeCommandClass, 0x03, NlsCoverageKind.Never, false, "Long Range Assign IDs");
            Add(LongRangeCommandClass, 0x23, NlsCoverageKind.Never, false, "Long Range Exclude Request");
            Add(LongRangeCommandClass, 0x26, NlsCoverageKind.Never, false, "Long Range SmartStart Included Node Information");
            Add(LongRangeCommandClass, 0x27, NlsCoverageKind.Never, false, "Long Range SmartStart Prime");
            Add(LongRangeCommandClass, 0x28, NlsCoverageKind.Never, false, "Long Range SmartStart Inclusion Request");
            Add(LongRangeCommandClass, 0x29, NlsCoverageKind.Never, false, "Long Range Exclude Request Confirmation");
            Add(LongRangeCommandClass, 0x2A, NlsCoverageKind.Never, false, "Long Range Non Secure Inclusion Step Complete");
        }

        public static IReadOnlyList<NlsCoverageEntry> All
        {
            get { return _all; }
        }

        /// <summary>
        /// Coverage of a network layer command. The No Operation Command Class has no command, every command byte maps to it.
        /// </summary>
        public static NlsCoverageEntry Lookup(byte commandClass, byte command)
        {
            if (commandClass == NoOperationCommandClass)
            {
                command = 0x00;
            }
            NlsCoverageEntry entry;
            if (_byKey.TryGetValue(Key(commandClass, command), out entry))
            {
                return entry;
            }
            return new NlsCoverageEntry
            {
                CommandClass = commandClass,
                Command = command,
                Kind = NlsCoverageKind.Unknown,
                LongRange = commandClass == LongRangeCommandClass,
                Name = string.Format("Unknown 0x{0:X2} 0x{1:X2}", commandClass, command)
            };
        }

        /// <summary>
        /// Coverage of a network layer payload (Command Class, Command, ...).
        /// </summary>
        public static NlsCoverageEntry Lookup(byte[] payload)
        {
            if (payload == null || payload.Length == 0)
            {
                return new NlsCoverageEntry { Kind = NlsCoverageKind.Unknown, Name = "Empty" };
            }
            if (payload[0] == NoOperationCommandClass)
            {
                return Lookup(NoOperationCommandClass, 0x00);
            }
            if (payload.Length < 2)
            {
                return new NlsCoverageEntry { CommandClass = payload[0], Kind = NlsCoverageKind.Unknown, Name = "Truncated" };
            }
            return Lookup(payload[0], payload[1]);
        }

        static void Add(byte commandClass, byte command, NlsCoverageKind kind, bool supervised, string name)
        {
            var entry = new NlsCoverageEntry
            {
                CommandClass = commandClass,
                Command = command,
                Kind = kind,
                Supervised = supervised,
                LongRange = commandClass == LongRangeCommandClass,
                Name = name
            };
            _all.Add(entry);
            _byKey.Add(Key(commandClass, command), entry);
        }

        static int Key(byte commandClass, byte command)
        {
            return (commandClass << 8) | command;
        }
    }
}
