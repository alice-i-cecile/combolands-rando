using System;
using System.Collections.Generic;
using Entities;
using Progression;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Keeps the game's own record of wins, which guild select shows as each pair's wins and best rank
    /// (DESIGN 13, row 142).
    ///
    /// Vanilla writes that record to disk only as part of awarding XP and unlocks, all of which UnlockGate
    /// suppresses, so under Archipelago it was never saved and every restart forgot it. It is now saved
    /// after each win. The profile belongs to a slot name, which can be reused, so on connecting the record
    /// is matched to this seed's own checks: wins for a pair not won in this seed are dropped, and a pair
    /// won before its record was lost gets one win at Explorer, as its real rank is not known.
    /// </summary>
    internal static class WinHistory
    {
        static bool _matchPending;
        static float _nextTry;

        static VictoriesState State(object controller)
        {
            return GameApi.Member(controller, Symbols.Victories) as VictoriesState;
        }

        static void Save(object controller)
        {
            if (!GameApi.InvokeByName(controller, Symbols.ManuallySave)) throw new MissingMethodException(Symbols.ManuallySave);
        }

        internal static void OnVictory()
        {
            if (!ApRuntime.Authoritative) return;
            try { Save(GameApi.FindSingleton(Symbols.UnlockStateController)); }
            catch (Exception e) { Log.Error("could not save the win record: " + e.Message); }
        }

        internal static void OnConnected()
        {
            _matchPending = true;
        }

        /// <summary>Called every frame: the record only exists once the game has loaded its profile.</summary>
        internal static void Update()
        {
            if (!_matchPending || Time.unscaledTime < _nextTry) return;
            _nextTry = Time.unscaledTime + 1f;
            try
            {
                var controller = GameApi.FindSingleton(Symbols.UnlockStateController);
                var state = controller == null ? null : State(controller);
                if (state == null || state.Victories == null) return;
                _matchPending = false;
                Match(controller, state.Victories);
            }
            catch (Exception e)
            {
                _matchPending = false;
                Log.Error("could not match the win record to this seed: " + e.Message);
            }
        }

        static void Match(object controller, List<VictoriesState.VictoryInfo> wins)
        {
            var dropped = wins.RemoveAll(win => !ApState.IsChecked(Ids.Pair(win.GuildA.ToString(), win.GuildB.ToString())));
            var recorded = new HashSet<string>(StringComparer.Ordinal);
            foreach (var win in wins) recorded.Add(Ids.Pair(win.GuildA.ToString(), win.GuildB.ToString()));

            var restored = 0;
            foreach (var pair in Ids.AllPairs())
            {
                if (!ApState.IsChecked(pair) || recorded.Contains(pair)) continue;
                var guilds = pair.Split('.');
                wins.Add(new VictoriesState.VictoryInfo
                {
                    GuildA = (GamePieceCategory)Enum.Parse(typeof(GamePieceCategory), guilds[1]),
                    GuildB = (GamePieceCategory)Enum.Parse(typeof(GamePieceCategory), guilds[2]),
                    Rank = ProgressionRank.Explorer,
                });
                restored++;
            }
            Log.Info("win record: " + wins.Count + " win(s); " + dropped + " from another seed dropped, " + restored + " restored from checks.");
            if (dropped + restored > 0) Save(controller);
        }
    }
}
