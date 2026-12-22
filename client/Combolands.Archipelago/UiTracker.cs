using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The AP window's Checks and Items tabs: what remains, grouped by kind.
    ///
    /// Locations come from the server at login and items from slot_data's <c>item_pool</c>; both are
    /// kept in the sidecar so the tabs still work offline. Display only: nothing here feeds logic.
    /// </summary>
    internal static partial class Ui
    {
        struct Group
        {
            internal string Title;
            internal int Done;
            internal int Total;
            internal List<Row> Lines;
        }

        /// <summary>
        /// One line of a group. <see cref="Item"/> is the AP item name behind an Items-tab line: its
        /// hints are listed under it, and <see cref="Missing"/> lines get a Hint button (rows 75-76).
        /// </summary>
        struct Row
        {
            internal string Text;
            internal string Item;
            internal bool Missing;
            /// <summary>Plain text to sort by (the label without colour tags); null keeps the given order.</summary>
            internal string Key;
            /// <summary>A check already made: muted and struck through, below the ones still to do (row 102).</summary>
            internal bool Done;

            internal Row(string text, string item = null, bool missing = false, string key = null, bool done = false)
            {
                Done = done;
                Text = text;
                Item = item;
                Missing = missing;
                Key = key;
            }
        }

        // Groups whose locations arrive in an arbitrary order; the rest (milestones by city size, win
        // counts, ranks, depths, amounts) already come in a meaningful order from the world.
        static readonly string[] AlphabeticalLocationGroups = { "Quest.", "Council." };

        // The game's guild order (achievements/guild UI), not alphabetical: Agricultural, Frontier,
        // Martial, Commercial, Marine, Industrial, Civic, then the non-selectable tracks.
        static readonly string[] GuildOrder =
        {
            "Agricultural", "Frontier", "Martial", "Commercial", "Marine", "Industrial", "Civic",
            "Neutral", "Arcane", "Rogues",
        };

        static int GuildRank(string guild)
        {
            var index = Array.IndexOf(GuildOrder, guild);
            return index >= 0 ? index : GuildOrder.Length;
        }

        /// <summary>Sort rows [start, end) by Key, comparing digit runs as numbers ("2" before "10").</summary>
        static void SortRows(List<Row> rows, int start)
        {
            if (rows.Count - start < 2) return;
            var tail = rows.GetRange(start, rows.Count - start);
            tail.Sort((a, b) => NaturalCompare(a.Key ?? "", b.Key ?? ""));
            rows.RemoveRange(start, rows.Count - start);
            rows.AddRange(tail);
        }

        static int NaturalCompare(string a, string b)
        {
            int i = 0, j = 0;
            while (i < a.Length && j < b.Length)
            {
                if (char.IsDigit(a[i]) && char.IsDigit(b[j]))
                {
                    var si = i; while (i < a.Length && char.IsDigit(a[i])) i++;
                    var sj = j; while (j < b.Length && char.IsDigit(b[j])) j++;
                    var na = long.Parse(a.Substring(si, i - si));
                    var nb = long.Parse(b.Substring(sj, j - sj));
                    if (na != nb) return na.CompareTo(nb);
                    continue;
                }
                var c = char.ToLowerInvariant(a[i]).CompareTo(char.ToLowerInvariant(b[j]));
                if (c != 0) return c;
                i++; j++;
            }
            return (a.Length - i).CompareTo(b.Length - j);
        }

        static readonly HashSet<string> Expanded = new HashSet<string>(StringComparer.Ordinal);
        static readonly HashSet<string> SearchExpanded = new HashSet<string>(StringComparer.Ordinal);
        static string _checksSearch = "";
        static string _itemsSearch = "";
        static Vector2 _checksScroll;
        static Vector2 _itemsScroll;

        static void DrawTrackerSearchBar(ref string checksSearch, ref string itemsSearch)
        {
            var tab = _tab;
            var query = tab == 1 ? _checksSearch : _itemsSearch;
            var fieldHeight = SearchHeight();
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("TrackerSearch");
            var next = GUILayout.TextField(query ?? "", _searchStyle, GUILayout.ExpandWidth(true), GUILayout.Height(fieldHeight));
            var fieldRect = GUILayoutUtility.GetLastRect();
            GUI.SetNextControlName(null);
            if (!string.Equals(next, query, StringComparison.Ordinal))
            {
                query = next;
                if (tab == 1) _checksSearch = next;
                else _itemsSearch = next;
                _checksScroll = Vector2.zero;
                _itemsScroll = Vector2.zero;
            }
            if (string.IsNullOrEmpty(query) && Event.current.type == EventType.Repaint)
            {
                GUI.Label(fieldRect, tab == 1 ? "Search checks..." : "Search items...", _searchPlaceholderStyle);
            }
            GUILayout.Space(6f * Theme.Scale);
            GUI.enabled = !string.IsNullOrEmpty(query);
            if (GameButton("Clear search", false, GUILayout.Width(112f * Theme.Scale), GUILayout.Height(fieldHeight)))
            {
                if (tab == 1) _checksSearch = "";
                else _itemsSearch = "";
                _checksScroll = Vector2.zero;
                _itemsScroll = Vector2.zero;
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        /// <summary>One step taller than a text line: the search field and Clear button share it.</summary>
        static float SearchHeight()
        {
            return LineHeight() + 4f * Theme.Scale;
        }

        // Order and titles of the location groups, by name prefix. A group can collect several
        // prefixes with '|'; Temple, Collections, Secret guilds and Challenges share the bottom
        // Challenges group (row 151).
        static readonly string[][] LocationGroups =
        {
            new[] { "Pair.", "Pairs" },
            new[] { "Rank.", "Difficulty ranks" },
            new[] { "Milestone.", "Milestones" },
            new[] { "Quest.", "Council requests" },
            new[] { "Faction.", "Guild wins" },
            new[] { "Endless.", "Endless" },
            new[] { "Score.", "Run score" },
            new[] { "Hold.", "Stockpiles" },
            new[] { "Council.", "Councillor top tiers" },
            new[] { "Clear.", "Full clears" },
            new[] { "Reward.", "Council rewards" },
            new[] { "Buildings.", "Buildings on the map" },
            new[] { "Activations.", "Triggers in one week" },
            new[] { "Multiplier.", "Building multiplier" },
            new[] { "Cache.", "Shop caches" },
            new[] { "Temple.|Collection.|Unlock.|Challenge.", "Challenges" },
        };

        static string[] Prefixes(string descriptor)
        {
            return descriptor.Split('|');
        }

        /// <summary>The first prefix in <paramref name="descriptor"/> matching <paramref name="name"/>, or null.</summary>
        static string MatchPrefix(string descriptor, string name)
        {
            var prefixes = Prefixes(descriptor);
            for (var i = 0; i < prefixes.Length; i++)
            {
                if (name.StartsWith(prefixes[i], StringComparison.Ordinal)) return prefixes[i];
            }
            return null;
        }

        static void DrawChecksTab()
        {
            var all = ApState.Data.AllLocations;
            if (all == null || all.Count == 0)
            {
                GUILayout.Label("Connect once to load this seed's checks.", _mutedStyle);
                return;
            }

            var groups = new List<Group>();
            for (var g = 0; g < LocationGroups.Length; g++)
            {
                var descriptor = LocationGroups[g][0];
                var group = new Group { Title = LocationGroups[g][1], Lines = new List<Row>() };
                var done = new List<Row>();
                var readings = new HashSet<string>(StringComparer.Ordinal);
                var ordered = descriptor == "Buildings." ? InRungOrder(all, descriptor)
                    : descriptor == "Pair." || descriptor == "Faction." ? InGuildOrder(all, descriptor)
                    : all;
                for (var i = 0; i < ordered.Count; i++)
                {
                    var name = ordered[i];
                    var prefix = MatchPrefix(descriptor, name);
                    if (prefix == null) continue;

                    group.Total++;
                    if (ApState.IsDone(name))
                    {
                        group.Done++;
                        var finished = LocationLabel(name, prefix, false);
                        done.Add(new Row(Paint(finished, MutedColor, false), key: finished, done: true));
                    }
                    else
                    {
                        var open = GroupIsOpen(group, !string.IsNullOrEmpty(_checksSearch));
                        var label = LocationLabel(name, prefix) + (open ? ReadingSuffix(name, prefix, readings) : "");
                        group.Lines.Add(new Row(CheckTags(label, HintedSuffix(name)),
                                                key: LocationLabel(name, prefix, false)));
                    }
                }
                if (Array.IndexOf(AlphabeticalLocationGroups, descriptor) >= 0)
                {
                    SortRows(group.Lines, 0);
                    SortRows(done, 0);
                }
                group.Lines.AddRange(done);
                if (group.Total > 0) groups.Add(group);
            }

            GUILayout.Label(RunProgress.RunIsLive() ? "In brackets: your progress in this run." : "Start a run to see your progress.", _mutedStyle);
            DrawGroups(groups, "remaining", _checksSearch, ref _checksSearch, ref _checksScroll);
        }

        /// <summary>One ladder's rungs by size, with Fill last: rungs added later have later ids (row 135).</summary>
        static List<string> InRungOrder(List<string> all, string prefix)
        {
            var rungs = all.FindAll(name => name.StartsWith(prefix, StringComparison.Ordinal));
            rungs.Sort((a, b) => Rung(a, prefix).CompareTo(Rung(b, prefix)));
            return rungs;
        }

        static int Rung(string name, string prefix)
        {
            int size;
            return int.TryParse(name.Substring(prefix.Length), out size) ? size : int.MaxValue;
        }

        /// <summary>Pairs and guild wins in the game's guild order rather than alphabetical.</summary>
        static List<string> InGuildOrder(List<string> all, string prefix)
        {
            var names = all.FindAll(name => name.StartsWith(prefix, StringComparison.Ordinal));
            names.Sort((a, b) =>
            {
                var byGuild = GuildKey(a, prefix).CompareTo(GuildKey(b, prefix));
                return byGuild != 0 ? byGuild : string.CompareOrdinal(a, b);
            });
            return names;
        }

        static int GuildKey(string name, string prefix)
        {
            var rest = name.Substring(prefix.Length);
            if (prefix == "Faction.") return GuildRank(rest);
            var parts = rest.Split('.');
            if (parts.Length != 2) return int.MaxValue;
            var first = GuildRank(parts[0]);
            var second = GuildRank(parts[1]);
            if (first > second)
            {
                var swap = first;
                first = second;
                second = swap;
            }
            return first * 100 + second;
        }

        // Groups that count one thing towards several checks: the number goes on the next unfinished rung.
        static readonly string[] LadderGroups = { "Rank.", "Endless.", "Score.", "Hold.", "Buildings.", "Activations.", "Multiplier." };

        /// <summary>
        /// "   (12 now)": this run's progress towards a check (rows 102 and 127). A ladder shows it once, on
        /// its next unfinished rung; <paramref name="shown"/> holds the ladders already done.
        /// </summary>
        static string ReadingSuffix(string name, string prefix, HashSet<string> shown)
        {
            if (Array.IndexOf(LadderGroups, prefix) >= 0)
            {
                // Each stockpile is a ladder of its own, and filling the map is not a rung of the building counts.
                var ladder = prefix == "Hold." ? name.Substring(prefix.Length).Split('.')[0] : name == "Buildings.Fill" ? name : prefix;
                if (!shown.Add(ladder)) return "";
            }
            var reading = RunProgress.Reading(name, prefix);
            return string.IsNullOrEmpty(reading) ? "" : "   " + Paint("(" + reading + ")", MutedColor, false);
        }

        /// <summary>"wanted: Bob's Hookshot" when another player's hint points at this check (row 75).</summary>
        static string HintedSuffix(string location)
        {
            var hint = Hints.AtMyLocation(location);
            if (hint == null) return "";
            var whose = hint.Mine ? "your " : hint.Receiver + "'s ";
            var colour = hint.Status == global::Archipelago.MultiClient.Net.Enums.HintStatus.Priority ? RankUpColor : GoalColor;
            return Paint("wanted: " + whose + hint.Item, colour, false);
        }

        /// <summary>
        /// Small, dedicated-line check tags (goal / wanted), kept distinct from the normal check label
        /// and from each other (Alice, 2026-12-21).
        /// </summary>
        static string CheckTags(string text, string wanted)
        {
            if (string.IsNullOrEmpty(wanted)) return text;
            return text + "\n      " + wanted;
        }

        /// <summary>One of our location names in the Checks tab's wording ("Win 3 runs").</summary>
        internal static string FriendlyLocation(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            for (var g = 0; g < LocationGroups.Length; g++)
            {
                var prefix = MatchPrefix(LocationGroups[g][0], name);
                if (prefix != null)
                {
                    return LocationLabel(name, prefix, false);
                }
            }
            return name;
        }

        static string LocationLabel(string name, string prefix, bool tags = true)
        {
            return Names.Shown(LocationLabelRaw(name, prefix, tags));
        }

        static string LocationLabelRaw(string name, string prefix, bool tags)
        {
            var rest = name.Substring(prefix.Length);
            switch (prefix)
            {
                case "Pair.":
                {
                    var parts = rest.Split('.');
                    if (parts.Length == 2 && GuildRank(parts[1]) < GuildRank(parts[0]))
                    {
                        var swap = parts[0];
                        parts[0] = parts[1];
                        parts[1] = swap;
                    }
                    return string.Join(" + ", parts) + (tags && IsRequiredPair(name) ? "\n      " + Paint("goal", GoalColor, false) : "");
                }
                case "Rank.": return "Win at rank " + rest + " or higher";
                case "Endless.": return "Finish " + rest + (rest == "1" ? " Endless stage" : " Endless stages");
                case "Temple.": return "Build all four Temple wings";
                case "Collection.": return rest == "Bookshelf" ? "Fill the Bookshelf" : "Fill the Jewellery Box";
                case "Score.": return "Score " + rest + " or more in one run";
                case "Hold.":
                {
                    var parts = rest.Split('.');
                    var resource = parts[0] == "Dismisses" ? "dismisses" : parts[0].ToLowerInvariant();
                    return "Hold " + (parts.Length > 1 ? parts[1] : "?") + " " + resource + " at once";
                }
                case "Council.": return "Max out the " + rest;
                case "Cache.": return "Shop cache " + rest.Substring(rest.LastIndexOf('.') + 1).TrimStart('0');
                case "Faction.": return "Win with " + rest;
                case "Reward.": return "Council reward " + rest.Substring(rest.LastIndexOf('.') + 1).TrimStart('0');
                case "Buildings.": return rest == "Fill" ? "Fill the map (every buildable tile)" : "Have " + rest + " buildings at once";
                case "Activations.": return rest + " trigger" + (rest == "1" ? "" : "s") + " in one week";
                case "Multiplier.": return "A building at x" + rest + " multiplier";
                case "Challenge.":
                    switch (rest)
                    {
                        case "BanAll": return "Dismiss every building in your pool";
                        case "NineGuilds": return "Build from all nine guilds in one run";
                        case "Enchant10": return "Reach x10 Enchantment";
                        case "Negative10000": return "End a week at -10,000 points or lower";
                        case "NoTurns": return "Finish a milestone without using a week";
                        case "Pyres": return "Have 20 Effigy Pyres at once";
                        case "Slums": return "Have 25 Slums at once";
                        case "Rails": return "Connect 20 Railways";
                        case "Portals": return "Have 3 Portals at once";
                        case "Plaza": return "Put 8 of the same building next to a Plaza";
                        case "Walls": return "Enclose 25 tiles with Walls";
                        case "Palisades": return "Enclose 36 tiles with Palisades";
                        case "Chests": return "Have 20 Treasure Chests at once";
                        case "Flowers": return "Have 50 Flowers at once";
                        case "NoNature": return "Remove all Nature from the map";
                        case "Quays": return "Connect 20 Quays";
                        case "Hazards": return "Have 5 Hazards at once";
                        case "ThreeAlike": return "Hold 3 of the same heirloom at once";
                        case "BigHazard": return "Get a Hazard to range 7";
                        case "BigStack": return "Hold a blueprint with 20 charges";
                        case "NoShop": return "Win without buying anything from the shop";
                        case "Furniture": return "Gain 10 gold at once from Furniture";
                        case "BrownGold": return "Produce 5 manure in one week";
                        case "Nomadic": return "Have 5 Nomad's Wagons at once";
                        default: return Spaced(rest);
                    }
                case "Unlock.": return rest == "Arcane" ? "Summon the Arcane (first Wizard vote)" : "Summon the Rogues (first Spymaster vote)";
                // The enum says UseSpells; the thing you spend is a potion (Alice, 2026-12-12).
                // Mirrored in the world's QUEST_WORDING so both sides word it the same.
                case "Quest.":
                    switch (rest)
                    {
                        case "UseSpells": return "Use Potions";
                        case "UseBuildingSupplies": return "Use Building Upgrades";
                        case "RerollTimes": return "Gain Rerolls";
                        case "BuildBlueprints": return "Create Blueprints";
                        case "EarnPointsOfCategory": return "Score with a Category";
                        default: return Spaced(rest);
                    }
                case "Milestone.": return "Finish " + MilestoneName(rest);
                case "Clear.": return rest == "AllPairsRank10" ? "All pairs at Rank 10" : rest == "AllPairs" ? "All pairs" : Spaced(rest);
                default: return Spaced(rest);
            }
        }

        static string MilestoneName(string name)
        {
            switch (name)
            {
                case "Dwelling": return "Isolated Dwelling";
                case "Hamlet": return "Tiny Hamlet";
                case "Village": return "Quaint Village";
                default: return Spaced(name);
            }
        }

        static bool IsRequiredPair(string pair)
        {
            var required = Goal.RequiredPairList();
            for (var i = 0; i < required.Count; i++)
            {
                if (string.Equals(required[i], pair, StringComparison.Ordinal)) return true;
            }
            return false;
        }

        static void DrawItemsTab()
        {
            var pool = ApState.Data.ItemPool;
            if (pool == null || pool.Count == 0)
            {
                GUILayout.Label("Connect once to load this seed's items.", _mutedStyle);
                return;
            }

            GUILayout.Label(HintPointsLine(), _mutedStyle);

            var received = new Dictionary<string, int>(StringComparer.Ordinal);
            var list = ApState.Data.Received;
            for (var i = 0; i < list.Count; i++)
            {
                int n;
                received.TryGetValue(list[i], out n);
                received[list[i]] = n + 1;
            }

            // Title, then a name prefix or the exact members.
            var draft = new[] { "Progressive Rerolls", "Progressive Removes", "Progressive Bans", "Mechanic.Skip" };
            var consumables = new[] { "Progressive Potions", "Progressive Supplies", Grants.PaintsItem };
            var shop = new[] { "Mechanic.ShopRefresh" };
            var run = new[] { "Mechanic.Council", "Mechanic.Endless", "Mechanic.ChooseWhenToEndMilestone", "Mechanic.GoldPerWeekEarly" };
            // The first copy of a progressive mechanic is its unlock; every later copy is a gift bundle,
            // so the bundles are counted under Gifts rather than under the mechanic.
            var bundles = new[] { "Progressive Rerolls", "Progressive Removes", "Progressive Bans", "Progressive Potions", "Progressive Supplies" };
            var gifts = new[]
            {
                Filler.GoldPurse, Filler.ExtraWeek, Filler.FreeBlueprint, Filler.FreeHeirloom,
                Filler.FreePack, Rumours.Item,
                "Progressive Rerolls", "Progressive Removes", "Progressive Bans", "Progressive Potions", "Progressive Supplies",
                Grants.CouncilItem, Grants.PaintsItem,
            };
            var kinds = new[]
            {
                Kind("Difficulty", "Progressive Difficulty", null),
                Kind("Guilds", "Guild.", null),
                Kind("Mechanics: draft", "", draft),
                Kind("Mechanics: consumables", "", consumables),
                Kind("Mechanics: run", "", run),
                Kind("Slots", "Slot.", null),
                Kind("Shop", "ShopSlot.", shop),
                Kind("Blueprints", Grants.Blueprints, null),
                Kind("Heirloom Chests", "Progressive Heirloom Pack", null),
                Kind("Extra Weeks", "Progressive Rewind", null),
                Kind("Councillors", "Councillor.", null),
                Kind("Gifts", "", gifts),
            };

            var names = new List<string>(pool.Keys);
            names.Sort(StringComparer.Ordinal);

            var groups = new List<Group>();
            for (var k = 0; k < kinds.Length; k++)
            {
                var kind = kinds[k];
                var group = new Group { Title = kind.Title, Lines = new List<Row>() };

                // Guilds: each progressive item's progress and what comes next, then Arcane and Rogues.
                if (kind.Prefix == "Guild.")
                {
                    AddGuildProgress(ref group, pool, received);
                    AddEarnedGuild(ref group, "Arcane", "Unlock.Arcane", "Wizard");
                    AddEarnedGuild(ref group, "Rogues", "Unlock.Rogues", "Spymaster");
                }
                if (kind.Prefix == "Councillor.")
                {
                    AddCouncilChain(ref group, pool, received);
                    AddStarting(ref group, ApState.Data.SeededCouncillors, "start");
                    AddEarned(ref group, "Wizard", "Unlock.Arcane", "Arcane");
                    AddEarned(ref group, "Spymaster", "Unlock.Rogues", "Rogues");
                }

                // Fixed lines above (guild progress, starting and earned councillors) stay first; the
                // rest sort by the label shown, not the internal item name.
                var sortFrom = group.Lines.Count;
                for (var i = 0; i < names.Count; i++)
                {
                    var name = names[i];
                    if (!InKind(kind, name)) continue;

                    var total = pool[name];
                    int got;
                    received.TryGetValue(name, out got);
                    var bundle = Array.IndexOf(bundles, name) >= 0;
                    var councilChain = string.Equals(name, Grants.CouncilItem, StringComparison.Ordinal);
                    var paintChain = string.Equals(name, Grants.PaintsItem, StringComparison.Ordinal);
                    var asGift = (bundle || councilChain || paintChain) && kind.Title == "Gifts";
                    if (asGift)
                    {
                        // Copies after the unlock: gift bundles after one, Council Votes after the whole chain,
                        // Free Paints after the two paint unlock copies.
                        var unlockCopies = councilChain ? Math.Max(1, Grants.CouncilChainLength)
                                         : paintChain ? Math.Max(1, Grants.PaintUnlockCopies) : 1;
                        total -= unlockCopies;
                        got = Math.Max(0, got - unlockCopies);
                        if (total <= 0) continue;
                    }
                    else if (bundle)
                    {
                        total = 1;
                    }
                    else if (paintChain)
                    {
                        total = Math.Max(1, Math.Min(total, Grants.PaintUnlockCopies));
                        got = Math.Min(got, total);
                    }
                    got = Math.Min(got, total);
                    group.Total += total;
                    group.Done += got;

                    var giftName = councilChain ? Filler.Title(Grants.CouncilItem)
                                 : paintChain ? Filler.Title(Grants.PaintsItem) : Filler.Title(name);
                    var label = asGift ? giftName : ItemLabel(name, kind.Prefix);
                    if (total > 1) label += "  " + got + "/" + total;
                    if (paintChain && !asGift && got < total)
                    {
                        label += "   next: " + (got == 0 ? "Basic Paints" : "Advanced Paints");
                    }
                    if (name == Grants.Blueprints && got < total)
                    {
                        label += "   next: " + (got == 0 ? "Blueprints" : Grants.BlueprintPackName(got));
                    }
                    var text = got >= total ? Paint(label, ItemColor, true) : Paint(label, got > 0 ? Theme.Ink : MutedColor, false);
                    // A hint reveals every copy, so hints and the button live on the unlock's line only.
                    var key = asGift ? giftName : ItemLabel(name, kind.Prefix);
                    group.Lines.Add(asGift ? new Row(text, key: key) : new Row(text, name, got < total, key));
                }
                SortRows(group.Lines, sortFrom);
                if (group.Total > 0) groups.Add(group);
            }

            DrawGroups(groups, "found", _itemsSearch, ref _itemsSearch, ref _itemsScroll);
        }

        struct ItemKind
        {
            internal string Title;
            internal string Prefix;
            internal string[] Members;
        }

        static ItemKind Kind(string title, string prefix, string[] members)
        {
            return new ItemKind { Title = title, Prefix = prefix, Members = members };
        }

        /// <summary>A group's prefix matches its members, and <c>Members</c> can add exceptions (the Shop's refresh).</summary>
        static bool InKind(ItemKind kind, string name)
        {
            if (kind.Members != null && Array.IndexOf(kind.Members, name) >= 0) return true;
            return !string.IsNullOrEmpty(kind.Prefix) && name.StartsWith(kind.Prefix, StringComparison.Ordinal);
        }

        /// <summary>"Industrial  3/7   next: buildings tier 2", one line per progressive guild item.</summary>
        static void AddGuildProgress(ref Group group, Dictionary<string, int> pool, Dictionary<string, int> received)
        {
            var guilds = new List<string>();
            foreach (var name in pool.Keys)
            {
                if (!Grants.IsGuildItem(name)) continue;
                guilds.Add(name.Substring(Grants.ProgressivePrefix.Length));
            }
            guilds.Sort((a, b) =>
            {
                var byGuild = GuildRank(a).CompareTo(GuildRank(b));
                return byGuild != 0 ? byGuild : string.CompareOrdinal(a, b);
            });

            for (var i = 0; i < guilds.Count; i++)
            {
                var guild = guilds[i];
                var item = Grants.ProgressivePrefix + guild;
                var total = pool[item];
                int got;
                received.TryGetValue(item, out got);
                got = Math.Min(got, total);
                group.Total += total;
                group.Done += got;

                var steps = Grants.StepsFor(guild);
                var next = Grants.StartingSteps(guild) + got;
                var seeded = Grants.StartingSteps(guild) > 0;
                var line = Paint(Names.Shown(guild) + "  " + got + "/" + total, got >= total ? ItemColor : (got > 0 || seeded ? Theme.Ink : MutedColor), got > 0 || seeded);
                if (seeded) line += "   " + Paint("start", GoalColor, true);
                if (got < total && next < steps.Count) line += "   " + Paint("next: " + Grants.StepLabel(guild, steps[next]), MutedColor, false);
                group.Lines.Add(new Row(line, item, got < total));
            }
        }

        static void AddStarting(ref Group group, List<string> names, string tag)
        {
            if (names == null) return;
            for (var i = 0; i < names.Count; i++)
            {
                group.Total++;
                group.Done++;
                group.Lines.Add(new Row(Paint(Names.Shown(Spaced(names[i])), ItemColor, true) + "   " + Paint(tag, GoalColor, true)));
            }
        }

        /// <summary>
        /// Row 86: "Council  n/13" (hintable), then the councillors who have joined, in order. Who comes
        /// next stays unknown, as the order is part of the seed.
        /// </summary>
        static void AddCouncilChain(ref Group group, Dictionary<string, int> pool, Dictionary<string, int> received)
        {
            int poolTotal;
            if (!pool.TryGetValue(Grants.CouncilItem, out poolTotal)) return;
            var chain = Grants.CouncilChainLength;
            var total = chain > 0 ? Math.Min(poolTotal, chain) : poolTotal;
            int got;
            received.TryGetValue(Grants.CouncilItem, out got);
            got = Math.Min(got, total);
            group.Total += total;
            group.Done += got;
            var label = "Council  " + got + "/" + total + (got == 0 ? "   " + Paint("next: the Council and three councillors", MutedColor, false) : "");
            group.Lines.Add(new Row(got >= total ? Paint(label, ItemColor, true) : Paint(label, got > 0 ? Theme.Ink : MutedColor, got > 0),
                                    Grants.CouncilItem, got < total));
            if (Grants.CouncillorPackTier > 0)
            {
                group.Lines.Add(new Row("   " + Paint(Grants.CouncillorPackTier >= 2 ? "Small and Large Voting Ballots" : "Small Voting Ballots", ItemColor, true)));
            }
            foreach (var member in Grants.CouncilMembers())
            {
                group.Lines.Add(new Row("   " + Paint(Names.Shown(Spaced(member)), ItemColor, true)));
            }
        }

        /// <summary>A secret guild, earned by its councillor's first vote rather than sent (row 85).</summary>
        static void AddEarnedGuild(ref Group group, string guild, string check, string councillor)
        {
            var done = ApState.IsDone(check);
            group.Total++;
            if (done) group.Done++;
            var note = "earned with the first " + Names.Shown(councillor) + " vote";
            group.Lines.Add(new Row((done ? Paint(guild, ItemColor, true) : Paint(guild, MutedColor, false)) + "   " +
                                    Paint(note, done ? GoalColor : MutedColor, done)));
        }

        /// <summary>The Wizard and the Spymaster are earned by their unlock checks, never sent as items.</summary>
        static void AddEarned(ref Group group, string councillor, string check, string guild)
        {
            var done = ApState.IsDone(check);
            group.Total++;
            if (done) group.Done++;
            var shown = Names.Shown(councillor);
            var label = shown + "   " + Paint("earned via the " + guild + " check", done ? GoalColor : MutedColor, done);
            group.Lines.Add(new Row(done ? Paint(shown, ItemColor, true) + label.Substring(shown.Length) : Paint(shown, MutedColor, false) + label.Substring(shown.Length)));
        }

        static string ItemLabel(string name, string prefix)
        {
            return Names.Shown(ItemLabelRaw(name, prefix));
        }

        static string ItemLabelRaw(string name, string prefix)
        {
            if (name == prefix) return name;
            if (name == "Mechanic.ChooseWhenToEndMilestone") return "Complete Milestones Early";
            if (name == "Mechanic.GoldPerWeekEarly") return "Gold for Weeks Early";
            if (name == Grants.PaintsItem) return "Paints";
            if (name == "ShopSlot.Individual") return "Shop Card Slot";
            if (name == "ShopSlot.Pack") return "Shop Pack Slot";
            if (name.StartsWith(Grants.MechanicPrefix, StringComparison.Ordinal)) return Spaced(name.Substring(Grants.MechanicPrefix.Length));
            if (name == "Progressive Supplies") return "Building Upgrades"; // "Building Supplies" is an heirloom
            if (Filler.MechanicFor(name) != null) return name.Substring(Grants.ProgressivePrefix.Length);
            var rest = name.Substring(prefix.Length);
            return Spaced(rest.Replace(".", " "));
        }

        /// <summary>One clickable header per group, with its list underneath when expanded.</summary>
        static void DrawGroups(List<Group> groups, string doneWord, string query, ref string search, ref Vector2 scroll)
        {
            var searching = !string.IsNullOrEmpty(query);
            var height = groups.Count * 21f * Theme.Scale + 4f;
            if (searching) height += 22f * Theme.Scale;
            for (var i = 0; i < groups.Count; i++)
            {
                if (GroupIsOpen(groups[i], searching)) height += Math.Max(1, FilteredLines(groups[i], search).Count) * 18f * Theme.Scale;
            }
            height = Mathf.Min(height, Screen.height * 0.6f);

            var stockThumb = GUI.skin.verticalScrollbarThumb;
            GUI.skin.verticalScrollbarThumb = _scrollbarThumbStyle;
            try
            {
                scroll = GUILayout.BeginScrollView(scroll, false, false, GUIStyle.none, _scrollbarStyle,
                    GUIStyle.none, GUILayout.Height(height));
                if (searching) DrawSearchResults(groups, search);

                for (var i = 0; i < groups.Count; i++)
                {
                    var group = groups[i];
                    var open = GroupIsOpen(group, searching);
                    var lines = FilteredLines(group, search);
                    var complete = group.Done >= group.Total;
                    var count = doneWord == "remaining"
                        ? (group.Total - group.Done) + " of " + group.Total + " left"
                        : group.Done + "/" + group.Total;
                    var header = (open ? "- " : "+ ") + Bold(group.Title) + "   " +
                                 (complete ? Paint(doneWord == "remaining" ? "all done" : count, GoodColor, true) : count);

                    if (GUILayout.Button(header, _groupStyle))
                    {
                        if (searching) ToggleSearchGroup(group.Title);
                        else ToggleGroup(group.Title);
                    }

                    if (!open) continue;
                    if (lines.Count == 0)
                    {
                        GUILayout.Label("      " + (searching ? "no matches in this group" : "nothing left"), _mutedStyle);
                        continue;
                    }
                    for (var j = 0; j < lines.Count; j++) DrawRow(lines[j]);
                }
                GUILayout.EndScrollView();
            }
            finally
            {
                GUI.skin.verticalScrollbarThumb = stockThumb;
            }
        }

        static void DrawSearchResults(List<Group> groups, string query)
        {
            var matches = 0;
            var hitGroups = 0;
            for (var i = 0; i < groups.Count; i++)
            {
                var lines = FilteredLines(groups[i], query);
                matches += lines.Count;
                if (lines.Count > 0) hitGroups++;
            }
            GUILayout.Label("Search: " + matches + " row(s) in " + hitGroups + " group(s)", _mutedStyle);
        }


        static bool GroupIsOpen(Group group, bool searchActive)
        {
            return searchActive ? SearchExpanded.Contains(group.Title) : Expanded.Contains(group.Title);
        }

        static void ToggleGroup(string title)
        {
            if (Expanded.Contains(title)) Expanded.Remove(title);
            else Expanded.Add(title);
        }

        static void ToggleSearchGroup(string title)
        {
            if (SearchExpanded.Contains(title)) SearchExpanded.Remove(title);
            else SearchExpanded.Add(title);
        }

        static List<Row> FilteredLines(Group group, string query)
        {
            if (string.IsNullOrEmpty(query)) return group.Lines;
            var filtered = new List<Row>();
            for (var i = 0; i < group.Lines.Count; i++)
            {
                var plain = StripTags(group.Lines[i].Text);
                if (MatchesQuery(plain, query)) filtered.Add(group.Lines[i]);
            }
            return filtered;
        }

        static bool MatchesQuery(string text, string query)
        {
            return text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        static string _hintConfirm;
        static float _hintConfirmUntil;

        /// <summary>
        /// A line, its Hint button if the item is still missing, and a pin with a count if hints are
        /// held for it; hovering the line lists where (the window used to print every location, which
        /// read as a wall of brown).
        /// </summary>
        static void DrawRow(Row row)
        {
            var hints = row.Item == null ? null : Hints.ForItem(row.Item);
            string where = null;
            if (hints != null && hints.Count > 0)
            {
                var lines = new List<string>();
                foreach (var hint in hints) lines.Add(Hints.Where(hint));
                where = string.Join("\n", lines.ToArray());
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("      " + row.Text, where), _textStyle, GUILayout.ExpandWidth(false));
            if (row.Done) StrikeThrough();
            if (where != null)
            {
                DrawIcon();
                if (hints.Count > 1) GUILayout.Label(new GUIContent(hints.Count.ToString(), where), _mutedStyle, GUILayout.ExpandWidth(false));
            }
            GUILayout.FlexibleSpace();

            if (row.Item != null && row.Missing && Plugin.Client != null && ApRuntime.Connected)
            {
                var confirming = _hintConfirm == row.Item && Time.unscaledTime < _hintConfirmUntil;
                if (GameButton(confirming ? "sure?" : "hint", confirming, GUILayout.Width(58f * Theme.Scale), GUILayout.Height(LineHeight())))
                {
                    if (confirming)
                    {
                        Plugin.Client.RequestHint(row.Item);
                        Notice("Asked for a hint: " + Names.Shown(Names.DisplayItem(row.Item)), ItemColor);
                        _hintConfirm = null;
                    }
                    else
                    {
                        // Two clicks: hint points are scarce (about one per 13 checks by default).
                        _hintConfirm = row.Item;
                        _hintConfirmUntil = Time.unscaledTime + 4f;
                    }
                }
            }
            GUILayout.EndHorizontal();
            HoverText(where);
        }

        /// <summary>A line through the label just drawn, past its indent. IMGUI rich text has no strikethrough tag.</summary>
        static void StrikeThrough()
        {
            if (Event.current.type != EventType.Repaint) return;
            var rect = GUILayoutUtility.GetLastRect();
            // Spaces at the end of a label are not measured, so the indent is the difference a letter makes.
            var indent = _textStyle.CalcSize(new GUIContent("      x")).x - _textStyle.CalcSize(new GUIContent("x")).x;
            var thickness = Mathf.Max(1f, Mathf.Round(Theme.Scale));
            var colour = GUI.color;
            GUI.color = MutedColor;
            GUI.DrawTexture(new Rect(rect.x + indent, Mathf.Round(rect.center.y), rect.width - indent, thickness), Texture2D.whiteTexture);
            GUI.color = colour;
        }

        /// <summary>"SmallTown" -> "Small Town", "EarnPointsOfCategory" -> "Earn Points Of Category".</summary>
        internal static string Spaced(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var result = new System.Text.StringBuilder(text.Length + 8);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (i > 0 && char.IsUpper(c) && char.IsLower(text[i - 1])) result.Append(' ');
                result.Append(c);
            }
            return result.ToString();
        }
    }
}
