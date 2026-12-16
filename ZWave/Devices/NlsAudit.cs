// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System.Collections.Generic;
using System.Linq;

namespace ZWave.Devices
{
    /// <summary>
    /// A frame captured on air (Zniffer). Payload is the decrypted payload of a secure frame, null if it could not be decrypted.
    /// </summary>
    public sealed class NlsAirFrame
    {
        public ushort SrcNodeId { get; set; }
        public ushort DstNodeId { get; set; }
        public bool IsSecure { get; set; }
        public byte[] Payload { get; set; }
    }

    public sealed class NlsAuditResult
    {
        public string Req { get; set; }
        /// <summary>A relevant command of the DUT was observed.</summary>
        public bool Evaluated { get; set; }
        public bool Passed { get; set; }
        public string Text { get; set; }
    }

    /// <summary>
    /// Checks the protocol commands sent by a DUT against the NLS coverage tables, from the host trace and the Zniffer capture.
    /// </summary>
    public static class NlsAudit
    {
        public const string ReqSupervised = "CC:009F.02.00.11.010";
        public const string ReqNever = "CC:009F.02.00.11.013";
        public const string ReqNeverLongRange = "CC:009F.02.00.11.016";

        const byte SupervisionCommandClass = 0x6C;
        const byte SupervisionGet = 0x01;

        public static IReadOnlyList<NlsAuditResult> Evaluate(IReadOnlyList<NlsTraceEntry> trace, IReadOnlyList<NlsAirFrame> air,
            ushort dutNodeId, bool isLongRange)
        {
            var received = (trace ?? new NlsTraceEntry[0])
                .Where(e => e != null && e.Kind == NlsTraceKind.Received && e.NodeId == dutNodeId && e.Payload != null)
                .ToList();
            var fromDut = (air ?? new NlsAirFrame[0])
                .Where(f => f != null && f.SrcNodeId == dutNodeId && f.Payload != null)
                .ToList();
            return new[]
            {
                EvaluateNever(received, fromDut, isLongRange),
                EvaluateSupervised(received, fromDut)
            };
        }

        static NlsAuditResult EvaluateNever(List<NlsTraceEntry> received, List<NlsAirFrame> fromDut, bool isLongRange)
        {
            var result = new NlsAuditResult { Req = isLongRange ? ReqNeverLongRange : ReqNever };
            int unsecure = 0;
            var violations = new List<string>();
            foreach (var e in received)
            {
                var c = NlsCoverage.Lookup(e.Payload);
                if (IsNeverInScope(c, isLongRange))
                {
                    violations.Add(string.Format("{0} received in {1}", c.Name, e.Scheme));
                }
            }
            foreach (var f in fromDut)
            {
                var c = NlsCoverage.Lookup(Unwrap(f.Payload, out bool _));
                if (!IsNeverInScope(c, isLongRange))
                {
                    continue;
                }
                if (f.IsSecure)
                {
                    violations.Add(string.Format("{0} sent securely on air", c.Name));
                }
                else
                {
                    unsecure++;
                }
            }
            result.Evaluated = unsecure + violations.Count > 0;
            result.Passed = result.Evaluated && violations.Count == 0;
            if (!result.Evaluated)
            {
                result.Text = "No NEVER covered network layer command of the DUT observed.";
            }
            else if (result.Passed)
            {
                result.Text = string.Format("{0} NEVER covered network layer command(s) of the DUT, all non-secure.", unsecure);
            }
            else
            {
                result.Text = "NEVER covered network layer command(s) used securely by the DUT: " + string.Join("; ", violations.Distinct());
            }
            return result;
        }

        static NlsAuditResult EvaluateSupervised(List<NlsTraceEntry> received, List<NlsAirFrame> fromDut)
        {
            var result = new NlsAuditResult { Req = ReqSupervised };
            int ok = 0;
            var violations = new List<string>();
            foreach (var e in received)
            {
                var c = NlsCoverage.Lookup(e.Payload);
                if (!c.Supervised)
                {
                    continue;
                }
                if (e.Supervised)
                {
                    ok++;
                }
                else
                {
                    violations.Add(string.Format("{0} received without Supervision", c.Name));
                }
            }
            foreach (var f in fromDut.Where(x => x.IsSecure))
            {
                var c = NlsCoverage.Lookup(Unwrap(f.Payload, out bool supervised));
                if (!c.Supervised)
                {
                    continue;
                }
                if (supervised)
                {
                    ok++;
                }
                else
                {
                    violations.Add(string.Format("{0} sent securely without Supervision", c.Name));
                }
            }
            result.Evaluated = ok + violations.Count > 0;
            result.Passed = result.Evaluated && violations.Count == 0;
            if (!result.Evaluated)
            {
                result.Text = "No secure network layer command marked 'Supervised' of the DUT observed.";
            }
            else if (result.Passed)
            {
                result.Text = string.Format("{0} secure network layer command(s) marked 'Supervised' of the DUT, all Supervision encapsulated.", ok);
            }
            else
            {
                result.Text = "Secure network layer command(s) marked 'Supervised' without Supervision: " + string.Join("; ", violations.Distinct());
            }
            return result;
        }

        static bool IsNeverInScope(NlsCoverageEntry c, bool isLongRange)
        {
            return c.Kind == NlsCoverageKind.Never && c.LongRange == isLongRange;
        }

        /// <summary>
        /// Payload of a Supervision Get, or the payload itself.
        /// </summary>
        static byte[] Unwrap(byte[] payload, out bool supervised)
        {
            supervised = false;
            if (payload != null && payload.Length >= 4 && payload[0] == SupervisionCommandClass && payload[1] == SupervisionGet)
            {
                int length = System.Math.Min(payload[3], payload.Length - 4);
                var inner = new byte[length];
                System.Array.Copy(payload, 4, inner, 0, length);
                supervised = true;
                return inner;
            }
            return payload;
        }
    }
}
