// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System;
using Utils;
using ZWave.BasicApplication.Enums;
using ZWave.BasicApplication.Operations;
using ZWave.Devices;

namespace ZWave.BasicApplication.Devices
{
    /// <summary>
    /// Keeps the NLS state in the module NVM in step with the NlsContext of the host: every node that gets NLS enabled
    /// on the host (own node or another node) is given to the module with Enable Node NLS (0x6A), if the module supports it.
    /// </summary>
    public sealed class NlsFirmwareSync : IDisposable
    {
        readonly Action<ActionBase> _executeAsync;
        NetworkViewPoint _network;

        public NlsFirmwareSync(NetworkViewPoint network, Action<ActionBase> executeAsync)
        {
            _executeAsync = executeAsync;
            Attach(network);
        }

        /// <summary>
        /// Follows the NlsContext of another network view (the device got a new NetworkViewPoint).
        /// </summary>
        public void Attach(NetworkViewPoint network)
        {
            Detach();
            _network = network;
            if (_network != null)
            {
                _network.Nls.OwnEnabled += OnOwnEnabled;
                _network.Nls.NodeEnabled += OnNodeEnabled;
            }
        }

        public void Dispose()
        {
            Detach();
        }

        void Detach()
        {
            if (_network != null)
            {
                _network.Nls.OwnEnabled -= OnOwnEnabled;
                _network.Nls.NodeEnabled -= OnNodeEnabled;
                _network = null;
            }
        }

        void OnOwnEnabled()
        {
            var network = _network;
            if (network != null)
            {
                Enable(network, network.NodeTag.Id);
            }
        }

        void OnNodeEnabled(ushort nodeId)
        {
            var network = _network;
            if (network != null)
            {
                Enable(network, nodeId);
            }
        }

        void Enable(NetworkViewPoint network, ushort nodeId)
        {
            if (nodeId == 0 || _executeAsync == null || !IsSupported(network))
            {
                return;
            }
            "NLS: Enable Node NLS (0x6A) for node {0}"._DLOG(nodeId);
            _executeAsync(new EnableNodeNlsOperation(network, new NodeTag(nodeId)));
        }

        static bool IsSupported(NetworkViewPoint network)
        {
            var supported = network.SupportedSerialApiCommands;
            byte cmd = (byte)CommandTypes.CmdZWaveEnableNodeNls;
            return supported != null && cmd < supported.Length && supported[cmd];
        }
    }
}
