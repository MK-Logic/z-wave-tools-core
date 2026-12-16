// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System;
using System.Collections.Generic;
using ZWave.Enums;

namespace ZWave.Devices
{
    public enum NlsTraceKind
    {
        /// <summary>The module asked the host to encrypt a protocol command (Request Protocol CC Encryption, 0x6C).</summary>
        EncryptRequest,
        /// <summary>The encrypted protocol command has been sent (Controller Node Send Protocol Data, 0xAC) or failed.</summary>
        EncryptResult,
        /// <summary>The host decrypted a protocol command received in S2.</summary>
        Received
    }

    public sealed class NlsTraceEntry
    {
        public NlsTraceKind Kind { get; set; }
        /// <summary>Destination for EncryptRequest and EncryptResult, source for Received.</summary>
        public ushort NodeId { get; set; }
        public SecuritySchemes Scheme { get; set; }
        /// <summary>Protocol payload without Supervision encapsulation.</summary>
        public byte[] Payload { get; set; }
        public bool Supervised { get; set; }
        public byte TxStatus { get; set; }
        /// <summary>Received: given to the module (Transfer Protocol CC, 0x69); false if dropped.</summary>
        public bool Transferred { get; set; }
        public DateTime Time { get; set; }
    }

    /// <summary>
    /// Thread safe ring buffer of the NLS protocol traffic of the host.
    /// </summary>
    public sealed class NlsProtocolTrace
    {
        public const int Capacity = 512;

        readonly object _lock = new object();
        readonly Queue<NlsTraceEntry> _entries = new Queue<NlsTraceEntry>();

        public void Add(NlsTraceEntry entry)
        {
            if (entry == null)
            {
                return;
            }
            if (entry.Time == default(DateTime))
            {
                entry.Time = DateTime.Now;
            }
            lock (_lock)
            {
                while (_entries.Count >= Capacity)
                {
                    _entries.Dequeue();
                }
                _entries.Enqueue(entry);
            }
        }

        public IReadOnlyList<NlsTraceEntry> Snapshot()
        {
            lock (_lock)
            {
                return _entries.ToArray();
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
            }
        }
    }
}
