using System;
using System.Collections.Generic;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The <c>shuffle_building_tiers</c> option (DESIGN 13, rows 57 and 66): redeal a guild's buildings
    /// among its starting set and its own four tiers, keeping every tier's size. Pure and deterministic: the same seed and guild give
    /// the same deal on every launch, which is all that keeps an unlocked building unlocked. It uses
    /// its own generator because System.Random's sequence is not guaranteed across runtimes.
    /// </summary>
    internal static class TierShuffle
    {
        /// <summary>
        /// <paramref name="tiers"/> is vanilla's content per tier; repeats from earlier tiers are
        /// ignored (the game's level lists are cumulative). Tags that <paramref name="unitOf"/> maps to
        /// the same key are dealt as one unit, so they always land in the same tier (the Temple wings).
        /// Tier sizes are kept in units. Returns one list per tier, no repeats.
        /// </summary>
        internal static List<List<int>> Deal(IList<List<int>> tiers, uint seed, string guild, Func<int, int> unitOf)
        {
            var units = new List<List<int>>();
            var unitByKey = new Dictionary<int, int>();
            var seen = new HashSet<int>();
            var sizes = new List<int>();
            foreach (var tier in tiers)
            {
                var before = units.Count;
                foreach (var tag in tier)
                {
                    if (!seen.Add(tag)) continue;
                    var key = unitOf == null ? tag : unitOf(tag);
                    int index;
                    if (unitByKey.TryGetValue(key, out index))
                    {
                        units[index].Add(tag);
                        continue;
                    }
                    unitByKey[key] = units.Count;
                    units.Add(new List<int> { tag });
                }
                sizes.Add(units.Count - before);
            }

            var state = Mix(seed, guild);
            for (var i = units.Count - 1; i > 0; i--)
            {
                state = Next(state);
                var j = (int)(state % (uint)(i + 1));
                var held = units[i];
                units[i] = units[j];
                units[j] = held;
            }

            var dealt = new List<List<int>>();
            var start = 0;
            foreach (var size in sizes)
            {
                var tier = new List<int>();
                for (var u = start; u < start + size; u++) tier.AddRange(units[u]);
                dealt.Add(tier);
                start += size;
            }
            return dealt;
        }

        // FNV-1a over the guild name, seeded, so each guild gets its own deal.
        static uint Mix(uint seed, string text)
        {
            unchecked
            {
                var hash = 2166136261u ^ seed;
                foreach (var c in text) hash = (hash ^ c) * 16777619u;
                return hash == 0 ? 1u : hash;
            }
        }

        // xorshift32; never reaches zero from a non-zero state.
        static uint Next(uint state)
        {
            unchecked
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return state;
            }
        }
    }
}
