using System;
using System.Collections.Generic;
using System.Linq;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Item id to effect, and the single place unlock state is derived.
    ///
    /// INVARIANT (DESIGN 11.6): <see cref="ApState"/>'s <c>Received</c> list is the only
    /// authoritative state. Nothing here is persisted; <see cref="Rebuild"/> recomputes every
    /// derived set from <c>Received</c> from scratch, so a corrupt sidecar is a non-event and
    /// "what the client thinks you have" can never drift from "what the server sent".
    ///
    /// Item ids follow DESIGN 11.2: "Progressive Difficulty", "Guild.&lt;Name&gt;", "Buildings.&lt;G&gt;.&lt;Tn&gt;",
    /// "Heirlooms.&lt;G&gt;.&lt;Tn&gt;", "Councillor.&lt;Name&gt;", "Mechanic.&lt;Name&gt;",
    /// "Slot.Heirloom", "Slot.Consumable", "ShopSlot.Individual", "ShopSlot.Pack",
    /// "Progressive Blueprints", "Progressive Heirloom Pack".
    /// An unrecognised id is logged once and ignored; it never throws.
    ///
    /// Main thread only: every Harmony patch that reads this runs on the Unity main thread.
    /// </summary>
    internal static class Grants
    {
        internal const string RankUp = "Progressive Difficulty";
        internal const string GuildPrefix = "Guild.";
        internal const string BuildingsPrefix = "Buildings.";
        internal const string HeirloomsPrefix = "Heirlooms.";
        internal const string ProgressivePrefix = "Progressive ";
        internal const string CouncillorPrefix = "Councillor.";
        /// <summary>Row 86: the Council and every councillor as one chain, in slot_data's council_order.</summary>
        internal const string CouncilItem = "Progressive Council";
        const int CouncilOpening = 3;
        static int _councilCopies;
        /// <summary>Councillors received as their own items; they sit only once the Council is held.</summary>
        static readonly List<string> _itemCouncillors = new List<string>();
        /// <summary>Row 149: Basic Paints, then Advanced Paints, then banked Free Paint gifts.</summary>
        internal const string PaintsItem = "Progressive Paints";
        const int DefaultPaintUnlockCopies = 2;
        static int _paintCopies;
        internal const string MechanicPrefix = "Mechanic.";
        /// <summary>Row 109: Blueprints, then Common, Uncommon, Rare and Masterwork packs.</summary>
        internal const string Blueprints = "Progressive Blueprints";
        static int _blueprintCopies;
        internal const string HeirloomPack = "Progressive Heirloom Pack";
        internal const string SlotHeirloom = "Slot.Heirloom";
        internal const string SlotConsumable = "Slot.Consumable";
        internal const string ShopSlotIndividual = "ShopSlot.Individual";
        internal const string ShopSlotPack = "ShopSlot.Pack";

        /// <summary>The seven selectable factions. Arcane and Rogues are guilds but never a starting pick.</summary>
        internal static readonly string[] MajorGuilds =
        {
            "Agricultural", "Civic", "Commercial", "Frontier", "Industrial", "Marine", "Martial"
        };

        internal static readonly string[] OptionalGuilds = { "Arcane", "Rogues" };

        /// <summary>
        /// Mechanics that always pass, whatever the seed sent. Shop and Ranks are structural: without
        /// them the shop and the rank selector do not exist, so withholding them can only softlock a
        /// seed (SCOUTING risk 2). "Mechanic.Shop"/"Mechanic.Ranks" items are therefore accepted and
        /// logged as redundant rather than being load-bearing.
        /// </summary>
        // Heirlooms: runs start with it so the starting heirloom slot is usable (DESIGN 13, row 80).
        static readonly string[] AlwaysAvailableMechanics = { "Shop", "Ranks", "Gold", "Heirlooms" };

        /// <summary>
        /// The mechanics DropChancesAndPrices.GetRandomShopCard draws card types from. If none is
        /// available its ChooseBag is empty and ShopPanel.Populate throws, which breaks the shop
        /// (found in the 2026-12-11 rehearsal). Until one is held, ShopGate gives the visit no single
        /// cards at all (row 72); the old Heirlooms floor made Heirlooms count as unlocked everywhere.
        /// </summary>
        static readonly string[] ShopCardMechanics = { "Blueprints", "Heirlooms", "BuildingSupplies", "Potions", "Council" };

        // ---- derived state, all recomputed by Rebuild ----
        static int _rankUps;
        static readonly HashSet<string> _guilds = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _seededGuilds = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _councillors = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _mechanics = new HashSet<string>(StringComparer.Ordinal);
        static readonly List<string> _tierItems = new List<string>();
        static readonly Dictionary<string, int> _guildCopies = new Dictionary<string, int>(StringComparer.Ordinal);

        // Fallbacks only; the world sends the real order in slot_data (DESIGN 13, row 49).
        static readonly string[] DefaultGuildSteps = { "Guild", "T1", "H1", "T2", "T3", "H2", "T4" };
        static readonly string[] DefaultNeutralSteps = { "H1", "H2", "H3", "H4", "H5", "H6", "H7", "H8" };
        static readonly HashSet<int> _buildingTags = new HashSet<int>();
        static readonly HashSet<int> _heirloomTags = new HashSet<int>();
        static readonly HashSet<string> _unknownItems = new HashSet<string>(StringComparer.Ordinal);

        static int _heirloomSlots;
        static int _consumableSlots;
        static int _shopIndividuals;
        static int _shopPacks;
        static int _blueprintPackTier;
        static int _heirloomPackTier;
        static int _councillorPackTier;

        static bool _tagsResolved;
        static bool _claimedResolved;
        static readonly HashSet<string> _freeMechanics = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _seededCouncillors = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _baselineMechanics = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _baselineCouncillors = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<int> _claimedBuildings = new HashSet<int>();
        static readonly HashSet<int> _claimedHeirlooms = new HashSet<int>();
        static int _contentVersion;
        static string _fingerprint = "";

        internal static int ContentVersion
        {
            get { return _contentVersion; }
        }

        internal static int RankUps
        {
            get { return _rankUps; }
        }

        internal static int BuildingTagCount
        {
            get
            {
                ResolveTags();
                return _buildingTags.Count;
            }
        }

        internal static int HeirloomTagCount
        {
            get
            {
                ResolveTags();
                return _heirloomTags.Count;
            }
        }

        internal static int HeirloomSlots
        {
            get { return _heirloomSlots; }
        }

        internal static int ConsumableSlots
        {
            get { return _consumableSlots; }
        }

        internal static int ShopIndividualSlots
        {
            get { return _shopIndividuals; }
        }

        internal static int ShopPackSlots
        {
            get { return _shopPacks; }
        }

        /// <summary>Blueprint pack rarities unlocked: 1 Common, 2 +Uncommon, 3 +Rare, 4 +Masterwork.</summary>
        internal static int BlueprintPackTier
        {
            get { return _blueprintPackTier; }
        }

        /// <summary>Councillor (favour) pack sizes unlocked: 1 Small, 2 +Big.</summary>
        internal static int CouncillorPackTier
        {
            get { return _councillorPackTier; }
        }

        /// <summary>A progressive guild item, as opposed to difficulty and the pack tracks.</summary>
        internal static bool IsGuildItem(string item)
        {
            return item.StartsWith(ProgressivePrefix, StringComparison.Ordinal) &&
                   item != RankUp && item != Blueprints && item != HeirloomPack &&
                   item != Slots.RewindItem && item != CouncilItem && item != PaintsItem &&
                   !Filler.IsFiller(item);
        }

        /// <summary>Heirloom pack sizes unlocked: 1 Small, 2 +Big.</summary>
        internal static int HeirloomPackTier
        {
            get { return _heirloomPackTier; }
        }

        /// <summary>
        /// Recompute every derived set from <c>Received</c>. Returns true when the *content* changed
        /// (guilds, tags, mechanics, councillors) and the draft pool therefore needs a refresh.
        /// </summary>
        internal static bool Rebuild()
        {
            _rankUps = 0;
            _guilds.Clear();
            _seededGuilds.Clear();
            _councillors.Clear();
            _itemCouncillors.Clear();
            _mechanics.Clear();
            _councilCopies = 0;
            _paintCopies = 0;
            _blueprintPackTier = 0;
            _blueprintCopies = 0;
            _heirloomPackTier = 0;
            _councillorPackTier = 0;
            _tierItems.Clear();
            _guildCopies.Clear();
            _heirloomSlots = 0;
            _consumableSlots = 0;
            _shopIndividuals = 0;
            _shopPacks = 0;
            _tagsResolved = false;
            _claimedResolved = false;
            _claimedBuildings.Clear();
            _claimedHeirlooms.Clear();
            _buildingTags.Clear();
            _heirloomTags.Clear();
            _draftRoles.Clear();

            var seeded = ApState.Data.SeededGuilds;
            if (seeded != null)
            {
                for (var i = 0; i < seeded.Count; i++)
                {
                    if (!string.IsNullOrEmpty(seeded[i])) _seededGuilds.Add(seeded[i]);
                }
            }

            _seededCouncillors.Clear();
            var councillors = ApState.Data.SeededCouncillors;
            if (councillors != null)
            {
                for (var i = 0; i < councillors.Count; i++)
                {
                    if (!string.IsNullOrEmpty(councillors[i])) _seededCouncillors.Add(councillors[i]);
                }
            }

            _freeMechanics.Clear();
            var free = ApState.Data.FreeMechanics;
            if (free != null)
            {
                for (var i = 0; i < free.Count; i++)
                {
                    if (!string.IsNullOrEmpty(free[i])) _freeMechanics.Add(free[i]);
                }
            }

            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) Parse(received[i]);
            ExpandGuildSteps();
            ExpandCouncil();

            // Tag batches are resolved lazily, on the first predicate that needs them: a login can
            // replay dozens of items at once, and resolving every guild track per item would be a
            // frame hitch on the main thread. The fingerprint is therefore built from the tier item
            // ids rather than from the tags they resolve to.
            var fingerprint = Fingerprint();
            var changed = !string.Equals(fingerprint, _fingerprint, StringComparison.Ordinal);
            _fingerprint = fingerprint;
            if (changed) _contentVersion++;
            return changed;
        }

        /// <summary>
        /// Rows 86, 148 and 170: the first Progressive Council unlocks the Council and the first three
        /// councillors of the seed's order; the copies in council_pack_steps unlock Small, then Big favour
        /// packs; copies past <see cref="CouncilChainLength"/> bank a Council Vote gift. The other
        /// councillors are their own items. Seeds from before row 170 send a longer chain, whose other
        /// copies each add the next councillor.
        /// </summary>
        static void ExpandCouncil()
        {
            if (_councilCopies <= 0) return;
            _mechanics.Add("Council");
            _councillorPackTier = CouncilPacksWithin(_councilCopies);
            foreach (var member in CouncilMembers()) _councillors.Add(member);
        }

        static int CouncilPacksWithin(int copies)
        {
            var packs = 0;
            var steps = ApState.Data.CouncilPackSteps;
            if (steps != null) for (var i = 0; i < steps.Count; i++) if (steps[i] <= copies) packs++;
            return packs;
        }

        /// <summary>Row 149: copy 1 unlocks Basic Paints and copy 2 Advanced Paints; extras bank Free Paint.</summary>
        internal static int PaintUnlockCopies
        {
            get
            {
                var sent = ApState.Data.PaintUnlockCopies;
                return sent > 0 ? sent : DefaultPaintUnlockCopies;
            }
        }

        /// <summary>Row 148: how many Progressive Council copies unlock the Council, all ordinary councillors and the
        /// favour packs. Later copies are banked Council Votes.</summary>
        internal static int CouncilChainLength
        {
            get
            {
                var sent = ApState.Data.CouncilChainCopies;
                if (sent > 0) return sent;
                var order = ApState.Data.CouncilOrder;
                if (order == null || order.Count == 0) return 0;
                var steps = ApState.Data.CouncilPackSteps;
                return 1 + Math.Max(0, order.Count - CouncilOpening) + (steps == null ? 0 : steps.Count);
            }
        }

        /// <summary>Everyone sitting on the Council: the chain's councillors, then those sent as items.</summary>
        internal static List<string> CouncilMembers()
        {
            var result = new List<string>();
            var order = ApState.Data.CouncilOrder;
            if (_councilCopies <= 0 || order == null) return result;
            var count = Math.Min(order.Count, CouncilOpening + _councilCopies - 1 - CouncilPacksWithin(_councilCopies));
            for (var i = 0; i < count; i++) result.Add(order[i]);
            for (var i = 0; i < _itemCouncillors.Count; i++)
            {
                if (!result.Contains(_itemCouncillors[i])) result.Add(_itemCouncillors[i]);
            }
            return result;
        }

        /// <summary>True when this seed sends the Council as a chain (row 86).</summary>
        internal static bool CouncilIsChain
        {
            get { return IsSeedItem(CouncilItem); }
        }

        /// <summary>
        /// Guild names the seed hands out for free (DESIGN 5 / 11.5): remembered in the sidecar so an
        /// offline restart keeps the same opening loadout.
        /// </summary>
        internal static void SetSeededGuilds(IEnumerable<string> guilds)
        {
            var data = ApState.Data;
            data.SeededGuilds.Clear();
            _seededGuilds.Clear();

            if (guilds != null)
            {
                foreach (var guild in guilds)
                {
                    if (string.IsNullOrEmpty(guild)) continue;
                    data.SeededGuilds.Add(guild);
                    _seededGuilds.Add(guild);
                }
            }

            ApState.Save();
            _fingerprint = "";
            Rebuild();
        }

        /// <summary>
        /// Mechanics this seed never sends (slot_data <c>free_mechanics</c>). No item can grant them,
        /// so gating them would lock them for the whole seed: they are available from the start.
        /// </summary>
        internal static void SetFreeMechanics(IEnumerable<string> mechanics)
        {
            var data = ApState.Data;
            data.FreeMechanics.Clear();
            if (mechanics != null)
            {
                foreach (var mechanic in mechanics)
                {
                    if (!string.IsNullOrEmpty(mechanic)) data.FreeMechanics.Add(mechanic);
                }
            }

            ApState.Save();
            _fingerprint = "";
            Rebuild();
            Log.Info("free mechanics (never sent by this seed): [" + string.Join(", ", data.FreeMechanics.ToArray()) + "]");
        }

        /// <summary>
        /// Councillors the seed hands out for free (slot_data <c>seeded_councillors</c>). Vanilla
        /// starts with none, but quests need three (DESIGN 13, row 22).
        /// </summary>
        internal static void SetSeededCouncillors(IEnumerable<string> councillors)
        {
            var data = ApState.Data;
            data.SeededCouncillors.Clear();
            if (councillors != null)
            {
                foreach (var councillor in councillors)
                {
                    if (!string.IsNullOrEmpty(councillor)) data.SeededCouncillors.Add(councillor);
                }
            }

            ApState.Save();
            _fingerprint = "";
            Rebuild();
            Log.Info("seeded councillors: [" + string.Join(", ", data.SeededCouncillors.ToArray()) + "]");
        }

        internal static IList<string> StepsFor(string guild)
        {
            var neutral = string.Equals(guild, "Neutral", StringComparison.Ordinal);
            var sent = neutral ? ApState.Data.NeutralSteps : ApState.Data.GuildSteps;
            if (sent != null && sent.Count > 0) return sent;
            return neutral ? DefaultNeutralSteps : DefaultGuildSteps;
        }

        /// <summary>Steps a guild starts with: a seeded guild already has its first (the guild itself).</summary>
        internal static int StartingSteps(string guild)
        {
            return _seededGuilds.Contains(guild) ? 1 : 0;
        }

        internal static int GuildCopies(string guild)
        {
            int copies;
            return _guildCopies.TryGetValue(guild, out copies) ? copies : 0;
        }

        /// <summary>"Buildings tier 2", "heirlooms, first half": what a step unlocks, for people.</summary>
        internal static string StepLabel(string guild, string step)
        {
            if (step.Length > 1 && step[0] == 'H' && BundleCount(guild, true) != 2)
            {
                return "heirlooms, part " + step.Substring(1) + " of " + BundleCount(guild, true);
            }
            if (step == "Guild") return "guild";
            if (step.Length > 1 && step[0] == 'T') return "buildings tier " + step.Substring(1);
            if (step == "H1") return "heirlooms, first half";
            if (step == "H2") return "heirlooms, second half";
            return step;
        }

        /// <summary>
        /// Turn progressive guild copies into the guild flag and tier bundles the rest of this class
        /// already understands: copy n of "Progressive X" is step n of that guild's track.
        /// </summary>
        static void ExpandGuildSteps()
        {
            foreach (var pair in _guildCopies)
            {
                var guild = pair.Key;
                var steps = StepsFor(guild);
                var start = StartingSteps(guild);
                for (var i = 0; i < pair.Value && start + i < steps.Count; i++)
                {
                    var step = steps[start + i];
                    if (step == "Guild") _guilds.Add(guild);
                    else if (step[0] == 'T') _tierItems.Add(BuildingsPrefix + guild + "." + step);
                    else if (step[0] == 'H') _tierItems.Add(HeirloomsPrefix + guild + "." + step);
                }
            }
        }

        static void Parse(string item)
        {
            if (string.IsNullOrEmpty(item)) return;

            if (string.Equals(item, RankUp, StringComparison.Ordinal))
            {
                _rankUps++;
                return;
            }
            if (string.Equals(item, CouncilItem, StringComparison.Ordinal))
            {
                _councilCopies++;
                return;
            }
            if (string.Equals(item, PaintsItem, StringComparison.Ordinal))
            {
                _paintCopies++;
                if (_paintCopies >= 1) _mechanics.Add("BasicPaints");
                if (_paintCopies >= PaintUnlockCopies) _mechanics.Add("AdvancedPaints");
                return;
            }

            string value;
            if (TryPrefix(item, GuildPrefix, out value))
            {
                _guilds.Add(value);
                return;
            }
            if (TryPrefix(item, BuildingsPrefix, out value))
            {
                _tierItems.Add(item);
                return;
            }
            if (TryPrefix(item, HeirloomsPrefix, out value))
            {
                _tierItems.Add(item);
                return;
            }
            if (TryPrefix(item, CouncillorPrefix, out value))
            {
                _itemCouncillors.Add(value);
                return;
            }
            if (TryPrefix(item, MechanicPrefix, out value))
            {
                if (Array.IndexOf(AlwaysAvailableMechanics, value) >= 0)
                {
                    Log.InfoOnce("redundant:" + item, "item '" + item + "' is redundant: that mechanic is always available.");
                }
                _mechanics.Add(value);
                return;
            }
            if (string.Equals(item, Blueprints, StringComparison.Ordinal))
            {
                _blueprintCopies++;
                _mechanics.Add("Blueprints");
                _blueprintPackTier = _blueprintCopies - 1;
                return;
            }
            if (string.Equals(item, HeirloomPack, StringComparison.Ordinal)) { _heirloomPackTier++; return; }
            if (item == "Progressive Rewind") return; // counted by Slots
            if (Filler.IsFiller(item))
            {
                // The first copy of a progressive one is the unlock; the rest are paid by Filler.Update.
                var unlocked = Filler.MechanicFor(item);
                if (unlocked != null) _mechanics.Add(unlocked);
                return;
            }
            if (TryPrefix(item, ProgressivePrefix, out value))
            {
                _guildCopies[value] = GuildCopies(value) + 1;
                return;
            }

            if (string.Equals(item, SlotHeirloom, StringComparison.Ordinal)) { _heirloomSlots++; return; }
            if (string.Equals(item, SlotConsumable, StringComparison.Ordinal)) { _consumableSlots++; return; }
            if (string.Equals(item, ShopSlotIndividual, StringComparison.Ordinal)) { _shopIndividuals++; return; }
            if (string.Equals(item, ShopSlotPack, StringComparison.Ordinal)) { _shopPacks++; return; }
            if (string.Equals(item, Rumours.Item, StringComparison.Ordinal)) return; // revealed by Plugin.OnServerItem

            if (_unknownItems.Add(item))
            {
                Log.Warn("unknown AP item '" + item + "'; ignored. Compare the world's item table with Grants.");
            }
        }

        static bool TryPrefix(string item, string prefix, out string value)
        {
            value = null;
            if (!item.StartsWith(prefix, StringComparison.Ordinal)) return false;

            var remainder = item.Substring(prefix.Length);
            if (remainder.Length == 0) return false;

            value = remainder;
            return true;
        }

        // ---- tag batches: resolved from the game at runtime, never hardcoded (DESIGN 11.3) ----

        static void ResolveTags()
        {
            if (_tagsResolved) return;
            _tagsResolved = true;
            _buildingTags.Clear();
            _heirloomTags.Clear();

            var buildingIds = new List<int>();
            var heirloomIds = new List<int>();
            var bundleIds = new List<int>();

            for (var i = 0; i < _tierItems.Count; i++)
            {
                var item = _tierItems[i];

                string guild;
                int tier;
                var heirlooms = item.StartsWith(HeirloomsPrefix, StringComparison.Ordinal);
                if (!TryParseTier(item, heirlooms ? HeirloomsPrefix : BuildingsPrefix, out guild, out tier))
                {
                    Log.Once("tier:" + item, "item '" + item + "' is not a valid guild-tier bundle; ignored.");
                    continue;
                }

                var track = GameApi.GetGuildTrack(guild);
                if (track == null || !track.Valid)
                {
                    // Degrade coarsely, never silently: the item is still counted as received, and a
                    // scene change or the next item receipt retries the resolution.
                    Log.Once("tier:track:" + guild, "cannot resolve the '" + guild + "' unlock track yet; '" + item +
                                                     "' will apply once the game is in a scene that has an UnlockStateController.");
                    continue;
                }

                var target = heirlooms ? _heirloomTags : _buildingTags;
                var before = target.Count;

                BundleTags(guild, track.Count, heirlooms, tier, bundleIds);
                for (var j = 0; j < bundleIds.Count; j++) target.Add(bundleIds[j]);

                if (target.Count == before)
                {
                    Log.Once("tier:empty:" + item, "item '" + item + "' resolved to no tags; it is still counted as received, " +
                                                     "so the seed is never short an item, but the guild track lookup needs checking.");
                }
            }
            ResolveBaseline();
        }

        /// <summary>
        /// Two jobs, both of which exist to stop a tag being gated that no item can ever grant.
        ///
        ///  1. CLAIM every tag any guild can unlock. A tag outside that set is not ours to gate, so it
        ///     keeps vanilla behaviour instead of becoming permanently unobtainable.
        ///  2. GRANT the baseline content of guilds the player actually has, exactly as vanilla's
        ///     UnlockState does when a guild unlocks: StartingBuildings, StartingHeirlooms,
        ///     TagsToUnlockInvisibly, StartingMechanics and StartingCharacters. Without this the draft
        ///     pool is empty at seed start (tier 1 is an item), and without the last two the shop has
        ///     no card types and the council no members.
        /// </summary>
        static void ResolveBaseline()
        {
            if (_claimedResolved) return;
            _claimedResolved = true;
            _baselineMechanics.Clear();
            _baselineCouncillors.Clear();

            var buildingIds = new List<int>();
            var heirloomIds = new List<int>();
            var names = new List<string>();

            for (var g = 0; g < GameApi.AllGuildNames.Length; g++)
            {
                var guild = GameApi.AllGuildNames[g];
                var track = GameApi.GetGuildTrack(guild);
                if (track == null || !track.Valid) continue;

                var trackHeirlooms = 0;
                for (var position = 0; position < track.Count; position++)
                {
                    if (!GameApi.GetGuildLevelTags(guild, position, buildingIds, heirloomIds)) continue;
                    trackHeirlooms = heirloomIds.Count; // cumulative: each level repeats the ones before it
                    Log.InfoOnce("level:" + guild + ":" + position, "level: " + guild + " " + position + " buildings [" + GroupNames(buildingIds) + "].");
                    for (var i = 0; i < buildingIds.Count; i++) _claimedBuildings.Add(buildingIds[i]);
                    for (var i = 0; i < heirloomIds.Count; i++) _claimedHeirlooms.Add(heirloomIds[i]);
                    LogPlacements(guild, track.Count, position, buildingIds, false);
                    LogPlacements(guild, track.Count, position, heirloomIds, true);
                }
                LogBundleSizes(guild, track.Count);
                Log.InfoOnce("track:" + guild, "track: " + guild + " has " + track.Count + " level(s) and " + trackHeirlooms + " heirloom(s).");

                // Heirlooms in a guild's starting and invisible lists (each guild's book, for one) are
                // claimed for every guild and granted with that guild (DESIGN 13, row 47). Before this,
                // StartingHeirlooms was never read: they fell through to vanilla, so a vanilla
                // starts-unlocked guild's book appeared without that guild, and other guilds' books never.
                // Buildings are deliberately not claimed this way: other guilds' starting lists may hold
                // the nature/crop tags every draft needs.
                var granted = GuildGranted(guild);
                foreach (var list in new[] { Symbols.StartingBuildings, Symbols.TagsToUnlockInvisibly })
                {
                    GameApi.ReadTagList(track.Config, list, buildingIds, heirloomIds);
                    Log.InfoOnce("start:" + guild + ":" + list, "start: " + guild + "." + list + " buildings [" + GroupNames(buildingIds) + "].");
                }
                foreach (var list in new[] { Symbols.StartingHeirlooms, Symbols.TagsToUnlockInvisibly })
                {
                    GameApi.ReadTagList(track.Config, list, buildingIds, heirloomIds);
                    LogPieceSource(guild, list, heirloomIds);
                    for (var i = 0; i < heirloomIds.Count; i++)
                    {
                        _claimedHeirlooms.Add(heirloomIds[i]);
                        if (granted) _heirloomTags.Add(heirloomIds[i]);
                    }
                }

                // With the tier shuffle, a guild's starting and invisible buildings are part of the deal
                // (row 66): claimed for every major guild, held or not, so one dealt to a tier waits for it.
                var shuffled = TiersShuffled(guild);
                List<List<int>> deal = null;
                if (shuffled)
                {
                    deal = ShuffledBuildings(guild, track.Count);
                    foreach (var tier in deal) foreach (var tag in tier) _claimedBuildings.Add(tag);
                    AssignDraftRoles(guild, track.Config, deal);
                }

                // Baseline is granted only for guilds the player actually has.
                if (!granted) continue;

                if (shuffled)
                {
                    foreach (var tag in deal[0]) _buildingTags.Add(tag);
                }

                GameApi.ReadTagList(track.Config, Symbols.StartingBuildings, buildingIds, heirloomIds);
                if (!shuffled) for (var i = 0; i < buildingIds.Count; i++) { _claimedBuildings.Add(buildingIds[i]); _buildingTags.Add(buildingIds[i]); }
                for (var i = 0; i < heirloomIds.Count; i++) { _claimedHeirlooms.Add(heirloomIds[i]); _heirloomTags.Add(heirloomIds[i]); }

                GameApi.ReadTagList(track.Config, Symbols.TagsToUnlockInvisibly, buildingIds, heirloomIds);
                if (!shuffled) for (var i = 0; i < buildingIds.Count; i++) { _claimedBuildings.Add(buildingIds[i]); _buildingTags.Add(buildingIds[i]); }
                for (var i = 0; i < heirloomIds.Count; i++) { _claimedHeirlooms.Add(heirloomIds[i]); _heirloomTags.Add(heirloomIds[i]); }

                GameApi.ReadNameList(track.Config, Symbols.StartingMechanics, names);
                // Anything this seed sends as an item stays an item: Neutral, which is always held, starts
                // with Heirlooms, Blueprints, BuildingSupplies and GoldPerWeekEarly in vanilla (row 52).
                for (var i = 0; i < names.Count; i++)
                {
                    if (names[i] == "Council" && CouncilIsChain) continue; // the chain's first copy (row 86)
                    if (!IsSeedItem(Filler.ItemForMechanic(names[i]))) _baselineMechanics.Add(names[i]);
                }

                GameApi.ReadNameList(track.Config, Symbols.StartingCharacters, names);
                // With the chain (row 86) no councillor starts unlocked; otherwise vanilla's starting ones
                // are free unless the seed sends them.
                for (var i = 0; i < names.Count; i++)
                {
                    if (!CouncilIsChain && !IsSeedItem(CouncillorPrefix + names[i])) _baselineCouncillors.Add(names[i]);
                }
            }

            // Where do the collection pieces come from? Not from any level (no placement line), so check
            // the baseline lists and the final answer the gate gives (DESIGN 13, row 34).
            var tagType = GameApi.FindType("GameTag");
            if (tagType != null)
            {
                foreach (var piece in new[] { "Bookshelf", "JewelleryBox", "BookAgri", "GemEmerald", "LostCrown", "BookOfTheSevenGuilds" })
                {
                    object value;
                    try { value = Enum.Parse(tagType, piece); }
                    catch (Exception) { continue; }
                    var id = Convert.ToInt32(value);
                    Log.InfoOnce("piece:" + piece, "piece: " + piece + " claimed=" + _claimedHeirlooms.Contains(id) +
                                               " granted=" + _heirloomTags.Contains(id));
                }
            }

            var baseline = "baseline: mechanics [" + string.Join(", ", new List<string>(_baselineMechanics).ToArray()) +
                           "], councillors [" + string.Join(", ", new List<string>(_baselineCouncillors).ToArray()) + "]";
            Log.InfoOnce("baseline:" + baseline, baseline);
        }

        /// <summary>
        /// Split a guild's unlock track into the four contiguous bundles of DESIGN 11.3
        /// (roughly levels 1-2 / 3-4 / 5-7 / 8-10 of a ten-level guild). The same partition is used
        /// for the building bundle and the heirloom bundle.
        /// </summary>
        static IEnumerable<int> TierPositions(int count, int tier)
        {
            if (count <= 0 || tier < 1 || tier > 4) yield break;

            var cumulative = new[] { 2, 4, 7, 10 };
            var edges = new int[5];
            edges[0] = 0;

            for (var k = 0; k < 4; k++)
            {
                var edge = (int)Math.Round(count * (cumulative[k] / 10.0), MidpointRounding.AwayFromZero);
                if (edge < edges[k]) edge = edges[k];
                if (edge > count) edge = count;
                edges[k + 1] = edge;
            }

            for (var position = edges[tier - 1]; position < edges[tier]; position++) yield return position;
        }

        /// <summary>
        /// Log where the content behind the conservative rules actually lives (DESIGN 13, rows 33-34),
        /// so the Temple and collection rules can be tightened from real data.
        /// </summary>
        static void LogPlacements(string guild, int count, int position, List<int> tagIds, bool heirlooms)
        {
            var tagType = GameApi.FindType("GameTag");
            if (tagType == null) return;
            for (var i = 0; i < tagIds.Count; i++)
            {
                var name = Enum.GetName(tagType, tagIds[i]);
                if (name == null) continue;
                var interesting = name.StartsWith("Temple", StringComparison.Ordinal) || name.StartsWith("Book", StringComparison.Ordinal) ||
                                  name.StartsWith("Gem", StringComparison.Ordinal) || name == "Bookshelf" || name == "JewelleryBox" ||
                                  name == "LostCrown" || name == "UncommonTome" || name == "Abacus";
                if (!interesting) continue;

                var bundle = 0;
                var members = new List<int>();
                for (var b = 1; b <= BundleCount(guild, heirlooms) && bundle == 0; b++)
                {
                    BundleTags(guild, count, heirlooms, b, members);
                    if (members.Contains(tagIds[i])) bundle = b;
                }
                Log.InfoOnce("placement:" + name, "placement: " + name + " is on " + guild + " level " + position + " (" +
                                              (heirlooms ? "Heirlooms." + guild + ".H" : "Buildings." + guild + ".T") + bundle + ").");
            }
        }

        static string CountGroup(List<int> tagIds, string group)
        {
            var count = 0;
            for (var i = 0; i < tagIds.Count; i++)
            {
                var found = GameApi.GetBuildingDraftGroup(tagIds[i]);
                if (found == null) return "?";
                if (found == group) count++;
            }
            return count.ToString();
        }

        static string GroupNames(List<int> tagIds)
        {
            var tagType = GameApi.FindType("GameTag");
            var names = new List<string>();
            for (var i = 0; i < tagIds.Count; i++)
            {
                var name = tagType == null ? null : Enum.GetName(tagType, tagIds[i]);
                names.Add((name ?? tagIds[i].ToString()) + ":" + (GameApi.GetBuildingDraftGroup(tagIds[i]) ?? "?"));
            }
            return string.Join(", ", names.ToArray());
        }

        static string TagNames(List<int> tagIds)
        {
            var tagType = GameApi.FindType("GameTag");
            var names = new List<string>();
            for (var i = 0; i < tagIds.Count; i++)
            {
                var name = tagType == null ? null : Enum.GetName(tagType, tagIds[i]);
                names.Add(name ?? tagIds[i].ToString());
            }
            return string.Join(", ", names.ToArray());
        }

        static bool IsSeedItem(string item)
        {
            var pool = ApState.Data.ItemPool;
            return pool != null && pool.ContainsKey(item);
        }

        static void LogPieceSource(string guild, string list, List<int> tagIds)
        {
            var tagType = GameApi.FindType("GameTag");
            if (tagType == null) return;
            for (var i = 0; i < tagIds.Count; i++)
            {
                var name = Enum.GetName(tagType, tagIds[i]);
                if (name == null) continue;
                if (!(name.StartsWith("Book", StringComparison.Ordinal) || name.StartsWith("Gem", StringComparison.Ordinal) ||
                      name == "JewelleryBox" || name == "LostCrown" || name == "UncommonTome")) continue;
                Log.InfoOnce("source:" + guild + ":" + list + ":" + name, "source: " + name + " is in " + guild + "." + list + ".");
            }
        }

        /// <summary>Bundles per guild track: 4 building tiers (6 for Neutral, the deepest track), 2 heirloom halves.</summary>
        static int BundleCount(string guild, bool heirlooms)
        {
            if (!string.Equals(guild, "Neutral", StringComparison.Ordinal)) return heirlooms ? 2 : 4;

            // Neutral's split follows the seed's step list, so the two can never disagree.
            var letter = heirlooms ? 'H' : 'T';
            var count = 0;
            var steps = StepsFor(guild);
            for (var i = 0; i < steps.Count; i++) if (steps[i].Length > 1 && steps[i][0] == letter) count++;
            return count;
        }

        /// <summary>The tags one bundle (a guild step) unlocks.</summary>
        static void BundleTags(string guild, int count, bool heirlooms, int bundle, List<int> result)
        {
            result.Clear();
            var buildings = new List<int>();
            var heirloomIds = new List<int>();
            var bundles = BundleCount(guild, heirlooms);

            if (!heirlooms && TiersShuffled(guild))
            {
                // shuffle_building_tiers (rows 57, 66): the same tier sizes, redealt within the guild.
                result.AddRange(ShuffledBuildings(guild, count)[bundle]);
                return;
            }

            if (bundles == 4)
            {
                // The DESIGN 11.3 split by level, weighted towards later levels; the Temple rule is
                // measured against it (row 33).
                foreach (var position in TierPositions(count, bundle))
                {
                    if (!GameApi.GetGuildLevelTags(guild, position, buildings, heirloomIds)) continue;
                    var source = heirlooms ? heirloomIds : buildings;
                    for (var i = 0; i < source.Count; i++) if (!result.Contains(source[i])) result.Add(source[i]);
                }
                return;
            }

            // Otherwise split the content itself, in level order, so every part gets its share (row 50).
            var all = new List<int>();
            for (var position = 0; position < count; position++)
            {
                if (!GameApi.GetGuildLevelTags(guild, position, buildings, heirloomIds)) continue;
                var source = heirlooms ? heirloomIds : buildings;
                for (var i = 0; i < source.Count; i++) if (!all.Contains(source[i])) all.Add(source[i]);
            }
            var start = (int)Math.Round(all.Count * (bundle - 1) / (double)bundles, MidpointRounding.AwayFromZero);
            var end = (int)Math.Round(all.Count * bundle / (double)bundles, MidpointRounding.AwayFromZero);
            for (var i = start; i < end; i++) result.Add(all[i]);
        }

        /// <summary>shuffle_building_tiers applies to the seven major guilds, the ones with tier items.</summary>
        static bool TiersShuffled(string guild)
        {
            return ApState.Data.BuildingTierSeed != 0 && IsMajorGuild(guild);
        }

        /// <summary>
        /// A major guild's buildings redealt (rows 57, 66): index 0 is what comes with the guild itself,
        /// 1-4 are the tiers. The deal covers the starting buildings, the level track and the buildings
        /// vanilla unlocks invisibly with the guild; every slot keeps its vanilla size, and the Temple
        /// wings move as one unit.
        /// </summary>
        static List<List<int>> ShuffledBuildings(string guild, int count)
        {
            var buildings = new List<int>();
            var heirloomIds = new List<int>();
            var tiers = new List<List<int>>();
            var track = GameApi.GetGuildTrack(guild);

            var start = new List<int>();
            if (track != null && track.Valid)
            {
                GameApi.ReadTagList(track.Config, Symbols.StartingBuildings, buildings, heirloomIds);
                start.AddRange(buildings);
            }
            tiers.Add(start);

            for (var tier = 1; tier <= 4; tier++)
            {
                var tags = new List<int>();
                foreach (var position in TierPositions(count, tier))
                {
                    if (GameApi.GetGuildLevelTags(guild, position, buildings, heirloomIds)) tags.AddRange(buildings);
                }
                tiers.Add(tags);
            }

            // Invisible buildings are normally on the track as well (the Temple wings, Canal); any that are
            // not stay with the guild, where vanilla puts them.
            if (track != null && track.Valid)
            {
                GameApi.ReadTagList(track.Config, Symbols.TagsToUnlockInvisibly, buildings, heirloomIds);
                for (var i = 0; i < buildings.Count; i++)
                {
                    var listed = false;
                    for (var t = 0; t < tiers.Count && !listed; t++) listed = tiers[t].Contains(buildings[i]);
                    if (!listed) start.Add(buildings[i]);
                }
            }

            // Row 81: one of the guild's vanilla Starters stays in the starting set, outside the deal, so
            // every opening has a building made to open with. Which one is fixed by the seed.
            var pinned = PinnedStarter(guild);
            if (pinned != 0)
            {
                foreach (var tier in tiers) tier.RemoveAll(tag => tag == pinned);
            }
            var deal = TierShuffle.Deal(tiers, ApState.Data.BuildingTierSeed, guild, TempleUnit);
            if (pinned != 0) deal[0].Insert(0, pinned);
            return deal;
        }

        /// <summary>
        /// Each major guild's vanilla Starter buildings and Secondary count, as measured from the game's
        /// data (v1.0.7a, 2026-12-11). A fixed table, not a runtime read, so the deal comes out the same
        /// on every launch, even before the game's building behaviours exist.
        /// </summary>
        static readonly Dictionary<string, string[]> VanillaStarters = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "Agricultural", new[] { "Apiary", "BerryPicker" } },
            { "Civic", new[] { "HousePlot", "Fountain" } },
            { "Commercial", new[] { "BotanyStall", "GoldPan" } },
            { "Frontier", new[] { "HuntingLodge", "Herbalist" } },
            { "Industrial", new[] { "Nitrary", "Stockpile" } },
            { "Marine", new[] { "FishingBoat", "SeaweedFarm" } },
            { "Martial", new[] { "Barracks", "TrainingRing" } },
        };

        static readonly Dictionary<string, int> VanillaSecondaries = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "Agricultural", 2 }, { "Civic", 1 }, { "Commercial", 4 }, { "Frontier", 3 },
            { "Industrial", 2 }, { "Marine", 2 }, { "Martial", 2 },
        };

        /// <summary>
        /// Buildings that cannot open a run on their own, so never take a Starter role: the Temple wings
        /// (one unit, and they swallowed a whole opening in the second seed), and buildings that need a
        /// partner built first (Irrigation needs a Reservoir, Quay a port, Canal water works, Statue the
        /// Council).
        /// </summary>
        static readonly string[] NeverStarters =
        {
            "TempleNorthWing", "TempleWestWing", "TempleEastWing", "TempleSouthWing",
            "Irrigation", "Quay", "Canal", "Statue",
        };

        static int TagId(string name)
        {
            var tagType = GameApi.FindType("GameTag");
            if (tagType == null) return 0;
            try { return Convert.ToInt32(Enum.Parse(tagType, name)); }
            catch (Exception) { return 0; }
        }

        /// <summary>The vanilla Starter this seed keeps in the guild's starting set, or 0.</summary>
        static int PinnedStarter(string guild)
        {
            string[] starters;
            if (!VanillaStarters.TryGetValue(guild, out starters)) return 0;
            uint hash = 2166136261u;
            foreach (var c in guild) hash = unchecked((hash ^ c) * 16777619u);
            var pick = starters[(int)((ApState.Data.BuildingTierSeed ^ hash) % (uint)starters.Length)];
            var id = TagId(pick);
            if (id == 0) Log.Once("pin:" + guild, "tier shuffle: vanilla Starter '" + pick + "' not found; " + guild + " gets no pinned opener.");
            return id;
        }

        // Row 67: under the tier shuffle, draft roles belong to the starting set's slots, not to buildings.
        static readonly Dictionary<int, string> _draftRoles = new Dictionary<int, string>();

        /// <summary>
        /// Early milestones draft only Starter (then Secondary) buildings. Vanilla's starting set has
        /// exactly 2 Starters and 1-4 Secondaries per major guild, all other buildings are Default. The
        /// dealt starting set keeps those counts: its first buildings, in deal order, take the Starter
        /// roles, the next the Secondary ones, and everything else (including buildings dealt out of the
        /// starting set) drafts as Default.
        /// </summary>
        static void AssignDraftRoles(string guild, object config, List<List<int>> deal)
        {
            string[] vanillaStarters;
            var starters = VanillaStarters.TryGetValue(guild, out vanillaStarters) ? vanillaStarters.Length : 0;
            int secondaries;
            VanillaSecondaries.TryGetValue(guild, out secondaries);

            var never = new HashSet<int>();
            foreach (var name in NeverStarters)
            {
                var id = TagId(name);
                if (id != 0) never.Add(id);
            }
            // Buildings that wait for a mechanic (rows 82-83) may not draft at all early on.
            foreach (var name in BuildingGate.GatedBuildings)
            {
                var id = TagId(name);
                if (id != 0) never.Add(id);
            }

            // Everything defaults to Default; the starting set then fills its slots in deal order. The
            // pinned vanilla Starter (row 81) is first; buildings that cannot open (NeverStarters) skip
            // the Starter slots and may take a Secondary one.
            foreach (var tier in deal) foreach (var tag in tier) _draftRoles[tag] = "Default";
            var startingSet = deal.Count > 0 ? deal[0] : new List<int>();
            var starterCount = 0;
            var used = new HashSet<int>();
            foreach (var tag in startingSet)
            {
                if (starterCount >= starters) break;
                if (never.Contains(tag)) continue;
                _draftRoles[tag] = "Starter";
                used.Add(tag);
                starterCount++;
            }
            var secondaryCount = 0;
            foreach (var tag in startingSet)
            {
                if (secondaryCount >= secondaries) break;
                if (used.Contains(tag)) continue;
                _draftRoles[tag] = "Secondary";
                secondaryCount++;
            }

            var named = new List<string>();
            foreach (var tag in startingSet)
            {
                var role = _draftRoles[tag];
                if (role != "Default") named.Add(TagNames(new List<int> { tag }) + ":" + role);
            }
            Log.InfoOnce("draftroles:" + guild, "draft roles: " + guild + " " + starters + " Starter + " + secondaries +
                                            " Secondary slots [" + string.Join(", ", named.ToArray()) + "].");
        }

        /// <summary>The draft group the deal gives this building, if the tier shuffle assigned one.</summary>
        internal static bool TryDraftRole(int tagId, out string role)
        {
            ResolveTags();
            return _draftRoles.TryGetValue(tagId, out role);
        }

        static int _templeUnit = int.MinValue;

        /// <summary>All four Temple wings share one key, so the deal keeps them together.</summary>
        static int TempleUnit(int tag)
        {
            var tagType = GameApi.FindType("GameTag");
            var name = tagType == null ? null : Enum.GetName(tagType, tag);
            if (name == null || !name.StartsWith("Temple", StringComparison.Ordinal) || !name.EndsWith("Wing", StringComparison.Ordinal)) return tag;
            if (_templeUnit == int.MinValue) _templeUnit = tag;
            return _templeUnit;
        }

        /// <summary>Log how many tags each step of a guild unlocks, so an empty step shows up at once.</summary>
        static void LogBundleSizes(string guild, int count)
        {
            var sizes = new List<int>();
            foreach (var heirlooms in new[] { false, true })
            {
                var parts = new List<string>();
                if (!heirlooms && TiersShuffled(guild))
                {
                    var deal = ShuffledBuildings(guild, count);
                    parts.Add("base=" + deal[0].Count);
                    // Early milestones only draft Starter, then Secondary, buildings (CanAddToDraftingPool).
                    var groups = new List<string>();
                    foreach (var slot in deal) groups.Add(CountGroup(slot, "Starter") + "/" + CountGroup(slot, "Secondary"));
                    Log.InfoOnce("draftgroups:" + guild, "draft groups: " + guild + " dealt base/T1-T4 Starter/Secondary [" + string.Join(" ", groups.ToArray()) + "].");
                }
                for (var b = 1; b <= BundleCount(guild, heirlooms); b++)
                {
                    BundleTags(guild, count, heirlooms, b, sizes);
                    parts.Add((heirlooms ? "H" : "T") + b + "=" + sizes.Count);
                }
                Log.InfoOnce("bundles:" + guild + ":" + heirlooms, "bundles: " + guild + (heirlooms ? " heirlooms " : " buildings ") +
                                                               string.Join(" ", parts.ToArray()) + ".");
            }
        }

        static bool TryParseTier(string item, string prefix, out string guild, out int tier)
        {
            guild = null;
            tier = 0;

            if (!item.StartsWith(prefix, StringComparison.Ordinal)) return false;

            var remainder = item.Substring(prefix.Length);
            var dot = remainder.LastIndexOf('.');
            if (dot <= 0 || dot == remainder.Length - 1) return false;

            guild = remainder.Substring(0, dot);
            var tierText = remainder.Substring(dot + 1);
            // Buildings use T1..T4 (T1..T6 for Neutral); heirlooms use H1..H2 (worlds/combolands/data.py).
            var letter = prefix == HeirloomsPrefix ? 'H' : 'T';
            if (tierText.Length < 2 || char.ToUpperInvariant(tierText[0]) != letter) return false;

            int parsed;
            if (!int.TryParse(tierText.Substring(1), out parsed)) return false;
            if (parsed < 1 || parsed > BundleCount(guild, prefix == HeirloomsPrefix)) return false;

            tier = parsed;
            return true;
        }

        /// <summary>Force tag resolution on the next read; call on scene change and after Rebuild.</summary>
        internal static void InvalidateTagCache()
        {
            _tagsResolved = false;
            _claimedResolved = false;
        }

        // ---- queries used by the Harmony patches ----

        internal static bool BuildingGranted(int tagId)
        {
            ResolveTags();
            if (_buildingTags.Contains(tagId)) return true;
            // Not claimed by any guild track: not ours to gate, so leave it to vanilla.
            return !_claimedBuildings.Contains(tagId);
        }

        /// <summary>
        /// A claimed heirloom is AP's to grant. An unclaimed one keeps vanilla's answer: vanilla only
        /// unlocks heirlooms through guild tracks, so an heirloom on no track is content the game keeps
        /// switched off (ToyBoat, unlocalised and with an empty tooltip, in the 2026-12-11 rehearsal).
        /// </summary>
        internal static bool HeirloomGranted(int tagId, bool vanilla)
        {
            ResolveTags();
            if (_heirloomTags.Contains(tagId)) return true;
            return !_claimedHeirlooms.Contains(tagId) && vanilla;
        }

        /// <summary>
        /// "next: tier 2" / "next: heirlooms 1" for a guild's next unfound step, short enough for the end
        /// screens, or null when every step this seed ships has been found (or the guild has no steps).
        /// </summary>
        internal static string NextStepText(string guild)
        {
            var pool = ApState.Data.ItemPool;
            var item = ProgressivePrefix + guild;
            int total;
            if (pool == null || !pool.TryGetValue(item, out total)) return null;
            var got = 0;
            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) if (received[i] == item) got++;
            if (got >= total) return null;
            var steps = StepsFor(guild);
            var next = StartingSteps(guild) + got;
            if (next >= steps.Count) return null;
            // Compact: the end screens give this one short line (a long label wrapped over the level).
            var step = steps[next];
            if (step.Length > 1 && step[0] == 'T') return "next: tier " + step.Substring(1);
            if (step.Length > 1 && step[0] == 'H') return "next: heirlooms " + step.Substring(1);
            return "next: " + StepLabel(guild, step);
        }

        /// <summary>The highest building tier (0-4) held for a guild, from its expanded steps.</summary>
        internal static int HighestBuildingTier(string guild)
        {
            ResolveTags();
            for (var tier = 4; tier >= 1; tier--)
            {
                if (_tierItems.Contains(BuildingsPrefix + guild + ".T" + tier)) return tier;
            }
            return 0;
        }

        internal static bool GuildGranted(string guild)
        {
            if (string.IsNullOrEmpty(guild)) return false;
            // Neutral is the base faction every run has: never seeded, never an item. Its starting
            // heirlooms hold the Bookshelf, the Jewellery Box, the Uncommon Tome and most gems
            // (DESIGN 13, row 48), so they must come with it from the start, as in vanilla.
            if (string.Equals(guild, "Neutral", StringComparison.Ordinal)) return true;
            // The secret guilds are earned by their first vote's check (row 85).
            if (string.Equals(guild, "Arcane", StringComparison.Ordinal) && ApState.IsDone("Unlock.Arcane")) return true;
            if (string.Equals(guild, "Rogues", StringComparison.Ordinal) && ApState.IsDone("Unlock.Rogues")) return true;
            return _seededGuilds.Contains(guild) || _guilds.Contains(guild);
        }

        internal static bool MechanicGranted(string mechanic)
        {
            if (string.IsNullOrEmpty(mechanic)) return false;
            if (Array.IndexOf(AlwaysAvailableMechanics, mechanic) >= 0) return true;
            if (PaintGate.MakingPaint && string.Equals(mechanic, "BuildingSupplies", StringComparison.Ordinal)) return true;
            return HasMechanic(mechanic);
        }

        static bool HasMechanic(string mechanic)
        {
            // Vanilla's two special paints are one Advanced Paints unlock under AP (DESIGN 13, row 53).
            if (string.Equals(mechanic, "RainbowPaint", StringComparison.Ordinal) ||
                string.Equals(mechanic, "GhostPaint", StringComparison.Ordinal))
            {
                return HasMechanic("AdvancedPaints");
            }

            // Always on under AP: runs start with one consumable slot (DESIGN 13, row 26), and vanilla's
            // derivation (any of Blueprints/BuildingSupplies/Potions) hid the panel and that slot until
            // one arrived. Council favours are consumables too, so the slot is useful early.
            if (string.Equals(mechanic, "Consumables", StringComparison.Ordinal)) return true;

            ResolveTags();
            return _mechanics.Contains(mechanic) || _freeMechanics.Contains(mechanic) || _baselineMechanics.Contains(mechanic);
        }

        internal static bool AnyShopCardMechanic()
        {
            for (var i = 0; i < ShopCardMechanics.Length; i++)
            {
                if (HasMechanic(ShopCardMechanics[i])) return true;
            }
            return false;
        }

        internal static bool CouncillorGranted(string councillor)
        {
            if (string.IsNullOrEmpty(councillor)) return false;

            // Earned, never items: the first vote's check is the permanent unlock, as in vanilla
            // (DESIGN 13, row 41).
            if (string.Equals(councillor, "Wizard", StringComparison.Ordinal)) return ApState.IsDone("Unlock.Arcane");
            if (string.Equals(councillor, "Spymaster", StringComparison.Ordinal)) return ApState.IsDone("Unlock.Rogues");

            ResolveTags();
            return _councillors.Contains(councillor) || _seededCouncillors.Contains(councillor) ||
                   _baselineCouncillors.Contains(councillor);
        }

        internal static bool IsMajorGuild(string guild)
        {
            return !string.IsNullOrEmpty(guild) && Array.IndexOf(MajorGuilds, guild) >= 0;
        }

        internal static bool IsKnownGuild(string guild)
        {
            if (IsMajorGuild(guild)) return true;
            return !string.IsNullOrEmpty(guild) && Array.IndexOf(OptionalGuilds, guild) >= 0;
        }

        // ---- toasts (DESIGN 16.2: every item must be announced) ----

        internal static string Describe(string item)
        {
            return Names.Shown(DescribeRaw(item));
        }

        static string DescribeRaw(string item)
        {
            if (string.IsNullOrEmpty(item)) return null;
            if (string.Equals(item, RankUp, StringComparison.Ordinal))
            {
                // Say what it unlocked, not when: the rank selector shows it from the next run start.
                // Seeds ship two spares (row 136).
                if (_rankUps > Ids.TopRank) return "Progressive Difficulty: spare (every rank is open)";
                var rank = _rankUps;
                return "Progressive Difficulty: " + (Progression.ProgressionRank)rank + " (rank " + rank + ") now selectable";
            }

            if (string.Equals(item, Rumours.Item, StringComparison.Ordinal)) return "Rumour: the Council has news";
            if (string.Equals(item, CouncilItem, StringComparison.Ordinal))
            {
                var chain = CouncilChainLength;
                if (chain > 0 && _councilCopies > chain) return Filler.Describe(Grants.CouncilItem);
                var members = CouncilMembers();
                if (_councilCopies == 1) return "Council unlocked: " + string.Join(", ", members.ToArray());
                var steps = ApState.Data.CouncilPackSteps;
                if (steps != null && steps.Contains(_councilCopies))
                {
                    return (_councillorPackTier >= 2 ? "Large" : "Small") + " Voting Ballots unlocked";
                }
                return members.Count > 0 ? "Councillor joined: " + members[members.Count - 1] : "Progressive Council";
            }
            if (string.Equals(item, PaintsItem, StringComparison.Ordinal))
            {
                if (_paintCopies == 1) return "Basic Paints unlocked";
                if (_paintCopies == 2 && PaintUnlockCopies >= 2) return "Advanced Paints unlocked";
                return Filler.Describe(PaintsItem);
            }

            string value;
            if (TryPrefix(item, GuildPrefix, out value)) return "Guild unlocked: " + value;
            if (TryPrefix(item, HeirloomsPrefix, out value)) return "Heirlooms unlocked: " + DescribeTier(value);
            if (TryPrefix(item, BuildingsPrefix, out value)) return "Buildings unlocked: " + DescribeTier(value);
            if (TryPrefix(item, CouncillorPrefix, out value))
            {
                return _councilCopies > 0
                    ? "Councillor joined: " + value
                    : "Councillor " + value + " will join when the Council unlocks";
            }
            if (TryPrefix(item, MechanicPrefix, out value))
            {
                var shown = Names.DisplayItem(item);
                return (shown != item ? shown : Ui.Spaced(value)) + " unlocked";
            }
            if (item == Slots.RewindItem)
            {
                var copies = 0;
                var received = ApState.Data.Received;
                for (var i = 0; i < received.Count; i++) if (received[i] == item) copies++;
                return copies > Slots.RewindUnlockCopies
                    ? Filler.Describe(item)
                    : "Progressive Extra Weeks: +1 extra week per run";
            }
            if (Filler.IsFiller(item)) return Filler.Describe(item);
            if (IsGuildItem(item))
            {
                var guild = item.Substring(ProgressivePrefix.Length);
                var steps = StepsFor(guild);
                var index = StartingSteps(guild) + GuildCopies(guild) - 1;
                return guild + ": " + (index >= 0 && index < steps.Count ? StepLabel(guild, steps[index]) : "upgraded") + " unlocked";
            }
            if (string.Equals(item, HeirloomPack, StringComparison.Ordinal))
            {
                return (_heirloomPackTier >= 2 ? "Large" : "Small") + " Heirloom Chests unlocked";
            }
            if (string.Equals(item, Blueprints, StringComparison.Ordinal))
            {
                if (_blueprintPackTier <= 0) return "Blueprints unlocked";
                return BlueprintPackName(_blueprintPackTier) + " Blueprint Satchels unlocked";
            }

            if (string.Equals(item, SlotHeirloom, StringComparison.Ordinal)) return "Heirloom slot +1";
            if (string.Equals(item, SlotConsumable, StringComparison.Ordinal)) return "Consumable slot +1";
            if (string.Equals(item, ShopSlotIndividual, StringComparison.Ordinal)) return "Shop slot +1";
            if (string.Equals(item, ShopSlotPack, StringComparison.Ordinal)) return "Shop pack slot +1";

            return "Unknown item: " + item;
        }

        /// <summary>The rarity of the Nth blueprint pack, 1 to 4.</summary>
        internal static string BlueprintPackName(int tier)
        {
            var tiers = new[] { "Common", "Uncommon", "Rare", "Masterwork" };
            return tiers[Math.Max(1, Math.Min(tier, tiers.Length)) - 1];
        }

        static string DescribeTier(string guildAndTier)
        {
            var dot = guildAndTier.LastIndexOf('.');
            if (dot <= 0) return guildAndTier;

            var guild = guildAndTier.Substring(0, dot);
            var tier = guildAndTier.Substring(dot + 1);
            return guild + " " + tier.ToUpperInvariant();
        }

        static string Fingerprint()
        {
            return "r" + _rankUps +
                   "|g" + Join(_guilds) +
                   "|s" + Join(_seededGuilds) +
                   "|m" + Join(_mechanics) +
                   "|c" + Join(_councillors) +
                   "|t" + Join(_tierItems);
        }

        static string Join(IEnumerable<string> values)
        {
            var list = values.ToList();
            list.Sort(StringComparer.Ordinal);
            return string.Join(",", list.ToArray());
        }
    }
}
