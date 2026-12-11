using System;
using System.Collections.Generic;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The <c>shuffle_building_tiers</c> option (DESIGN 13, row 57): redeal a guild's buildings among
    /// its own tiers, keeping every tier's size. Pure and deterministic: the same seed and guild give
    /// the same deal on every launch, which is all that keeps an unlocked building unlocked. It uses
    /// its own generator because System.Random's sequence is not guaranteed across runtimes.
    /// </summary>
    internal static class TierShuffle
    {
        /// <summary>
        /// <paramref name="tiers"/> is vanilla's content per tier; repeats from earlier tiers are
        /// ignored (the game's level lists are cumulative). Returns one list per tier, no repeats.
        /// </summary>
        internal static List<List<int>> Deal(IList<List<int>> tiers, uint seed, string guild)
        {
            var all = new List<int>();
            var sizes = new List<int>();
            foreach (var tier in tiers)
            {
                var before = all.Count;
                foreach (var tag in tier) if (!all.Contains(tag)) all.Add(tag);
                sizes.Add(all.Count - before);
            }

            var state = Mix(seed, guild);
            for (var i = all.Count - 1; i > 0; i--)
            {
                state = Next(state);
                var j = (int)(state % (uint)(i + 1));
                var held = all[i];
                all[i] = all[j];
                all[j] = held;
            }

            var dealt = new List<List<int>>();
            var start = 0;
            foreach (var size in sizes)
            {
                dealt.Add(all.GetRange(start, size));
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
