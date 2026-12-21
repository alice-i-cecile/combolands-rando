using System;
using System.Collections;
using System.Collections.Generic;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The challenges that read the map at the end of a turn (DESIGN 13, rows 113-118, 120-124 and 128).
    /// <see cref="MapChecks"/> walks the grid once a turn and hands every building over through
    /// <see cref="Begin"/>, <see cref="Add"/> and <see cref="Settle"/>; <see cref="Send"/> makes the checks.
    /// </summary>
    internal static class MapChallenges
    {
        internal const string NoNature = "NoNature";
        const string Prefix = "Challenge.";

        /// <summary>Challenge -> how many it needs. NoNature is the odd one out: it needs none left.</summary>
        static readonly Dictionary<string, int> Targets = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "Pyres", 20 }, { "Slums", 25 }, { "Rails", 20 }, { "Portals", 3 }, { "Plaza", 8 },
            { "Walls", 25 }, { "Palisades", 36 }, { "Chests", 20 }, { "Flowers", 50 }, { "Quays", 20 },
            { "Hazards", 5 }, { "BigHazard", 7 }, { "Nomadic", 5 },
        };

        /// <summary>Building -> the challenge that counts it.</summary>
        static readonly Dictionary<string, string> Counted = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "EffigyPyre", "Pyres" },
            { "ShantyTown", "Slums" },
            { "MagicPortal", "Portals" },
            { "TreasureChest", "Chests" },
            { "Flowers", "Flowers" },
            { "SunflowerFarm", "Flowers" },
            { "SunflowerFarmEmpty", "Flowers" }, // a Sunflower Field still growing
            { "NomadWagon", "Nomadic" },
        };

        const string PlazaTag = "Plaza";
        const string PortalTag = "MagicPortal";
        static readonly string[] RailLinks = { "WayStation", PortalTag };
        static readonly string[] QuayLinks = { "Port", "Crane" };

        static readonly Dictionary<string, int> Counts = new Dictionary<string, int>(StringComparer.Ordinal);
        static readonly Dictionary<long, string> TagAt = new Dictionary<long, string>();
        static readonly List<object> Plazas = new List<object>();
        static int _nature;

        internal static void Begin()
        {
            Counts.Clear();
            TagAt.Clear();
            Plazas.Clear();
            _nature = 0;
        }

        static long Key(int x, int y)
        {
            return ((long)x << 32) ^ (uint)y;
        }

        /// <summary>Any building on the map, scenery and hazards included.</summary>
        internal static void Add(object tile, object building, string tag, bool hazard)
        {
            int x, y;
            if (GameApi.TryInt(GameApi.Member(tile, "X"), out x) && GameApi.TryInt(GameApi.Member(tile, "Y"), out y)) TagAt[Key(x, y)] = tag;

            string challenge;
            if (Counted.TryGetValue(tag, out challenge)) Bump(challenge);
            if (hazard)
            {
                Bump("Hazards");
                int range, largest;
                Counts.TryGetValue("BigHazard", out largest);
                if (GameApi.TryInt(GameApi.Member(building, Symbols.Range), out range) && range > largest) Counts["BigHazard"] = range;
            }
            if (tag == PlazaTag) Plazas.Add(building);

            var categories = GameApi.Member(building, Symbols.Categories) as IEnumerable;
            if (categories == null) return;
            foreach (var category in categories)
            {
                if (GameApi.NameOf(category) != "Nature") continue;
                _nature++;
                break;
            }
        }

        static void Bump(string challenge)
        {
            int count;
            Counts.TryGetValue(challenge, out count);
            Counts[challenge] = count + 1;
        }

        internal static void Settle()
        {
            Counts["Rails"] = LargestNetwork("Rail", RailLinks);
            Counts["Quays"] = LargestNetwork("Quay", QuayLinks);
            Counts["Plaza"] = MostAlikeBesideAPlaza();

            var buildings = GameApi.FindSingleton(Symbols.BuildingController);
            int walled;
            Counts["Walls"] = GameApi.TryInt(GameApi.Member(buildings, Symbols.InsideWallsCount), out walled) ? walled : 0;
            var fenced = 0;
            var palisaded = GameApi.Member(buildings, Symbols.InsidePalisades) as IEnumerable;
            if (palisaded != null) foreach (var tile in palisaded) fenced++;
            Counts["Palisades"] = fenced;
        }

        /// <summary>Send the checks the last count reached (end of a turn only).</summary>
        internal static void Send()
        {
            foreach (var target in Targets)
            {
                int count;
                if (Counts.TryGetValue(target.Key, out count) && count >= target.Value) Hooks.Emit(Prefix + target.Key);
            }

            // A map always starts with Nature on it, so "none left" only counts once some was seen.
            if (_nature > 0) RunProgress.Now.NatureSeen = true;
            else if (RunProgress.Now.NatureSeen) Hooks.Emit(Prefix + NoNature);
        }

        /// <summary>
        /// The most <paramref name="counted"/> tiles in one connected network, in the four directions the
        /// game connects track. <paramref name="links"/> join a network without counting towards it, and
        /// Magic Portals are all joined to each other, as in BuildingExtensions.GetAdjacentTiles.
        /// </summary>
        static int LargestNetwork(string counted, string[] links)
        {
            var portalsLink = Array.IndexOf(links, PortalTag) >= 0;
            var best = 0;
            var seen = new HashSet<long>();
            foreach (var start in TagAt)
            {
                if (start.Value != counted || !seen.Add(start.Key)) continue;
                var size = 0;
                var portalsJoined = false;
                var open = new Stack<long>();
                open.Push(start.Key);
                while (open.Count > 0)
                {
                    var at = open.Pop();
                    var tag = TagAt[at];
                    if (tag == counted) size++;
                    if (portalsLink && tag == PortalTag && !portalsJoined)
                    {
                        portalsJoined = true;
                        foreach (var other in TagAt) if (other.Value == PortalTag && seen.Add(other.Key)) open.Push(other.Key);
                    }
                    var x = (int)(at >> 32);
                    var y = (int)(uint)at;
                    foreach (var next in new[] { Key(x + 1, y), Key(x - 1, y), Key(x, y + 1), Key(x, y - 1) })
                    {
                        string beside;
                        if (!TagAt.TryGetValue(next, out beside)) continue;
                        if (beside != counted && Array.IndexOf(links, beside) < 0) continue;
                        if (seen.Add(next)) open.Push(next);
                    }
                }
                if (size > best) best = size;
            }
            return best;
        }

        /// <summary>The most copies of one building beside one Plaza; scenery and hazards do not count (row 94).</summary>
        static int MostAlikeBesideAPlaza()
        {
            if (Plazas.Count == 0) return 0;
            var extensions = GameApi.FindType(Symbols.BuildingExtensions);
            var adjacent = extensions == null ? null : GameApi.FindMethod(extensions, Symbols.GetAdjacentTiles, 1);
            if (adjacent == null) return 0;

            var best = 0;
            foreach (var plaza in Plazas)
            {
                var tiles = GameApi.Invoke(adjacent, null, plaza) as IEnumerable;
                if (tiles == null) continue;
                var alike = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var tile in tiles)
                {
                    var building = GameApi.Member(tile, Symbols.TileBuilding);
                    if (building == null || ReferenceEquals(building, plaza)) continue;
                    var tag = GameApi.Member(building, Symbols.Tag);
                    if (!MapChecks.IsCityBuilding(tag)) continue;
                    var name = GameApi.NameOf(tag);
                    int count;
                    alike.TryGetValue(name, out count);
                    alike[name] = ++count;
                    if (count > best) best = count;
                }
            }
            return best;
        }

        /// <summary>"12 now" for the Checks tab, or null for a challenge this class does not count.</summary>
        internal static string Reading(string challenge)
        {
            if (challenge == NoNature) return _nature + " left";
            if (!Targets.ContainsKey(challenge)) return null;
            int count;
            Counts.TryGetValue(challenge, out count);
            if (challenge == "BigHazard") return count == 0 ? "no Hazard on the map" : "largest is range " + count;
            return count + " now";
        }
    }
}
