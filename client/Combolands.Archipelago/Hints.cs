using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;

namespace Combolands.Archipelago
{
    /// <summary>One hint involving this slot, with every name already resolved (ApClient.TrackHints).</summary>
    internal sealed class HintView
    {
        internal int FindingPlayer;
        internal long LocationId;
        internal string Finder;
        internal string Receiver;
        /// <summary>Readable names, for display.</summary>
        internal string Item;
        internal string Location;
        /// <summary>Internal names when the item is ours / the location is in our world (row 88), for matching.</summary>
        internal string ItemKey;
        internal string LocationKey;
        internal string Entrance;
        internal bool Found;
        internal HintStatus Status;
        internal bool Progression;
        /// <summary>The item is ours.</summary>
        internal bool Mine;
        /// <summary>The location is in our world.</summary>
        internal bool InMyWorld;
    }

    /// <summary>
    /// The hints the server holds for this slot, from any source (our own !hint, a rumour, the host,
    /// another client), for the Hints tab, the Items tab's inline lines and the Checks tab's stars
    /// (DESIGN 13, rows 75-76). Main thread only, apart from the two counters.
    /// </summary>
    internal static class Hints
    {
        static List<HintView> _all = new List<HintView>();
        static readonly HashSet<long> PriorityNoticed = new HashSet<long>();
        static bool _primed;

        internal static volatile int Points;
        internal static volatile int Cost;

        static HashSet<string> _progressionChecks = new HashSet<string>(StringComparer.Ordinal);

        internal static IList<HintView> All
        {
            get { return _all; }
        }

        internal static void SetProgressionChecks(HashSet<string> names)
        {
            _progressionChecks = names ?? new HashSet<string>(StringComparer.Ordinal);
            Log.Info("progression markers: " + _progressionChecks.Count + " unchecked location(s) hold progression.");
        }

        /// <summary>True if the (opt-in) scout found someone's progression item here.</summary>
        internal static bool HoldsProgression(string location)
        {
            return _progressionChecks.Contains(location);
        }

        internal static void Set(List<HintView> views)
        {
            _all = views ?? new List<HintView>();

            // A notice when another player marks one of our checks as priority; the first batch after
            // connecting is history, not news, and several at once become one line.
            HintView first = null;
            var fresh = 0;
            foreach (var view in _all)
            {
                if (!view.InMyWorld || view.Mine || view.Found || view.Status != HintStatus.Priority) continue;
                if (!PriorityNoticed.Add(view.LocationId) || !_primed) continue;
                fresh++;
                if (first == null) first = view;
            }
            if (fresh == 1) Ui.Notice(first.Receiver + " needs " + first.Item + " from your " + Ui.FriendlyLocation(first.LocationKey), Ui.RankUpColor);
            else if (fresh > 1) Ui.Notice(fresh + " of your checks are wanted by other players (see Hints)", Ui.RankUpColor);
            _primed = true;
        }

        /// <summary>Unfound hints for one of our item names: where each copy is.</summary>
        internal static List<HintView> ForItem(string item)
        {
            var result = new List<HintView>();
            foreach (var view in _all)
            {
                if (view.Mine && !view.Found && string.Equals(view.ItemKey, item, StringComparison.Ordinal)) result.Add(view);
            }
            return result;
        }

        /// <summary>The unfound hint on one of our own locations, if any (for the Checks tab's star).</summary>
        internal static HintView AtMyLocation(string location)
        {
            foreach (var view in _all)
            {
                if (view.InMyWorld && !view.Found && string.Equals(view.LocationKey, location, StringComparison.Ordinal)) return view;
            }
            return null;
        }

        /// <summary>"Bob's world: Lighthouse" or "your world: Pair.Civic.Marine".</summary>
        internal static string Where(HintView view)
        {
            var world = view.InMyWorld ? "your world" : view.Finder + "'s world";
            var location = view.InMyWorld ? Ui.FriendlyLocation(view.LocationKey) : view.Location;
            var place = string.IsNullOrEmpty(view.Entrance) || view.Entrance == "Vanilla" ? location : location + " (" + view.Entrance + ")";
            return world + ": " + place;
        }

        internal static int Rank(HintStatus status)
        {
            switch (status)
            {
                case HintStatus.Priority: return 0;
                case HintStatus.Unspecified: return 1;
                case HintStatus.NoPriority: return 2;
                case HintStatus.Avoid: return 3;
                default: return 4;
            }
        }

        internal static string StatusLabel(HintStatus status)
        {
            switch (status)
            {
                case HintStatus.Priority: return "priority";
                case HintStatus.NoPriority: return "no priority";
                case HintStatus.Avoid: return "avoid";
                case HintStatus.Unspecified: return "unmarked";
                case HintStatus.Found: return "found";
                default: return "unmarked";
            }
        }
    }
}
