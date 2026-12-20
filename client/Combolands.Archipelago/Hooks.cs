using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Location ids, exactly as DESIGN 11.1 defines them. These strings are the contract with the
    /// world: they are the location names in the data package, so changing one here without the
    /// world changing with it silently loses checks.
    /// </summary>
    internal static class Ids
    {
        internal const string ClearAllPairs = "Clear.AllPairs";
        internal const string ClearAllPairsRank10 = "Clear.AllPairsRank10";

        /// <summary>The difficulty ladder is <c>Rank.1</c> .. <c>Rank.10</c> (win at or above that rank).</summary>
        internal const int RankCount = 10;
        internal const int TopRank = 10;

        internal const int ShopCacheCount = 10;

        /// <summary>The win ladder is <c>Wins.1</c> .. <c>Wins.22</c>: the Nth victory in this slot.</summary>
        internal const int WinCount = 22;

        internal static string Wins(int count)
        {
            return "Wins." + count;
        }

        internal static string Pair(string guildA, string guildB)
        {
            // The game stores a victory's guilds in play order, not sorted (DESIGN 11.1), so the pair
            // key must be canonicalised here or the same victory maps to two different locations.
            var a = guildA ?? "";
            var b = guildB ?? "";
            if (string.CompareOrdinal(a, b) > 0)
            {
                var swap = a;
                a = b;
                b = swap;
            }
            return "Pair." + a + "." + b;
        }

        internal static string Rank(int rank)
        {
            return "Rank." + rank;
        }

        internal static string Milestone(string citySizeName)
        {
            return "Milestone." + citySizeName;
        }

        internal static string EndlessDepth(int depth)
        {
            return "Endless." + depth;
        }

        internal static string Quest(string questType)
        {
            return "Quest." + questType;
        }

        internal static string Faction(string guild)
        {
            return "Faction." + guild;
        }

        internal static string ShopCache(int index)
        {
            return "Cache.Shop." + index.ToString("00");
        }

        /// <summary>All 21 pair locations, i.e. C(7,2) over the seven selectable guilds.</summary>
        internal static List<string> AllPairs()
        {
            var pairs = new List<string>();
            var guilds = Grants.MajorGuilds;
            for (var i = 0; i < guilds.Length; i++)
            {
                for (var j = i + 1; j < guilds.Length; j++) pairs.Add(Pair(guilds[i], guilds[j]));
            }
            return pairs;
        }
    }

    /// <summary>
    /// Memory-only per-run state (DESIGN 16.4). Nothing here needs to survive a crash: a run that is
    /// lost contributes exactly the checks it already contributed.
    /// </summary>
    internal static class RunContext
    {
        /// <summary>
        /// The rank this run is being played at, 0..10. Tracked from the rank selector because the
        /// only mid-run reads of "current rank" are behind run-state members that are not verified;
        /// if the selector cannot be read the milestone-at-rank checks simply do not fire (a missing
        /// check is recoverable, a wrongly credited one is not).
        /// </summary>
        internal static int Rank;

        static int _capturedCitySize = -1;
        static string _capturedCitySizeName;
        static int _capturedEndlessIndex = -1;

        /// <summary>Captured city size meaning "the completion was already under way; credit nothing".</summary>
        internal const int AlreadyCompleting = -2;

        /// <summary>EndlessIndex before the completion: finishing a Metropolis stage takes it one higher.</summary>
        internal static int CapturedEndlessIndex
        {
            get { return _capturedEndlessIndex; }
        }

        internal static void OnRankSelection(object panel, int direction)
        {
            int rank;
            if (GameApi.TryInt(GameApi.Member(panel, Symbols.CurrentlySelectedRank), out rank))
            {
                Rank = Clamp(rank);
                return;
            }

            Rank = Clamp(Rank + direction);
            Log.Once("rank:blind", "the rank selector's selected rank could not be read; tracking it by counting " +
                                   "key presses instead. Milestone-at-rank checks remain accurate only if the player " +
                                   "never changes rank without pressing an arrow.");
        }

        static int Clamp(int rank)
        {
            if (rank < 0) return 0;
            return rank > Ids.TopRank ? Ids.TopRank : rank;
        }

        /// <summary>
        /// Capture the milestone being completed. Called from a prefix: by postfix time the game has
        /// already advanced its current-milestone index, which would credit the wrong city size.
        /// </summary>
        internal static void CaptureMilestone(object milestoneManager)
        {
            _capturedCitySize = -1;
            _capturedCitySizeName = null;
            _capturedEndlessIndex = -1;

            // A second call while the completion routine is still running is a no-op in the game.
            if (GameApi.Member(milestoneManager, Symbols.CompleteMilestoneRoutine) != null)
            {
                _capturedCitySize = AlreadyCompleting;
                return;
            }

            int endless;
            if (GameApi.TryInt(GameApi.Member(milestoneManager, Symbols.EndlessIndex), out endless)) _capturedEndlessIndex = endless;

            var milestone = GameApi.Member(milestoneManager, Symbols.CurrentMilestone);
            if (milestone == null) return;

            var citySize = GameApi.Member(milestone, Symbols.CitySize);
            int value;
            if (!GameApi.TryInt(citySize, out value)) return;

            _capturedCitySize = value;
            _capturedCitySizeName = GameApi.NameOf(citySize);
        }

        internal static int CapturedCitySize
        {
            get { return _capturedCitySize; }
        }

        internal static string CapturedCitySizeName
        {
            get { return _capturedCitySizeName; }
        }

        internal static void ClearMilestoneCapture()
        {
            _capturedCitySize = -1;
            _capturedCitySizeName = null;
            _capturedEndlessIndex = -1;
        }

        internal static void BeginRun()
        {
            RunProgress.OnNewRun();
            MapChecks.Forget();
            Log.Info("run started at rank " + Rank + ".");
        }

        internal static void OnSceneChanged()
        {
            ClearMilestoneCapture();
        }
    }

    /// <summary>
    /// Game event to location check. This is the only place checks are produced: with
    /// <c>AchievementsHandler</c> neutered (DESIGN 15), nothing may be inferred from game state, so
    /// every check is an explicit event hook.
    /// </summary>
    internal static class Hooks
    {
        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_AddVictory), "victory -> pair / rank / faction / full clear");
            GameApi.PatchGroup(harmony, typeof(Patch_CompleteCurrentMilestone), "milestone -> milestone / milestone at rank");
            GameApi.PatchGroup(harmony, typeof(Patch_StartCurrentMilestone), "milestone start -> milestone / milestone at rank");
            GameApi.PatchGroup(harmony, typeof(Patch_CompleteQuest), "council quest -> quest type");
            GameApi.PatchGroup(harmony, typeof(Patch_SelectStartingCategories), "run start -> per-run reset");
            GameApi.PatchGroup(harmony, typeof(Patch_RankSelection), "rank selector -> run rank");
        }

        internal static void OnSceneChanged()
        {
            RunContext.OnSceneChanged();
        }

        /// <summary>
        /// Record a location: de-duplicate at the id level, persist, send, then re-check the goal.
        /// Refuses to run while AP is not authoritative, so vanilla play can never satisfy a check
        /// the player did not earn inside a seed (DESIGN 15).
        /// </summary>
        internal static void Emit(string location)
        {
            if (!ApRuntime.Authoritative) return;
            if (string.IsNullOrEmpty(location)) return;

            // A seed from an older world lacks newer checks (and newer seeds lack retired ones). Once the
            // server's list is known, those are not recorded at all, so they never show as Recent checks.
            if (ApState.CatalogueKnown && !ApState.InSeed(location))
            {
                Log.InfoOnce("notinseed:" + location, "'" + location + "' is not a location in this seed; ignored.");
                return;
            }

            if (!ApState.MarkChecked(location)) return;

            Log.Info("check: " + location);
            var client = Plugin.Client;
            if (client != null) client.QueueCheck(location);

            Goal.Evaluate();
        }

        // ---- victory: the single event that means "this run counted" (DESIGN 10) ----

        internal static void OnVictory(object[] args)
        {
            if (args == null || args.Length < 3)
            {
                Log.Once("victory:shape", "VictoriesState.AddVictory no longer takes (guildA, guildB, rank); " +
                                          "win checks are off until Hooks.OnVictory is updated.");
                return;
            }

            var guildA = GameApi.NameOf(args[0]);
            var guildB = GameApi.NameOf(args[1]);

            int rank;
            if (!GameApi.TryInt(args[2], out rank)) rank = -1;

            RecordVictory(guildA, guildB, rank);
            ShopChallenges.OnVictory();
            // Not the end of the run: it can go on into Endless, with everything it has built so far.
            Filler.OnWin();
        }

        /// <summary>
        /// A win means Capital City is finished, but the win screen comes before the next
        /// StartCurrentMilestone, so the milestone hook would only see it if the player went on into
        /// Endless (DESIGN 13, rows 59-60).
        /// </summary>
        static void CreditCapitalCity()
        {
            Emit(Ids.Milestone("CapitalCity"));
        }

        /// <summary>On connect: credit a win recorded before Capital City was tied to it.</summary>
        internal static void ReconcileWinMilestones()
        {
            if (ApState.IsChecked(Ids.Wins(1))) CreditCapitalCity();
        }

        internal static void RecordVictory(string guildA, string guildB, int rank)
        {
            CreditCapitalCity();
            RecordWinCount();

            // Arcane and Rogues have their own unlock checks and no win check (row 106).
            if (Grants.IsMajorGuild(guildA)) Emit(Ids.Faction(guildA));
            if (Grants.IsMajorGuild(guildB) && !string.Equals(guildA, guildB, StringComparison.Ordinal))
            {
                Emit(Ids.Faction(guildB));
            }

            // Only the 21 major pairings are locations; a pairing needs two distinct guilds.
            if (Grants.IsMajorGuild(guildA) && Grants.IsMajorGuild(guildB) &&
                !string.Equals(guildA, guildB, StringComparison.Ordinal))
            {
                Emit(Ids.Pair(guildA, guildB));
            }

            if (rank < 0)
            {
                Log.Once("victory:rank", "could not read the rank from AddVictory; difficulty checks skipped for that win.");
            }
            else
            {
                // All win-checks are "at least": a win at rank R satisfies every rank check <= R.
                for (var n = 1; n <= Ids.RankCount && n <= rank; n++) Emit(Ids.Rank(n));
            }

            if (AllPairsChecked())
            {
                Emit(Ids.ClearAllPairs);
                if (ApState.IsChecked(Ids.Rank(Ids.TopRank))) Emit(Ids.ClearAllPairsRank10);
            }
        }

        /// <summary>
        /// The win ladder counts victories, so it is derived from itself: the next unchecked rung is
        /// this win's number. Checks persist before they are sent, so the count survives restarts and
        /// cannot be double-counted by a reconnect. (DESIGN 13, row 24.)
        /// </summary>
        static void RecordWinCount()
        {
            for (var count = 1; count <= Ids.WinCount; count++)
            {
                var location = Ids.Wins(count);
                if (ApState.IsChecked(location)) continue;
                Emit(location);
                return;
            }
        }

        static bool AllPairsChecked()
        {
            var pairs = Ids.AllPairs();
            for (var i = 0; i < pairs.Count; i++)
            {
                if (!ApState.IsChecked(pairs[i])) return false;
            }
            return true;
        }

        // ---- milestones (DESIGN 6) ----

        /// <summary>
        /// Secondary milestone path, at the moment of completion. The start-of-milestone path only runs
        /// once the next milestone begins, so it never credits the milestone (or Endless stage) that
        /// ends on a victory screen the player leaves from. Emit de-duplicates the overlap.
        /// </summary>
        internal static void OnMilestoneCompleted()
        {
            var citySize = RunContext.CapturedCitySize;
            var name = RunContext.CapturedCitySizeName;
            var endless = RunContext.CapturedEndlessIndex;
            RunContext.ClearMilestoneCapture();
            if (citySize == RunContext.AlreadyCompleting) return;

            // Row 112: the game counts a week for every turn, a placement or a skip alike.
            int weeks;
            if (GameApi.TryInt(GameApi.Member(GameApi.FindSingleton(Symbols.GameController), Symbols.WeeksSoFar), out weeks) && weeks == 0)
            {
                Emit("Challenge.NoTurns");
            }

            // Every Metropolis completion is an Endless stage (the game then raises EndlessIndex).
            if (name == "Metropolis")
            {
                if (endless >= 0) ExtraChecks.OnEndlessDepth(endless + 1);
                return;
            }

            if (string.IsNullOrEmpty(name) || citySize < 2)
            {
                // CitySize.None = 0, Start = 1: the first two are not milestone locations.
                if (string.IsNullOrEmpty(name))
                {
                    Log.Once("milestone:shape", "could not read the completed milestone from MilestoneManager; " +
                                                "milestone checks are off until RunContext.CaptureMilestone is updated.");
                }
                return;
            }

            Emit(Ids.Milestone(name));
        }

        // ---- council quests ----

        internal static void OnQuestCompleted(object quest)
        {
            var questType = GameApi.NameOf(GameApi.Member(quest, Symbols.QuestType));
            if (string.IsNullOrEmpty(questType)) return;
            if (string.Equals(questType, "None", StringComparison.Ordinal)) return;

            Emit(Ids.Quest(questType));
            Rumours.OnRequestCompleted(quest);
        }

        // ---- patch classes. One class per target, installed individually so a missing symbol
        //      costs exactly one feature (SCOUTING trap 7). ----

        [HarmonyPatch]
        static class Patch_AddVictory
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.VictoriesState, Symbols.AddVictory);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args)
            {
                try
                {
                    OnVictory(__args);
                }
                catch (Exception e)
                {
                    Log.Error("victory hook failed: " + e);
                }
                WinHistory.OnVictory();
            }
        }

        [HarmonyPatch]
        /// <summary>
        /// Primary milestone hook. Every real advance ends by starting the next milestone, and at that
        /// point the index is the NEW one, so the milestone just completed is at <c>index - 1</c>.
        ///
        /// It is the primary path because reading the index after the advance needs no capture. It
        /// misses only a completion the player never continues from (the victory screen at Capital
        /// City, or Endless 15); Patch_CompleteCurrentMilestone covers those.
        /// </summary>
        static class Patch_StartCurrentMilestone
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.MilestoneManager, Symbols.StartCurrentMilestone);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try
                {
                    RunProgress.Store();
                    OnMilestoneStarted();
                }
                catch (Exception e)
                {
                    Log.Error("milestone start hook failed: " + e);
                }
            }
        }

        internal static void OnMilestoneStarted()
        {
            var index = GameApi.CurrentMilestoneIndex();
            if (index < 1) return; // still on Start (index 0): nothing has been completed yet.

            int citySize;
            string name;
            if (!GameApi.TryMilestoneAt(index - 1, out citySize, out name))
            {
                Log.Once("milestone:list", "could not read MilestoneManager.Milestones[" + (index - 1) + "]; " +
                                           "milestone checks are off until GameApi.TryMilestoneAt is updated.");
                return;
            }

            // CitySize.None = 0, Start = 1: the first two are not milestone locations.
            if (citySize < 2 || string.IsNullOrEmpty(name)) return;

            // Finishing Metropolis is an Endless stage, not a milestone check (row 60).
            if (name != "Metropolis") Emit(Ids.Milestone(name));
            ExtraChecks.OnMilestoneAdvanced();
        }

        [HarmonyPatch]
        static class Patch_CompleteCurrentMilestone
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.MilestoneManager, Symbols.CompleteCurrentMilestone);
            }

            [HarmonyPrefix]
            static void Prefix(object __instance)
            {
                try
                {
                    RunContext.CaptureMilestone(__instance);
                }
                catch (Exception e)
                {
                    RunContext.ClearMilestoneCapture();
                    Log.Error("milestone prefix failed: " + e);
                }
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try
                {
                    OnMilestoneCompleted();
                }
                catch (Exception e)
                {
                    Log.Error("milestone hook failed: " + e);
                }
            }

            /// <summary>
            /// A postfix does not run when the original throws, so the captured milestone would leak
            /// into the next completion. Clear it here, and log the original's exception rather than
            /// swallowing it silently.
            /// </summary>
            [HarmonyFinalizer]
            static void Finalizer(Exception __exception)
            {
                RunContext.ClearMilestoneCapture();
                if (__exception != null) Log.Warn("CompleteCurrentMilestone threw: " + __exception.Message);
            }
        }

        [HarmonyPatch]
        static class Patch_CompleteQuest
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilQuest, Symbols.CompleteQuest);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try
                {
                    OnQuestCompleted(__instance);
                }
                catch (Exception e)
                {
                    Log.Error("quest hook failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SelectStartingCategories
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.SelectStartingCategories);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try
                {
                    RunContext.BeginRun();
                }
                catch (Exception e)
                {
                    Log.Error("run-start hook failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_RankSelection
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                var methods = new List<MethodBase>();
                methods.AddRange(GameApi.Require(Symbols.StartingSelectionPanel, Symbols.PressLeftRankArrow));
                methods.AddRange(GameApi.Require(Symbols.StartingSelectionPanel, Symbols.PressRightRankArrow));
                return methods;
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, MethodBase __originalMethod)
            {
                try
                {
                    var up = __originalMethod != null &&
                             string.Equals(__originalMethod.Name, Symbols.PressRightRankArrow, StringComparison.Ordinal);
                    RunContext.OnRankSelection(__instance, up ? 1 : -1);
                }
                catch (Exception e)
                {
                    Log.Error("rank selector hook failed: " + e);
                }
            }
        }
    }
}
