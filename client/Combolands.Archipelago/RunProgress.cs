using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>What this run has reached so far, for the checks the game keeps no count of itself.</summary>
    [Serializable]
    internal sealed class RunCounters
    {
        public int PeakGold;
        public int PeakBuildings;
        public int PeakActivations;
        public int LastActivations;
        public float PeakMultiplier;
        public float PeakEnchant;
        public long LowestScore;
        public int BestFurniture;
        public bool NatureSeen;

        /// <summary>The first thing bought from the shop this run, or empty (row 130).</summary>
        public string FirstPurchase = "";
        public List<string> GuildsBuilt = new List<string>();

        internal RunCounters Copy()
        {
            var copy = (RunCounters)MemberwiseClone();
            copy.GuildsBuilt = new List<string>(GuildsBuilt ?? new List<string>());
            return copy;
        }
    }

    /// <summary>
    /// Progress towards every check in the current run, shown beside it in the Checks tab (DESIGN 13,
    /// rows 102 and 127), and the run's own counters behind some of those numbers.
    ///
    /// The game saves a run only when a milestone starts, so the counters are written to the sidecar at
    /// that same moment and read back when the run is continued: both then describe the same point.
    /// A run ends only when the next one starts. Winning does not end it, since it can go on into Endless.
    /// </summary>
    internal static class RunProgress
    {
        /// <summary>How long a reading is reused: the window asks for every open line several times a frame.</summary>
        const float FreshSeconds = 0.5f;

        internal static RunCounters Now = new RunCounters();

        struct Cached
        {
            internal string Text;
            internal float At;
        }

        static readonly Dictionary<string, Cached> Cache = new Dictionary<string, Cached>(StringComparer.Ordinal);

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_GameStart), "run continued -> restore its counters");
        }

        /// <summary>
        /// The scene was loaded for a run that has not picked its guilds yet. The game uses the same call to
        /// change them later (the Politician's fourth vote), which must not count as a new run (row 146).
        /// </summary>
        static bool _awaitingGuilds;

        /// <summary>True once per new run, when its guilds are picked.</summary>
        internal static bool TakeRunStart()
        {
            var starting = _awaitingGuilds;
            _awaitingGuilds = false;
            return starting;
        }

        /// <summary>A new run: report the last one's peaks (for retuning rows 35 and 94), then start from zero.</summary>
        internal static void OnNewRun()
        {
            var last = Now;
            if (last.PeakBuildings > 0 || last.PeakActivations > 0 || last.PeakGold > 0)
            {
                Log.Info("last run's peaks: " + last.PeakBuildings + " buildings on the map, " + last.PeakActivations +
                         " activations in one turn, x" + last.PeakMultiplier.ToString("0.##") + " building multiplier, x" +
                         (last.PeakEnchant + 1f).ToString("0.##") + " enchantment, lowest score " + last.LowestScore +
                         ", " + last.PeakGold + " gold held.");
            }
            // Stored when its first milestone starts, which is also when the game replaces the old save.
            Now = new RunCounters();
            ProductionChallenges.Forget();
        }

        /// <summary>Called as a milestone starts, when the game saves the run.</summary>
        internal static void Store()
        {
            ApState.Data.Run = Now.Copy();
            ApState.Save();
        }

        [HarmonyPatch]
        static class Patch_GameStart
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.UnityStart);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try
                {
                    Cache.Clear();
                    MapChecks.Forget();
                    ProductionChallenges.Forget();
                    _awaitingGuilds = GameApi.Member(GameApi.FindSingleton(Symbols.SceneOrchestrator), Symbols.SavedGame) == null;
                    if (_awaitingGuilds) return;
                    Now = (ApState.Data.Run ?? new RunCounters()).Copy();
                    Log.Info("run continued: " + Now.GuildsBuilt.Count + " guild(s) built, best " + Now.PeakActivations + " activations.");
                }
                catch (Exception e)
                {
                    Log.Once("run:restore", "could not restore this run's counters: " + e.Message);
                }
            }
        }

        // ---- readings ----

        /// <summary>
        /// This run's progress towards a check, or null when there is nothing to say. A failure to read the
        /// game says so in the tab, since a missing number would look like a check that is not counting.
        /// </summary>
        internal static string Reading(string location, string prefix)
        {
            Cached cached;
            if (Cache.TryGetValue(location, out cached) && Time.unscaledTime - cached.At < FreshSeconds) return cached.Text;

            string text;
            try
            {
                text = Read(prefix, location.Substring(prefix.Length));
            }
            catch (Exception e)
            {
                Log.Once("progress:" + prefix, "could not read progress for " + location + ": " + e.Message);
                text = "can't read progress";
            }
            Cache[location] = new Cached { Text = text, At = Time.unscaledTime };
            return text;
        }

        static string Read(string prefix, string rest)
        {
            // Full clears count wins across the whole seed, so they read the same outside a run.
            if (prefix == "Clear.") return Clears(rest);
            if (!RunIsLive()) return null;

            switch (prefix)
            {
                case "Pair.": return PlayingBoth(rest.Split('.')) ? "this run" : null;
                case "Faction.": return PlayingBoth(new[] { rest }) ? "this run" : null;
                case "Rank.": return Rank(int.Parse(rest));
                case "Milestone.": return Milestone(rest);
                case "Quest.": return Quest(rest);
                case "Endless.": return Int(Manager, Symbols.EndlessIndex) + " finished";
                case "Temple.": return MapChecks.Reading(prefix, rest);
                case "Collection.": return Collection(rest);
                case "Score.": return EndScore() + " if the run ended now";
                case "Hold.": return ExtraChecks.HeldNow(rest.Split('.')[0]) + " now";
                case "Unlock.": return ExtraChecks.Votes(rest == "Arcane" ? "Wizard" : "Spymaster");
                case "Council.": return ExtraChecks.Votes(rest);
                case "Reward.": return CouncilRewards.OnOffer(CurrentQuest(), prefix + rest) ? "the current request pays this" : null;
                case "Cache.": return ShopCacheCard.ForSale(prefix + rest) ? "in the shop now" : null;
                case "Challenge.":
                    if (rest == "NoTurns") return Int(Game, Symbols.WeeksSoFar) + " weeks used this milestone";
                    return HeirloomChallenges.Reading(rest) ?? ShopChallenges.Reading(rest) ??
                           ProductionChallenges.Reading(rest) ?? MapChecks.Reading(prefix, rest);
                default: return MapChecks.Reading(prefix, rest);
            }
        }

        static bool _live;
        static float _liveAt = -1f;

        /// <summary>A run is under way. Kept briefly: at the menu the lookups search the whole scene and find nothing.</summary>
        internal static bool RunIsLive()
        {
            if (_liveAt >= 0f && Time.unscaledTime - _liveAt < FreshSeconds) return _live;
            _liveAt = Time.unscaledTime;
            _live = false;
            if (GameApi.FindSingleton(Symbols.ScoreController) == null || Manager == null) return false;
            var started = GameApi.Member(Game, Symbols.RunHasBeenStarted);
            return _live = started is bool && (bool)started;
        }

        static object Game
        {
            get { return GameApi.FindSingleton(Symbols.GameController); }
        }

        static object Manager
        {
            get { return GameApi.FindSingleton(Symbols.MilestoneManager); }
        }

        /// <summary>A number the game must have during a run; throws if it cannot be read.</summary>
        internal static int Int(object instance, string member)
        {
            int value;
            if (!GameApi.TryInt(GameApi.Member(instance, member), out value)) throw new MissingMemberException(member);
            return value;
        }

        static IEnumerable Many(object instance, string member)
        {
            var found = GameApi.Member(instance, member) as IEnumerable;
            if (found == null) throw new MissingMemberException(member);
            return found;
        }

        static bool PlayingBoth(string[] guilds)
        {
            var playing = new HashSet<string>(StringComparer.Ordinal);
            foreach (var guild in Many(Game, Symbols.GuildCategories)) playing.Add(GameApi.NameOf(guild));
            foreach (var guild in guilds) if (!playing.Contains(guild)) return false;
            return true;
        }

        static string Rank(int wanted)
        {
            var rank = Int(Game, Symbols.CurrentRank);
            return rank >= wanted ? "a win this run counts" : "this run is rank " + rank;
        }

        static string Milestone(string name)
        {
            var current = GameApi.NameOf(GameApi.Member(GameApi.Member(Manager, Symbols.CurrentMilestone), Symbols.CitySize));
            if (current != name) return null;
            return GameApi.Member(GameApi.FindSingleton(Symbols.ScoreController), Symbols.Score) + " of " +
                   GameApi.Member(Game, Symbols.ScoreRequired) + " points";
        }

        static object CurrentQuest()
        {
            var controller = GameApi.FindSingleton(Symbols.CouncilQuestController);
            var quests = controller == null ? null : GameApi.Member(controller, Symbols.CurrentQuests) as IEnumerable;
            if (quests != null) foreach (var quest in quests) return quest;
            return null;
        }

        static string Quest(string type)
        {
            var quest = CurrentQuest();
            if (quest == null || GameApi.NameOf(GameApi.Member(quest, Symbols.QuestType)) != type) return null;
            return "current request, " + Int(quest, Symbols.TargetAmountRemaining) + " to go";
        }

        /// <summary>Gems or tomes inside the container; they only go in once it is held.</summary>
        static string Collection(string container)
        {
            if (!HeirloomChallenges.Holding(container)) return "not held";
            var panel = GameApi.Member(GameApi.FindSingleton(Symbols.HeirloomsPanel),
                                       container == "Bookshelf" ? Symbols.BookshelfPanel : Symbols.JewelleryBoxPanel);
            return Count(Many(panel, Symbols.PanelItems)) + " of " + Count(Many(panel, Symbols.PanelSlots));
        }

        internal static int Count(IEnumerable items)
        {
            var count = 0;
            foreach (var item in items) count++;
            return count;
        }

        /// <summary>The end screen's total if the run ended now: VictoryScreenSequence.AnimatedSequence's sum.</summary>
        static int EndScore()
        {
            var gold = Int(GameApi.FindSingleton(Symbols.ScoreController), Symbols.Money);
            foreach (var heirloom in Many(GameApi.FindSingleton(Symbols.ItemHeirloomController), Symbols.Items)) gold += Int(heirloom, Symbols.SellPrice);

            var total = Math.Min(gold * 10, 1000);
            var tally = GameApi.FindSingleton(Symbols.MilestoneScoreTally);
            foreach (var score in Many(tally, Symbols.MilestoneScores)) total += Int(score, "Value");
            var rank = Int(Game, Symbols.CurrentRank);
            return total + Mathf.RoundToInt(total * (rank / 10f));
        }

        static string Clears(string rest)
        {
            var pairs = Ids.AllPairs();
            var won = 0;
            foreach (var pair in pairs) if (ApState.IsDone(pair)) won++;
            var text = won + " of " + pairs.Count + " pairs";
            return rest == "AllPairsRank10" && !ApState.IsDone(Ids.Rank(Ids.TopRank)) ? text + ", rank 10 not won yet" : text;
        }
    }
}
