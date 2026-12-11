using System;
using System.Reflection;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The filler item (DESIGN 13, row 39): each Gold Purse is +10 gold in a run.
    ///
    /// Delivery is by count, not by event: the sidecar records how many purses have been paid out,
    /// and any received beyond that are paid the next time a run is live. So a purse that arrives at
    /// the main menu, offline, or during a crash is paid exactly once, at the next opportunity.
    /// </summary>
    internal static class GoldPurse
    {
        internal const string Item = "Gold Purse";
        const int GoldPerPurse = 10;

        static float _nextCheck;

        internal static int Received
        {
            get
            {
                var count = 0;
                var received = ApState.Data.Received;
                for (var i = 0; i < received.Count; i++)
                {
                    if (string.Equals(received[i], Item, StringComparison.Ordinal)) count++;
                }
                return count;
            }
        }

        /// <summary>Called from the plugin's Update; cheap, and checks for a live run once a second.</summary>
        internal static void Update()
        {
            if (!ApRuntime.Authoritative || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 1f;

            var pending = Received - ApState.Data.GoldPursesPaid;
            if (pending <= 0) return;

            // A run is live once its scene has settled: the score controller exists and has run Start.
            if (Time.timeSinceLevelLoad < 2f) return;
            var scorer = GameApi.FindSingleton(Symbols.ScoreController);
            if (scorer == null || GameApi.FindSingleton(Symbols.MilestoneManager) == null) return;

            foreach (var method in scorer.GetType().GetMethods(BindingFlags.Public | BindingFlags.Instance))
            {
                if (method.Name != Symbols.ChangeMoney || method.GetParameters().Length != 3) continue;
                // No triggers: this is a gift from the multiworld, not something a building earned.
                method.Invoke(scorer, new object[] { pending * GoldPerPurse, null, false });
                ApState.Data.GoldPursesPaid += pending;
                ApState.Save();
                Log.Info("paid " + pending + " Gold Purse(s): +" + pending * GoldPerPurse + " gold.");
                return;
            }
            Log.Once("purse:method", "ScoreController.ChangeMoney(int, GamePiece, bool) not found; Gold Purses wait.");
        }
    }
}
