// SPDX-License-Identifier: BSD-3-Clause
// SPDX-FileCopyrightText: Z-Wave Alliance <https://z-wavealliance.org>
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
        /// Own NLS State, 0 or 1.
        /// </summary>
        public byte OwnNlsState { get; private set; }

        /// <summary>
        /// The node started its network (Primary Controller) or got the SIS role. Tracked by events, because the
        /// controller capabilities are not read again after every network change.
        /// </summary>
        public bool IsSisOrPrimary { get; private set; }

        public ushort OwnNodeId { get; set; }

        public byte OwnGrantedKeys { get; set; }

        /// <summary>
        /// Test override: the controller does not send NLS State Set after S2 bootstrapping.
        /// </summary>
        public bool TestSuppressNlsAutoEnable { get; set; }

        /// <summary>
        /// Test override: the joining node leaves KEX Report bit 3 (NLS Support) clear although it supports NLS.
        /// </summary>
        public bool TestSuppressJoiningNlsSupport { get; set; }

        /// <summary>
        /// The node supports Security 2 Command Class, version 2 and therefore NLS (CC:009F.02.00.11.002).
        /// Turning it on for a node that already runs its own network enables NLS for itself (CC:009F.02.00.11.025).
        /// </summary>
        public bool NlsCapable
        {
            get { return _nlsCapable; }
            set
            {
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
                            EnableOwnNls();
                        }
                    }
                    else
                    {
                        OwnNlsState = 0;
                        Registry.Clear();
                    }
                }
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
                return true;
            }
        }

        /// <summary>
        /// The node left its network (exclusion, reset to default) and runs on its own again (CC:009F.02.00.11.024).
        /// A controller then is the Primary Controller of its new network and enables NLS for itself (CC:009F.02.00.11.025).
        /// </summary>
        public void OnNetworkReset(bool isController)
        {
            lock (_lock)
            {
                OwnNlsState = 0;
                Registry.Clear();
                IsSisOrPrimary = isController;
                if (isController && NlsCapable)
                {
                    EnableOwnNls();
                }
            }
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
            lock (_lock)
            {
                IsSisOrPrimary = true;
                if (NlsCapable)
                {
                    EnableOwnNls();
                }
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

        public void OnNodeNlsEnabled(ushort nodeId)
        {
            Registry.SetState(nodeId, 1);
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

        void EnableOwnNls()
        {
            OwnNlsState = 1;
            if (OwnNodeId > 0)
            {
                Registry.Set(OwnNodeId, 1, OwnGrantedKeys);
            }
        }
    }
}
