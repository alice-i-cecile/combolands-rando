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
        internal const string Endless = "Endless.Reach";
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
        }

        internal static void BeginRun()
        {
            ExtraChecks.OnRunBoundary();
            Log.Info("run started at rank " + Rank + ".");
        }

        internal static void OnSceneChanged()
        {
            ClearMilestoneCapture();
        }
    }

    /// <summary>
    /// Shop caches (DESIGN 8): ten one-shot locations that hold an AP item and are bought with
    /// in-game gold. Marking is by an explicit sentinel — a shop card whose identity carries
    /// <see cref="Marker"/> — so a real building can never be mistaken for a cache and no check can
    /// ever be sent from ordinary shopping.
    ///
    /// Only the detection half is implemented: nothing in this build injects a cache card into the
    /// shop, because ShopPanel/PackManager injection is still unproven (DESIGN 18.2). Until it is,
    /// this hook never fires — which is the safe failure.
    /// </summary>
    /// <summary>Debounce so several shop methods firing in one visit roll the cache offer only once.</summary>
    internal static class Signals
    {
        static float _last;

        internal static void ShopEntry(string source)
        {
            var now = UnityEngine.Time.unscaledTime;
            if (now - _last < 3f) return;
            _last = now;
            Hooks.OnShopPopulated();
        }

        internal static void Reset()
        {
            _last = 0f;
        }
    }

    internal static class ShopCache
    {
        internal const string Marker = "[AP Cache]";

        internal static bool TryClaim(string identity, out int index)
        {
            index = 0;
            if (string.IsNullOrEmpty(identity)) return false;

            var at = identity.IndexOf(Marker, StringComparison.Ordinal);
            if (at < 0) return false;

            var remainder = identity.Substring(at + Marker.Length).Trim();
            int parsed;
            if (int.TryParse(remainder, out parsed) && parsed >= 1 && parsed <= Ids.ShopCacheCount)
            {
                index = parsed;
                return true;
            }

            for (var candidate = 1; candidate <= Ids.ShopCacheCount; candidate++)
            {
                if (ApState.IsChecked(Ids.ShopCache(candidate))) continue;
                index = candidate;
                return true;
            }
            return false;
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
            GameApi.PatchGroup(harmony, typeof(Patch_EndlessMode), "endless mode -> endless check");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopPurchase), "shop purchase -> shop cache");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopPopulated), "shop populate -> cache offer");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopHidden), "shop closed -> clear cache offer");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopRefreshed), "shop refreshed -> re-roll cache offer");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopEntered), "shop entered -> cache offer");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopSignal), "shop signal -> cache offer (any of several methods)");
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
            RunContext.BeginRun();
        }

        /// <summary>
        /// A win is finishing Capital City and arriving at Metropolis, but the win screen comes before
        /// the next StartCurrentMilestone, so the milestone hook misses both: Capital City only fired
        /// if the player went on into Endless, and Metropolis never did (2026-12-11 rehearsal).
        /// </summary>
        static void CreditWinMilestones()
        {
            Emit(Ids.Milestone("CapitalCity"));
            Emit(Ids.Milestone("Metropolis"));
        }

        /// <summary>On connect: credit a win recorded before the two milestones above were tied to it.</summary>
        internal static void ReconcileWinMilestones()
        {
            if (ApState.IsChecked(Ids.Wins(1))) CreditWinMilestones();
        }

        internal static void RecordVictory(string guildA, string guildB, int rank)
        {
            CreditWinMilestones();
            RecordWinCount();

            if (Grants.IsKnownGuild(guildA)) Emit(Ids.Faction(guildA));
            if (Grants.IsKnownGuild(guildB) && !string.Equals(guildA, guildB, StringComparison.Ordinal))
            {
                Emit(Ids.Faction(guildB));
            }

            // Only the 21 major pairings are locations; Arcane/Rogues runs still earn their faction
            // checks but never a Pair location, and a pairing needs two distinct guilds.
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

        internal static void OnMilestoneCompleted()
        {
            var citySize = RunContext.CapturedCitySize;
            var name = RunContext.CapturedCitySizeName;
            RunContext.ClearMilestoneCapture();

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
            ExtraChecks.OnMilestoneAdvanced();
        }

        // ---- council quests ----

        internal static void OnQuestCompleted(object quest)
        {
            var questType = GameApi.NameOf(GameApi.Member(quest, Symbols.QuestType));
            if (string.IsNullOrEmpty(questType)) return;
            if (string.Equals(questType, "None", StringComparison.Ordinal)) return;

            Emit(Ids.Quest(questType));
        }

        // ---- endless ----

        internal static void OnEndlessModeChanged(bool endless)
        {
            if (!endless) return;
            Emit(Ids.Endless);
        }

        // ---- shop caches ----

        /// <summary>
        /// The cache currently on offer, or null. DESIGN 8 says caches are missable rather than
        /// guaranteed, so this appears on a fraction of shop visits and the player may simply not see
        /// one. An offer that is not bought is not consumed: the id stays unchecked, so it can be
        /// offered again later.
        /// </summary>
        internal static string OfferedCache;

        internal const int OfferedCachePrice = 25;

        /// <summary>Chance that a given shop visit offers a cache at all.</summary>
        const float OfferChance = 0.6f;

        internal static void OnShopPopulated()
        {
            ClearShopOffer();
            Log.Info("shop populated: authoritative=" + ApRuntime.Authoritative + ", unclaimed caches=" +
                     CountUnclaimedCaches());
            if (!ApRuntime.Authoritative) return;

            var index = PickUnclaimedCache();
            if (index <= 0) return; // every cache is already checked

            if (UnityEngine.Random.value > OfferChance) return;

            OfferedCache = Ids.ShopCache(index);
            Log.Info("shop cache on offer: " + OfferedCache + " for " + OfferedCachePrice + " gold.");
        }

        internal static void ClearShopOffer()
        {
            OfferedCache = null;
        }

        internal static bool BuyOfferedCache()
        {
            var id = OfferedCache;
            if (string.IsNullOrEmpty(id) || !ApRuntime.Authoritative) return false;

            if (!GameApi.TrySpendMoney(OfferedCachePrice))
            {
                Ui.Toast("Archipelago cache needs " + OfferedCachePrice + " gold.", Ui.RankUpColor);
                return false;
            }

            ClearShopOffer();
            Emit(id);
            return true;
        }

        static int CountUnclaimedCaches()
        {
            var count = 0;
            for (var i = 1; i <= Ids.ShopCacheCount; i++)
            {
                if (!ApState.IsChecked(Ids.ShopCache(i))) count++;
            }
            return count;
        }

        static int PickUnclaimedCache()
        {
            var unclaimed = new List<int>();
            for (var i = 1; i <= Ids.ShopCacheCount; i++)
            {
                if (!ApState.IsChecked(Ids.ShopCache(i))) unclaimed.Add(i);
            }
            if (unclaimed.Count == 0) return 0;
            return unclaimed[UnityEngine.Random.Range(0, unclaimed.Count)];
        }

        internal static void OnShopPurchased(object shopSingle)
        {
            var alreadyBought = GameApi.Member(shopSingle, Symbols.ShopSingleAlreadyBought);
            if (alreadyBought is bool && !(bool)alreadyBought) return;

            var identity = GameApi.NameOf(GameApi.Member(shopSingle, Symbols.ShopSingleTag));
            int index;
            if (!ShopCache.TryClaim(identity, out index)) return;

            Emit(Ids.ShopCache(index));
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
            }
        }

        [HarmonyPatch]
        /// <summary>
        /// Primary milestone hook. Every real advance ends by starting the next milestone, and at that
        /// point the index is the NEW one, so the milestone just completed is at <c>index - 1</c>.
        ///
        /// This is deliberately the primary path rather than a postfix on
        /// CompleteCurrentMilestone: that method only queues the completion routine and no-ops when the
        /// score requirement is unmet, so a postfix there either fires with a stale milestone or not at
        /// all. Reading the index after the advance needs no capture and cannot go stale.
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

            Emit(Ids.Milestone(name));
            ExtraChecks.OnMilestoneAdvanced();
        }

        /// <summary>
        /// Entering the shop is what starts a visit, so this is where a cache is offered. Populate is
        /// also patched, but it does not fire on entry in practice; this is the reliable one.
        /// </summary>
        /// <summary>
        /// Candidate shop entry points. Which one actually runs on entering a shop is not something the
        /// metadata can tell us, and guessing one at a time wasted a whole cycle each, so this attaches
        /// to several and debounces: whichever fires first during a visit sets the offer, and the rest
        /// are ignored for a few seconds. The first firing per method is logged so the redundant ones
        /// can be pruned later.
        /// </summary>
        static class Patch_ShopSignal
        {
            // Probed so far with no hit: ShowShopPanel, FirstShop, CreateShopSingle,
            // InstantiatePack, Populate (all on UI.ShopPanel) and UI.Shop.ShopExterior.EnterShop.
            // The shop is evidently populated from elsewhere, so widen the net here and let one run
            // report which method actually fires.
            static readonly string[][] Candidates =
            {
                new[] { Symbols.ShopManager, Symbols.PopulateShop },
                new[] { Symbols.ShopPanel, Symbols.ShowShopPanel },
                new[] { Symbols.ShopPanel, Symbols.FirstShop },
                new[] { Symbols.ShopPanel, Symbols.InstantiatePack },
                new[] { "Shopping", "OnEnter" },
                new[] { Symbols.ShopExterior, Symbols.EnterShop },
            };

            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var pair in Candidates)
                {
                    IEnumerable<MethodBase> found;
                    try { found = GameApi.Require(pair[0], pair[1]); }
                    catch (Exception) { continue; }

                    // Materialise inside the try so a lookup failure cannot poison the iterator.
                    var list = new List<MethodBase>(found);
                    foreach (var method in list) yield return method;
                }
            }

            [HarmonyPostfix]
            static void Postfix(MethodBase __originalMethod)
            {
                try
                {
                    var name = __originalMethod == null ? "?" : __originalMethod.Name;
                    Log.Once("shop:signal:" + name, "shop signal fired: " + name);
                    Signals.ShopEntry(name);
                }
                catch (Exception e)
                {
                    Log.Error("shop signal hook failed: " + e);
                }
            }
        }

        static class Patch_ShopEntered
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopExterior, Symbols.EnterShop);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { OnShopPopulated(); }
                catch (Exception e) { Log.Error("shop enter hook failed: " + e); }
            }
        }

        static class Patch_ShopRefreshed
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.PressRefreshButton);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { OnShopPopulated(); }
                catch (Exception e) { Log.Error("shop refresh hook failed: " + e); }
            }
        }

        static class Patch_ShopPopulated
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.Populate);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { OnShopPopulated(); }
                catch (Exception e) { Log.Error("shop populate hook failed: " + e); }
            }
        }

        static class Patch_ShopHidden
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.HideShopPanel);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { ClearShopOffer(); }
                catch (Exception e) { Log.Error("shop close hook failed: " + e); }
            }
        }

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
        static class Patch_EndlessMode
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.MilestoneManager, Symbols.GetIsEndlessMode);
            }

            [HarmonyPostfix]
            static void Postfix(ref bool __result)
            {
                try
                {
                    OnEndlessModeChanged(__result);
                }
                catch (Exception e)
                {
                    Log.Error("endless hook failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_ShopPurchase
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopSingle, Symbols.Purchase);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try
                {
                    OnShopPurchased(__instance);
                }
                catch (Exception e)
                {
                    Log.Error("shop cache hook failed: " + e);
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
                    ClearShopOffer();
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
