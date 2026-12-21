using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Live session flags, read by every Harmony patch. Kept separate from <see cref="ApState"/>
    /// because it changes constantly and is never persisted.
    /// </summary>
    internal static class ApRuntime
    {
        /// <summary>
        /// True once the client owns the unlock predicates. While false every patch is a no-op, so
        /// the game plays exactly as vanilla: no AP session, no sidecar, no interference
        /// (DESIGN 16.1). Flipped on by a sidecar that already holds received items, or by a
        /// successful login.
        /// </summary>
        internal static bool Authoritative;

        internal static bool Connected;

        /// <summary>Short human-readable state for the connection window.</summary>
        internal static string Status = "starting up";

        internal static string LastError;
    }

    /// <summary>
    /// The sidecar file, next to <c>Unlocks.save</c> and never inside it (DESIGN 15.1).
    /// <see cref="Received"/> is the only authoritative data: every grant is a pure function of it
    /// (DESIGN 11.6), so a missing or corrupt file is a non-event and a rollback is just deleting
    /// entries from the end of the list.
    /// </summary>
    [Serializable]
    internal sealed class ApSaveData
    {
        public int Version = 1;
        public string Slot = "";

        /// <summary>
        /// The room seed this sidecar belongs to, read from the server at login. Slot names repeat across
        /// campaigns, so this is the only thing that can tell a resumed seed from a new one (row 97).
        /// Empty on a sidecar written before row 97.
        /// </summary>
        public string Seed = "";

        /// <summary>Item names in server order; index == AP item index.</summary>
        public List<string> Received = new List<string>();

        /// <summary>Guilds this seed hands out for free (slot_data), so an offline restart keeps them.</summary>
        public List<string> SeededGuilds = new List<string>();

        /// <summary>Mechanics the seed never sends (slot_data), so an offline restart keeps them.</summary>
        public List<string> FreeMechanics = new List<string>();

        /// <summary>Councillors this seed hands out for free (slot_data), so an offline restart keeps them.</summary>
        public List<string> SeededCouncillors = new List<string>();

        /// <summary>Every item this slot can receive, with counts (slot_data). Display only.</summary>
        public Dictionary<string, int> ItemPool = new Dictionary<string, int>();

        /// <summary>Every location of this slot, by name (from the server at login). Display only.</summary>
        public List<string> AllLocations = new List<string>();

        /// <summary>Locations the server counts as checked, including any collected or released. Display only.</summary>
        public List<string> ServerChecked = new List<string>();

        /// <summary>Filler already handed over, per kind; received beyond this is still owed.</summary>
        public Dictionary<string, int> FillerPaid = new Dictionary<string, int>();

        /// <summary>Seed for the building-tier shuffle (slot_data); 0 means vanilla tiers.</summary>
        public uint BuildingTierSeed;

        /// <summary>Council rumours from slot_data, and how many have been revealed (row 77).</summary>
        public List<RumourData> Rumours = new List<RumourData>();

        /// <summary>Row 89: the bank recharges every this many wins (slot_data; 0 = never), and the wins so far.</summary>
        public int BankRechargeWins;

        /// <summary>Row 96 rumour rate from slot_data.</summary>
        public string RumourRate;
        public int WinsSinceRecharge;

        /// <summary>Order councillors join through the Progressive Council (slot_data, row 86).</summary>
        public List<string> CouncilOrder = new List<string>();

        /// <summary>Which Progressive Council copies are favour packs instead of a councillor (row 109).</summary>
        public List<int> CouncilPackSteps = new List<int>();

        /// <summary>Unlock-chain length of Progressive Council; extra copies bank Council Votes (row 148).</summary>
        public int CouncilChainCopies;

        /// <summary>Unlock-chain length of Progressive Paints; extra copies bank Free Paint gifts (row 149).</summary>
        public int PaintUnlockCopies;

        /// <summary>Active Shop Cache / Council Reward check counts (row 152).</summary>
        public int ShopCacheCount;
        public int CouncilRewardCount;

        /// <summary>The current run's counters as of the game's last save (RunProgress).</summary>
        public RunCounters Run = new RunCounters();
        public int RumoursRevealed;

        /// <summary>What each copy of a major guild's progressive item unlocks, in order (slot_data).</summary>
        public List<string> GuildSteps = new List<string>();

        /// <summary>What each copy of Progressive Neutral unlocks, in order (slot_data).</summary>
        public List<string> NeutralSteps = new List<string>();

        /// <summary>Location names already recorded; persisted before they are sent.</summary>
        public List<string> Checked = new List<string>();
    }

    /// <summary>
    /// Load, de-duplicate and persist the sidecar. Main thread only: the AP worker posts to it
    /// through <c>MainThread.Post</c>.
    /// </summary>
    internal static class ApState
    {
        const string FileName = "ap_state.json";
        const string SaveFileName = "Unlocks.save";

        static readonly HashSet<string> CheckedSet = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> ServerCheckedSet = new HashSet<string>(StringComparer.Ordinal);

        static ApSaveData _data = new ApSaveData();
        static string _filePath;
        static bool _loaded;

        internal static ApSaveData Data
        {
            get
            {
                EnsureLoaded();
                return _data;
            }
        }

        internal static string FilePath
        {
            get
            {
                EnsureLoaded();
                return _filePath;
            }
        }

        internal static int CheckedCount
        {
            get { return CheckedSet.Count; }
        }

        internal static int ReceivedCount
        {
            get { return _data.Received.Count; }
        }

        /// <summary>Every check location in this seed (from the server's catalogue).</summary>
        internal static int TotalLocations
        {
            get { return _data.AllLocations == null ? 0 : _data.AllLocations.Count; }
        }

        /// <summary>Every item this slot can receive (sum of slot_data's item_pool).</summary>
        internal static int TotalItems
        {
            get
            {
                if (_data.ItemPool == null || _data.ItemPool.Count == 0) return 0;
                var total = 0;
                foreach (var count in _data.ItemPool.Values) total += count;
                return total;
            }
        }

        /// <summary>
        /// Position in the current server item stream. Reset on every login; items already applied
        /// from a previous connection are skipped, so reconnecting never double-grants
        /// (DESIGN 11.6 reconciliation).
        /// </summary>
        internal static int StreamPosition;

        static void EnsureLoaded()
        {
            if (!_loaded) Load(null);
        }

        internal static void Load(string configuredSlot)
        {
            _loaded = true;
            _data = new ApSaveData();
            CheckedSet.Clear();
            StreamPosition = 0;

            var directory = ResolveDirectory();
            if (directory == null)
            {
                Log.Warn("could not resolve the Combolands save directory; AP progress will not persist this session.");
                _data.Slot = configuredSlot ?? "";
                return;
            }

            _filePath = System.IO.Path.Combine(directory, FileName);

            try
            {
                if (File.Exists(_filePath))
                {
                    var data = JsonConvert.DeserializeObject<ApSaveData>(File.ReadAllText(_filePath));
                    if (data != null) _data = data;
                    Normalise();
                    ParkOtherCampaign(directory, configuredSlot);
                }
            }
            catch (Exception e)
            {
                Log.Error("could not read " + _filePath + " (" + e.Message + "); starting from empty AP state.");
                _data = new ApSaveData();
                CheckedSet.Clear();
            }

            if (!string.IsNullOrEmpty(configuredSlot)) _data.Slot = configuredSlot;
            Log.Info("AP state: " + _data.Received.Count + " item(s), " + _data.Checked.Count + " check(s) from " + _filePath);
        }

        static void Normalise()
        {
            if (_data.Received == null) _data.Received = new List<string>();
            if (_data.Checked == null) _data.Checked = new List<string>();
            if (_data.SeededGuilds == null) _data.SeededGuilds = new List<string>();
            if (_data.FreeMechanics == null) _data.FreeMechanics = new List<string>();
            if (_data.SeededCouncillors == null) _data.SeededCouncillors = new List<string>();
            if (_data.ItemPool == null) _data.ItemPool = new Dictionary<string, int>();
            if (_data.FillerPaid == null) _data.FillerPaid = new Dictionary<string, int>();
            if (_data.AllLocations == null) _data.AllLocations = new List<string>();
            if (_data.ServerChecked == null) _data.ServerChecked = new List<string>();
            ServerCheckedSet.Clear();
            for (var i = 0; i < _data.ServerChecked.Count; i++) ServerCheckedSet.Add(_data.ServerChecked[i]);
            if (_data.Slot == null) _data.Slot = "";
            if (_data.Seed == null) _data.Seed = "";

            CheckedSet.Clear();
            for (var i = 0; i < _data.Checked.Count; i++)
            {
                var location = _data.Checked[i];
                if (!string.IsNullOrEmpty(location)) CheckedSet.Add(location);
            }
        }

        /// <summary>
        /// A sidecar belongs to one slot. Pointing the client at a different slot must not inherit
        /// the previous campaign's unlocks, so park the old file instead of deleting it.
        /// </summary>
        static void ParkOtherCampaign(string directory, string configuredSlot)
        {
            if (string.IsNullOrEmpty(configuredSlot)) return;
            if (string.IsNullOrEmpty(_data.Slot)) return;
            if (string.Equals(_data.Slot, configuredSlot, StringComparison.Ordinal)) return;

            var parkedName = "ap_state." + Sanitise(_data.Slot) + ".json";
            Log.Warn("AP state belongs to slot '" + _data.Slot + "' but this client is configured for '" +
                     configuredSlot + "'; moving the old file to " + parkedName +
                     " and starting a new campaign.");
            ParkSidecar(directory, parkedName);

            _data = new ApSaveData();
            CheckedSet.Clear();
        }

        /// <summary>Move the sidecar aside under another name, so it is never lost and never inherited.</summary>
        static void ParkSidecar(string directory, string parkedName)
        {
            if (directory == null || string.IsNullOrEmpty(_filePath)) return;

            try
            {
                var parked = System.IO.Path.Combine(directory, parkedName);
                if (File.Exists(parked)) File.Delete(parked);
                File.Move(_filePath, parked);
            }
            catch (Exception e)
            {
                Log.Error("could not park the old sidecar (" + e.Message + "); continuing with empty AP state.");
            }
        }

        /// <summary>
        /// Bind the sidecar to the room's seed, parking it if it belongs to a different one (row 97).
        /// Called on the main thread at login, before any item or check is applied: a slot name is not a
        /// campaign, so reusing one must never donate another seed's checks to this seed.
        /// </summary>
        internal static void AdoptSeed(string seedName)
        {
            EnsureLoaded();
            if (string.IsNullOrEmpty(seedName)) return;

            if (string.IsNullOrEmpty(_data.Seed))
            {
                _data.Seed = seedName;
                Save();
                return;
            }

            if (string.Equals(_data.Seed, seedName, StringComparison.Ordinal)) return;

            var directory = ResolveDirectory();
            var parkedName = "ap_state." + Sanitise(_data.Slot) + "." + Sanitise(_data.Seed) + ".json";
            Log.Warn("AP state belongs to seed '" + _data.Seed + "' but this room is seed '" + seedName +
                     "'; moving the old sidecar to " + parkedName + " and starting this seed clean. Give every " +
                     "seed its own slot name (docs/RUNNING.md 11).");
            ParkSidecar(directory, parkedName);

            var slot = _data.Slot;
            _data = new ApSaveData();
            _data.Slot = slot;
            _data.Seed = seedName;
            CheckedSet.Clear();
            ServerCheckedSet.Clear();
            StreamPosition = 0;
            if (string.IsNullOrEmpty(_filePath) && directory != null)
            {
                _filePath = System.IO.Path.Combine(directory, FileName);
            }
            Save();
        }

        static string Sanitise(string slot)
        {
            var chars = slot.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]) && chars[i] != '-' && chars[i] != '_') chars[i] = '_';
            }
            return new string(chars);
        }

        /// <summary>Directory holding <c>Unlocks.save</c>, or the persistent data root if not found.</summary>
        static string ResolveDirectory()
        {
            string root;
            try
            {
                root = Application.persistentDataPath;
            }
            catch (Exception)
            {
                root = null;
            }

            if (string.IsNullOrEmpty(root)) return null;
            return FindSaveDirectory(root, 0) ?? root;
        }

        static string FindSaveDirectory(string directory, int depth)
        {
            try
            {
                if (File.Exists(System.IO.Path.Combine(directory, SaveFileName))) return directory;
                if (depth >= 2) return null;

                foreach (var subdirectory in Directory.GetDirectories(directory))
                {
                    var found = FindSaveDirectory(subdirectory, depth + 1);
                    if (found != null) return found;
                }
            }
            catch (Exception)
            {
                // Unreadable directory: treat as "not here".
            }
            return null;
        }

        internal static void Save()
        {
            if (string.IsNullOrEmpty(_filePath)) return;

            try
            {
                var json = JsonConvert.SerializeObject(_data, Formatting.Indented);
                var temporary = _filePath + ".tmp";
                File.WriteAllText(temporary, json);
                File.Copy(temporary, _filePath, true);
                File.Delete(temporary);
            }
            catch (Exception e)
            {
                Log.Once("save:" + e.GetType().Name, "could not write " + _filePath + ": " + e.Message);
            }
        }

        /// <summary>Checked by this client or counted as checked by the server (collect/release). Display only.</summary>
        internal static bool IsDone(string location)
        {
            return CheckedSet.Contains(location) || ServerCheckedSet.Contains(location);
        }

        /// <summary>Store the slot's item pool from slot_data, for the item tracker.</summary>
        internal static void SetItemPool(Dictionary<string, int> pool)
        {
            if (pool == null) return;
            _data.ItemPool = new Dictionary<string, int>(pool);
            Save();
        }

        /// <summary>Store the slot's location list and the server's checked set, for the check tracker.</summary>
        internal static void SetLocationCatalogue(List<string> all, List<string> serverChecked)
        {
            if (all != null && all.Count > 0)
            {
                _data.AllLocations = all;
                PruneChecked(all);
            }
            if (serverChecked != null)
            {
                _data.ServerChecked = serverChecked;
                ServerCheckedSet.Clear();
                for (var i = 0; i < serverChecked.Count; i++) ServerCheckedSet.Add(serverChecked[i]);
            }
            Save();
        }

        /// <summary>
        /// Drop ids the data package does not know: retired ones (row 90) and anything inherited from another
        /// seed. Left in place they are re-sent on every connect and show as phantom ticks in the Checks tab.
        /// </summary>
        static void PruneChecked(List<string> all)
        {
            var known = new HashSet<string>(all, StringComparer.Ordinal);
            for (var i = _data.Checked.Count - 1; i >= 0; i--)
            {
                var location = _data.Checked[i];
                if (known.Contains(location)) continue;
                _data.Checked.RemoveAt(i);
                CheckedSet.Remove(location);
                Log.Warn("dropping '" + location + "' from the sidecar: it is not a location in this seed.");
            }
        }

        /// <summary>True once the server's location list is known; until then every id is assumed live.</summary>
        internal static bool CatalogueKnown
        {
            get { return _data.AllLocations != null && _data.AllLocations.Count > 0; }
        }

        /// <summary>True if this seed has the location (from the server's list; false before the first connect).</summary>
        internal static bool InSeed(string location)
        {
            return !string.IsNullOrEmpty(location) && _data.AllLocations != null && _data.AllLocations.Contains(location);
        }

        internal static bool IsChecked(string location)
        {
            return !string.IsNullOrEmpty(location) && CheckedSet.Contains(location);
        }

        /// <summary>
        /// Record a location and flush to disk. Persist-before-send means a crash or a disconnect
        /// can never lose a check; the reconnect path re-sends everything in <c>Checked</c>
        /// (DESIGN 16.3). Returns false if the location was already recorded.
        /// </summary>
        internal static bool MarkChecked(string location)
        {
            if (string.IsNullOrEmpty(location)) return false;
            if (!CheckedSet.Add(location)) return false;

            _data.Checked.Add(location);
            Save();
            return true;
        }

        /// <summary>
        /// Consume one position of the server's item stream. Returns true when this item is new and
        /// was appended to <c>Received</c>; false when it was already applied on an earlier
        /// connection.
        /// </summary>
        internal static bool AppendServerItem(string item)
        {
            if (item == null) item = "";

            var position = StreamPosition;
            StreamPosition = position + 1;

            if (position < _data.Received.Count)
            {
                var stored = _data.Received[position];
                if (string.Equals(stored, item, StringComparison.Ordinal)) return false;

                Log.Warn("item #" + position + ": server says '" + item + "', stored state says '" + stored +
                         "'. Trusting the server.");
                _data.Received[position] = item;
                for (var i = _data.Received.Count - 1; i > position; i--) _data.Received.RemoveAt(i);
                Save();
                return true;
            }

            _data.Received.Add(item);
            Save();
            return true;
        }

    }
}
