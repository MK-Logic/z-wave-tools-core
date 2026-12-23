// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
using System;
using System.Collections.Generic;
using System.Linq;

namespace ZWave.Devices
{
    /// <summary>
    /// NLS information of one node as a SIS or Primary Controller keeps it (Security 2 Command Class, version 2).
    /// </summary>
    public sealed class NlsNodeEntry
    {
        public ushort NodeId;
        public byte NlsState;
        public byte GrantedKeys;
    }

    /// <summary>
    /// The nodes a controller knows with their NLS state and granted keys. Source of the NLS Node List Report.
    /// </summary>
    public sealed class NlsNodeRegistry
    {
        readonly object _lock = new object();
        readonly SortedDictionary<ushort, NlsNodeEntry> _entries = new SortedDictionary<ushort, NlsNodeEntry>();

        public void Set(ushort nodeId, byte nlsState, byte grantedKeys)
        {
            if (nodeId == 0)
            {
                return;
            }
            lock (_lock)
            {
                _entries[nodeId] = new NlsNodeEntry { NodeId = nodeId, NlsState = nlsState, GrantedKeys = grantedKeys };
            }
        }

        public void SetState(ushort nodeId, byte nlsState)
        {
            lock (_lock)
            {
                if (_entries.TryGetValue(nodeId, out var entry))
                {
                    entry.NlsState = nlsState;
                }
            }
        }

        public bool Remove(ushort nodeId)
        {
            lock (_lock)
            {
                return _entries.Remove(nodeId);
            }
        }

        public void Clear()
        {
            lock (_lock)
            {
                _entries.Clear();
            }
        }

        public NlsNodeEntry Get(ushort nodeId)
        {
            lock (_lock)
            {
                return _entries.TryGetValue(nodeId, out var entry)
                    ? new NlsNodeEntry { NodeId = entry.NodeId, NlsState = entry.NlsState, GrantedKeys = entry.GrantedKeys }
                    : null;
            }
        }

        /// <summary>
        /// Copy of all entries in ascending Node ID order.
        /// </summary>
        public IReadOnlyList<NlsNodeEntry> Snapshot()
        {
            lock (_lock)
            {
                return _entries.Values
                    .Select(e => new NlsNodeEntry { NodeId = e.NodeId, NlsState = e.NlsState, GrantedKeys = e.GrantedKeys })
                    .ToList();
            }
        }
    }

    /// <summary>
    /// Network Layer Security state of an emulated node (Security 2 Command Class, version 2).
    /// Only a node set up with S2 version 2 is <see cref="NlsCapable"/>; without it nothing here changes the behaviour of the node.
    /// </summary>
    public sealed class NlsContext
    {
        readonly object _lock = new object();
        bool _nlsCapable;

        public NlsNodeRegistry Registry { get; } = new NlsNodeRegistry();

        /// <summary>
        /// NLS protocol traffic of the host (Request Protocol CC Encryption, received protocol commands).
        /// </summary>
        public NlsProtocolTrace Trace { get; } = new NlsProtocolTrace();

        /// <summary>
        /// Own NLS State, 0 or 1.
        /// </summary>
        public byte OwnNlsState { get; private set; }

        /// <summary>
        /// The node started its network (Primary Controller) or got the SIS role. Tracked by events, because the
        /// controller capabilities are not read again after every network change.
        /// </summary>
        public bool IsSisOrPrimary { get; private set; }

        public ushort OwnNodeId { get; set; }

        /// <summary>
        /// Keys of the own node. Read when needed, because the enabled Security Classes can change after NLS has been enabled.
        /// </summary>
        public Func<byte> OwnGrantedKeysSource { get; set; }

        public byte OwnGrantedKeys
        {
            get { return OwnGrantedKeysSource != null ? OwnGrantedKeysSource() : (byte)0; }
        }

        /// <summary>
        /// Test override: the controller does not send NLS State Set after S2 bootstrapping.
        /// </summary>
        public bool TestSuppressNlsAutoEnable { get; set; }

        /// <summary>
        /// Test override: the joining node leaves KEX Report bit 3 (NLS Support) clear although it supports NLS.
        /// </summary>
        public bool TestSuppressJoiningNlsSupport { get; set; }

        /// <summary>
        /// Maximum payload of a Z-Wave frame in the classic network, used for the NLS Node List Report.
        /// Set by the application from the Serial API; 46 is the smallest classic value.
        /// </summary>
        public int MaxPayloadClassic { get; set; } = 46;

        /// <summary>
        /// Maximum payload of a Z-Wave Long Range frame, used for the NLS Node List Report to a Long Range node.
        /// </summary>
        public int MaxPayloadLongRange { get; set; } = 46;

        /// <summary>
        /// The Z-Wave module supports the NLS Serial API (Enable Node NLS 0x6A, Controller Node Send Protocol Data 0xAC).
        /// Without it protocol commands are not NLS encrypted by the module.
        /// </summary>
        public bool FirmwareSupportsNls { get; set; }

        /// <summary>
        /// The own NLS State changed from 0 to 1.
        /// </summary>
        public event Action OwnEnabled;

        /// <summary>
        /// The NLS State of another node changed from 0 to 1 (or the node became known with NLS enabled).
        /// </summary>
        public event Action<ushort> NodeEnabled;

        /// <summary>
        /// The module wanted to answer a protocol command of an NLS-enabled node that the host has not received securely.
        /// Parameters are the Node ID and the command the module wanted to answer.
        /// </summary>
        public event Action<ushort, byte> InsecureRequestRefused;

        public void OnInsecureRequestRefused(ushort nodeId, byte requestCommand)
        {
            InsecureRequestRefused?.Invoke(nodeId, requestCommand);
        }

        /// <summary>
        /// The node supports Security 2 Command Class, version 2 and therefore NLS (CC:009F.02.00.11.002).
        /// Turning it on for a node that already runs its own network enables NLS for itself (CC:009F.02.00.11.025).
        /// </summary>
        public bool NlsCapable
        {
            get { return _nlsCapable; }
            set
            {
                bool enabled = false;
                lock (_lock)
                {
                    if (_nlsCapable == value)
                    {
                        return;
                    }
                    _nlsCapable = value;
                    if (value)
                    {
                        if (IsSisOrPrimary)
                        {
                            enabled = EnableOwnNls();
                        }
                    }
                    else
                    {
                        OwnNlsState = 0;
                        Registry.Clear();
                    }
                }
                RaiseOwnEnabled(enabled);
            }
        }

        /// <summary>
        /// The joining KEX Report sets 'NLS Support' (CC:009F.02.05.11.004).
        /// </summary>
        public bool AdvertiseNlsSupportInKex
        {
            get { return NlsCapable && !TestSuppressJoiningNlsSupport; }
        }

        /// <summary>
        /// NLS State Set received. Only the value 1 enables NLS, every other value is reserved and NLS can never
        /// be disabled while included (CC:009F.02.13.11.002, CC:009F.02.00.11.019).
        /// </summary>
        /// <returns>true if the own state changed</returns>
        public bool HandleStateSet(byte value)
        {
            lock (_lock)
            {
                if (value != 1 || OwnNlsState == 1)
                {
                    return false;
                }
                EnableOwnNls();
            }
            RaiseOwnEnabled(true);
            return true;
        }

        /// <summary>
        /// The node left its network (exclusion, reset to default) and runs on its own again (CC:009F.02.00.11.024).
        /// A controller then is the Primary Controller of its new network and enables NLS for itself (CC:009F.02.00.11.025).
        /// </summary>
        public void OnNetworkReset(bool isController)
        {
            bool enabled = false;
            lock (_lock)
            {
                OwnNlsState = 0;
                Registry.Clear();
                IsSisOrPrimary = isController;
                if (isController && NlsCapable)
                {
                    enabled = EnableOwnNls();
                }
            }
            RaiseOwnEnabled(enabled);
        }

        /// <summary>
        /// The node joined a network. NLS stays disabled until the SIS or Primary Controller enables it (CC:009F.02.00.11.024).
        /// </summary>
        public void OnJoinedNetwork()
        {
            lock (_lock)
            {
                OwnNlsState = 0;
                Registry.Clear();
                IsSisOrPrimary = false;
            }
        }

        /// <summary>
        /// The controller got the SIS role (CC:009F.02.00.11.025).
        /// </summary>
        public void OnBecameSis()
        {
            bool enabled = false;
            lock (_lock)
            {
                IsSisOrPrimary = true;
                if (NlsCapable)
                {
                    enabled = EnableOwnNls();
                }
            }
            RaiseOwnEnabled(enabled);
        }

        /// <summary>
        /// Sets the role the controller has in its network, for instance after the application has read it from the module.
        /// A SIS or Primary Controller enables NLS for itself (CC:009F.02.00.11.025). Losing the role keeps the own NLS State,
        /// because NLS cannot be disabled while the node is included (CC:009F.02.00.11.019).
        /// </summary>
        public void SetRole(bool isSisOrPrimary)
        {
            if (isSisOrPrimary)
            {
                OnBecameSis();
                return;
            }
            lock (_lock)
            {
                IsSisOrPrimary = false;
            }
        }

        /// <summary>
        /// A SIS or Primary Controller with NLS enabled enables NLS on a joining node that set 'NLS Support'
        /// (CC:009F.02.00.11.023, CC:009F.02.00.11.017).
        /// </summary>
        public bool ShouldEnableJoiningNode(bool joinerAdvertisesNls)
        {
            return joinerAdvertisesNls && NlsCapable && IsSisOrPrimary && OwnNlsState == 1 && !TestSuppressNlsAutoEnable;
        }

        public void OnNodeBootstrapped(ushort nodeId, byte grantedKeys, bool joinerAdvertisesNls)
        {
            Registry.Set(nodeId, 0, grantedKeys);
        }

        /// <summary>
        /// A known node has NLS enabled (NLS State Set confirmed by NLS State Get).
        /// </summary>
        public void OnNodeNlsEnabled(ushort nodeId)
        {
            var entry = Registry.Get(nodeId);
            if (entry == null || entry.NlsState == 1)
            {
                return;
            }
            Registry.SetState(nodeId, 1);
            NodeEnabled?.Invoke(nodeId);
        }

        /// <summary>
        /// A node has NLS enabled, also if it is not known yet (Get NLS Nodes from the module NVM, received NLS State Report).
        /// </summary>
        public void OnNodeNlsEnabled(ushort nodeId, byte grantedKeysIfUnknown)
        {
            if (nodeId == 0)
            {
                return;
            }
            var entry = Registry.Get(nodeId);
            if (entry != null && entry.NlsState == 1)
            {
                return;
            }
            Registry.Set(nodeId, 1, entry != null ? entry.GrantedKeys : grantedKeysIfUnknown);
            NodeEnabled?.Invoke(nodeId);
        }

        /// <summary>
        /// The module NVM lists the node as NLS enabled (Get NLS Nodes, 0xC0). No event, the module knows it already.
        /// </summary>
        public void OnFirmwareNodeNlsEnabled(ushort nodeId, byte grantedKeysIfUnknown)
        {
            if (nodeId == 0)
            {
                return;
            }
            var entry = Registry.Get(nodeId);
            Registry.Set(nodeId, 1, entry != null ? entry.GrantedKeys : grantedKeysIfUnknown);
        }

        /// <summary>
        /// The module NVM lists the own node as NLS enabled (Get NLS Nodes, 0xC0). No event, the module knows it already.
        /// </summary>
        public void OnFirmwareOwnNlsEnabled()
        {
            lock (_lock)
            {
                EnableOwnNls();
            }
        }

        public void OnNodeRemoved(ushort nodeId)
        {
            Registry.Remove(nodeId);
        }

        /// <summary>
        /// Test override of the own state. Accepts 0 and 1 only.
        /// </summary>
        public void SetOwnStateForTest(byte state)
        {
            if (state > 1)
            {
                return;
            }
            lock (_lock)
            {
                OwnNlsState = state;
                if (OwnNodeId > 0)
                {
                    Registry.Set(OwnNodeId, state, OwnGrantedKeys);
                }
            }
        }

        public void ClearTestOverrides()
        {
            TestSuppressNlsAutoEnable = false;
            TestSuppressJoiningNlsSupport = false;
        }

        /// <returns>true if the own state changed from 0 to 1</returns>
        bool EnableOwnNls()
        {
            bool changed = OwnNlsState != 1;
            OwnNlsState = 1;
            if (OwnNodeId > 0)
            {
                Registry.Set(OwnNodeId, 1, OwnGrantedKeys);
            }
            return changed;
        }

        void RaiseOwnEnabled(bool enabled)
        {
            if (enabled)
            {
                OwnEnabled?.Invoke();
            }
        }
    }
}
