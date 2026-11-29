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
    /// Item ids follow DESIGN 11.2: "Rank Up", "Guild.&lt;Name&gt;", "Buildings.&lt;G&gt;.&lt;Tn&gt;",
    /// "Heirlooms.&lt;G&gt;.&lt;Tn&gt;", "Councillor.&lt;Name&gt;", "Mechanic.&lt;Name&gt;",
    /// "Slot.Heirloom", "Slot.Consumable", "ShopSlot.Individual", "ShopSlot.Pack",
    /// "PackKind.&lt;Kind&gt;", "PotionKind.&lt;Family&gt;", "Utility.Reroll|Remove|Dismiss".
    /// An unrecognised id is logged once and ignored; it never throws.
    ///
    /// Main thread only: every Harmony patch that reads this runs on the Unity main thread.
    /// </summary>
    internal static class Grants
    {
        internal const string RankUp = "Rank Up";
        internal const string GuildPrefix = "Guild.";
        internal const string BuildingsPrefix = "Buildings.";
        internal const string HeirloomsPrefix = "Heirlooms.";
        internal const string CouncillorPrefix = "Councillor.";
        internal const string MechanicPrefix = "Mechanic.";
        internal const string PackKindPrefix = "PackKind.";
        internal const string PotionKindPrefix = "PotionKind.";
        internal const string SlotHeirloom = "Slot.Heirloom";
        internal const string SlotConsumable = "Slot.Consumable";
        internal const string ShopSlotIndividual = "ShopSlot.Individual";
        internal const string ShopSlotPack = "ShopSlot.Pack";
        internal const string UtilityReroll = "Utility.Reroll";
        internal const string UtilityRemove = "Utility.Remove";
        internal const string UtilityDismiss = "Utility.Dismiss";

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
        static readonly string[] AlwaysAvailableMechanics = { "Shop", "Ranks" };

        // ---- derived state, all recomputed by Rebuild ----
        static int _rankUps;
        static readonly HashSet<string> _guilds = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _seededGuilds = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _councillors = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _mechanics = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _packKinds = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> _potionKinds = new HashSet<string>(StringComparer.Ordinal);
        static readonly List<string> _tierItems = new List<string>();
        static readonly HashSet<int> _buildingTags = new HashSet<int>();
        static readonly HashSet<int> _heirloomTags = new HashSet<int>();
        static readonly HashSet<string> _unknownItems = new HashSet<string>(StringComparer.Ordinal);

        static int _heirloomSlots;
        static int _consumableSlots;
        static int _shopIndividuals;
        static int _shopPacks;
        static int _rerolls;
        static int _removes;
        static int _dismisses;

        static bool _tagsResolved;
        static bool _claimedResolved;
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

        internal static string CounterSummary()
        {
            return "slots +" + _heirloomSlots + "/+" + _consumableSlots +
                   ", shop +" + _shopIndividuals + "/+" + _shopPacks +
                   ", utility +" + _rerolls + "/+" + _removes + "/+" + _dismisses +
                   ", packs " + _packKinds.Count + ", potions " + _potionKinds.Count;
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
            _mechanics.Clear();
            _packKinds.Clear();
            _potionKinds.Clear();
            _tierItems.Clear();
            _heirloomSlots = 0;
            _consumableSlots = 0;
            _shopIndividuals = 0;
            _shopPacks = 0;
            _rerolls = 0;
            _removes = 0;
            _dismisses = 0;
            _tagsResolved = false;
            _claimedResolved = false;
            _claimedBuildings.Clear();
            _claimedHeirlooms.Clear();
            _buildingTags.Clear();
            _heirloomTags.Clear();

            var seeded = ApState.Data.SeededGuilds;
            if (seeded != null)
            {
                for (var i = 0; i < seeded.Count; i++)
                {
                    if (!string.IsNullOrEmpty(seeded[i])) _seededGuilds.Add(seeded[i]);
                }
            }

            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) Parse(received[i]);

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

        static void Parse(string item)
        {
            if (string.IsNullOrEmpty(item)) return;

            if (string.Equals(item, RankUp, StringComparison.Ordinal))
            {
                _rankUps++;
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
                _councillors.Add(value);
                return;
            }
            if (TryPrefix(item, MechanicPrefix, out value))
            {
                if (Array.IndexOf(AlwaysAvailableMechanics, value) >= 0)
                {
                    Log.Once("redundant:" + item, "item '" + item + "' is redundant: that mechanic is always available.");
                }
                _mechanics.Add(value);
                return;
            }
            if (TryPrefix(item, PackKindPrefix, out value))
            {
                _packKinds.Add(value);
                return;
            }
            if (TryPrefix(item, PotionKindPrefix, out value))
            {
                _potionKinds.Add(value);
                return;
            }

            if (string.Equals(item, SlotHeirloom, StringComparison.Ordinal)) { _heirloomSlots++; return; }
            if (string.Equals(item, SlotConsumable, StringComparison.Ordinal)) { _consumableSlots++; return; }
            if (string.Equals(item, ShopSlotIndividual, StringComparison.Ordinal)) { _shopIndividuals++; return; }
            if (string.Equals(item, ShopSlotPack, StringComparison.Ordinal)) { _shopPacks++; return; }
            if (string.Equals(item, UtilityReroll, StringComparison.Ordinal)) { _rerolls++; return; }
            if (string.Equals(item, UtilityRemove, StringComparison.Ordinal)) { _removes++; return; }
            if (string.Equals(item, UtilityDismiss, StringComparison.Ordinal)) { _dismisses++; return; }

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

                foreach (var position in TierPositions(track.Count, tier))
                {
                    if (!GameApi.GetGuildLevelTags(guild, position, buildingIds, heirloomIds)) continue;

                    var source = heirlooms ? heirloomIds : buildingIds;
                    for (var j = 0; j < source.Count; j++) target.Add(source[j]);
                }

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
        ///  2. GRANT the baseline content of guilds the player actually has: StartingBuildings,
        ///     StartingHeirlooms and TagsToUnlockInvisibly. Without this the draft pool is empty at
        ///     seed start, because tier 1 is an item and the player begins with none.
        /// </summary>
        static void ResolveBaseline()
        {
            if (_claimedResolved) return;
            _claimedResolved = true;

            var buildingIds = new List<int>();
            var heirloomIds = new List<int>();

            for (var g = 0; g < GameApi.AllGuildNames.Length; g++)
            {
                var guild = GameApi.AllGuildNames[g];
                var track = GameApi.GetGuildTrack(guild);
                if (track == null || !track.Valid) continue;

                for (var position = 0; position < track.Count; position++)
                {
                    if (!GameApi.GetGuildLevelTags(guild, position, buildingIds, heirloomIds)) continue;
                    for (var i = 0; i < buildingIds.Count; i++) _claimedBuildings.Add(buildingIds[i]);
                    for (var i = 0; i < heirloomIds.Count; i++) _claimedHeirlooms.Add(heirloomIds[i]);
                }

                // Baseline is granted only for guilds the player actually has.
                if (!GuildGranted(guild)) continue;

                GameApi.ReadTagList(track.Config, Symbols.StartingBuildings, buildingIds, heirloomIds);
                for (var i = 0; i < buildingIds.Count; i++) { _claimedBuildings.Add(buildingIds[i]); _buildingTags.Add(buildingIds[i]); }
                for (var i = 0; i < heirloomIds.Count; i++) { _claimedHeirlooms.Add(heirloomIds[i]); _heirloomTags.Add(heirloomIds[i]); }

                GameApi.ReadTagList(track.Config, Symbols.TagsToUnlockInvisibly, buildingIds, heirloomIds);
                for (var i = 0; i < buildingIds.Count; i++) { _claimedBuildings.Add(buildingIds[i]); _buildingTags.Add(buildingIds[i]); }
                for (var i = 0; i < heirloomIds.Count; i++) { _claimedHeirlooms.Add(heirloomIds[i]); _heirloomTags.Add(heirloomIds[i]); }
            }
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
            if (tierText.Length < 2 || (tierText[0] != 'T' && tierText[0] != 't')) return false;

            int parsed;
            if (!int.TryParse(tierText.Substring(1), out parsed)) return false;
            if (parsed < 1 || parsed > 4) return false;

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

        internal static bool HeirloomGranted(int tagId)
        {
            ResolveTags();
            if (_heirloomTags.Contains(tagId)) return true;
            return !_claimedHeirlooms.Contains(tagId);
        }

        internal static bool GuildGranted(string guild)
        {
            if (string.IsNullOrEmpty(guild)) return false;
            return _seededGuilds.Contains(guild) || _guilds.Contains(guild);
        }

        internal static bool MechanicGranted(string mechanic)
        {
            if (string.IsNullOrEmpty(mechanic)) return false;
            if (Array.IndexOf(AlwaysAvailableMechanics, mechanic) >= 0) return true;
            return _mechanics.Contains(mechanic);
        }

        internal static bool CouncillorGranted(string councillor)
        {
            return !string.IsNullOrEmpty(councillor) && _councillors.Contains(councillor);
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
            if (string.IsNullOrEmpty(item)) return null;
            if (string.Equals(item, RankUp, StringComparison.Ordinal)) return "Rank Up — applies from the next run";

            string value;
            if (TryPrefix(item, GuildPrefix, out value)) return "Guild unlocked: " + value;
            if (TryPrefix(item, HeirloomsPrefix, out value)) return "Heirlooms unlocked: " + DescribeTier(value);
            if (TryPrefix(item, BuildingsPrefix, out value)) return "Buildings unlocked: " + DescribeTier(value);
            if (TryPrefix(item, CouncillorPrefix, out value)) return "Councillor: " + value;
            if (TryPrefix(item, MechanicPrefix, out value)) return "Mechanic: " + value;
            if (TryPrefix(item, PackKindPrefix, out value)) return "Shop pack unlocked: " + value;
            if (TryPrefix(item, PotionKindPrefix, out value)) return "Potion family unlocked: " + value;

            if (string.Equals(item, SlotHeirloom, StringComparison.Ordinal)) return "Heirloom slot +1";
            if (string.Equals(item, SlotConsumable, StringComparison.Ordinal)) return "Consumable slot +1";
            if (string.Equals(item, ShopSlotIndividual, StringComparison.Ordinal)) return "Shop slot +1";
            if (string.Equals(item, ShopSlotPack, StringComparison.Ordinal)) return "Shop pack slot +1";
            if (string.Equals(item, UtilityReroll, StringComparison.Ordinal)) return "Reroll +1";
            if (string.Equals(item, UtilityRemove, StringComparison.Ordinal)) return "Remove +1";
            if (string.Equals(item, UtilityDismiss, StringComparison.Ordinal)) return "Dismiss +1";

            return "Unknown item: " + item;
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
