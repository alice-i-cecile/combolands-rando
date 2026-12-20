using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Checks added on 2026-12-12 (DESIGN 13, rows 93-94): buildings on the map at once, activations in
    /// one turn, and the two challenges (ban the whole pool; build from all nine guilds in one run).
    ///
    /// Terms are the game's: a turn is one placement and the trigger chain it starts (one
    /// <c>TriggerQueue.Run</c>); an activation is a building firing in that chain, which the game counts
    /// in <c>TriggerQueue._scoringTriggerCounter</c> (the same counter that starts the crowd cheering).
    /// Each check is emitted the moment its threshold is crossed; Emit ignores repeats and locations the
    /// seed does not have.
    /// </summary>
    internal static class MapChecks
    {
        static readonly int[] BuildingThresholds = { 25, 50, 100, 150, 200 };
        static readonly int[] ActivationThresholds = { 10, 25, 50, 100, 250, 500 };
        static readonly string[] MultiplierThresholds = { "1.5", "2", "5", "10", "25", "100" };

        const string Enchant10Location = "Challenge.Enchant10";
        const string NegativeLocation = "Challenge.Negative10000";
        const float EnchantTarget = 10f;
        const long NegativeTarget = -10000;

        const string FillLocation = "Buildings.Fill";
        const string BanAllLocation = "Challenge.BanAll";
        /// <summary>CitySize.Village, the last stage that opens more of the pool (_TempleWing.CanAddToDraftingPool).</summary>
        const int LastStageGate = 4;
        const string NineGuildsLocation = "Challenge.NineGuilds";
        const int GuildCount = 9;

        /// <summary>Hazards are buildings too ("Corrupted Mine" and so on); they do not count as yours.</summary>
        const string HazardPrefix = "Corrupted";

        /// <summary>Map features with a real category: the ruins the map starts with.</summary>
        static readonly string[] MapFeatures = { "Ruin", "MagicRuin" };

        // The map as last counted, for the Checks tab.
        const float MapFreshSeconds = 2f;
        static float _countedAt = -1f;
        static int _buildings;
        static int _tilesLeft;
        static int _wings;

        static readonly string[] TempleWings = { "TempleNorthWing", "TempleEastWing", "TempleWestWing", "TempleSouthWing" };
        static readonly Dictionary<string, string> CategoryOfTag = new Dictionary<string, string>(StringComparer.Ordinal);

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_ExecuteNextTrigger), "activations -> activations-in-one-turn checks");
            GameApi.PatchGroup(harmony, typeof(Patch_TriggersCompleted), "end of turn -> buildings-on-map checks");
            GameApi.PatchGroup(harmony, typeof(Patch_Built), "building built -> nine-guilds challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_DismissTag), "ban -> ban-the-whole-pool challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_ChangeEnchantment), "enchantment -> x10 enchantment challenge");
        }

        /// <summary>A different run or scene: what was counted before says nothing about it.</summary>
        internal static void Forget()
        {
            _countedAt = -1f;
        }

        static void OnActivations(int count)
        {
            if (count > RunProgress.Now.PeakActivations) RunProgress.Now.PeakActivations = count;
            for (var i = 0; i < ActivationThresholds.Length; i++)
            {
                if (count >= ActivationThresholds[i]) Hooks.Emit("Activations." + ActivationThresholds[i]);
            }
        }

        /// <summary>The turn's chain has settled: count the map and send whatever it has reached.</summary>
        static void OnTurnSettled()
        {
            try
            {
                var pool = GameApi.FindSingleton(Symbols.BuildingPool);
                if (pool != null) CheckBanAll(pool);
            }
            catch (Exception e) { Log.Once("banall:turn", "ban-everything turn check failed: " + e.Message); }

            float topMultiplier;
            if (!CountMap(out topMultiplier)) return;
            MapChallenges.Send();

            // The counter is cleared when the next chain starts, so it still holds this one's total.
            int activations;
            if (GameApi.TryInt(GameApi.Member(GameApi.FindSingleton(Symbols.TriggerQueue), Symbols.ScoringTriggerCounter), out activations))
            {
                RunProgress.Now.LastActivations = activations;
            }

            if (_buildings > RunProgress.Now.PeakBuildings) RunProgress.Now.PeakBuildings = _buildings;
            Log.Debug("map: " + _buildings + " city buildings, " + _tilesLeft + " tile(s) left.");
            for (var i = 0; i < BuildingThresholds.Length; i++)
            {
                if (_buildings >= BuildingThresholds[i]) Hooks.Emit("Buildings." + BuildingThresholds[i]);
            }
            if (_tilesLeft == 0) Hooks.Emit(FillLocation);

            if (topMultiplier > RunProgress.Now.PeakMultiplier) RunProgress.Now.PeakMultiplier = topMultiplier;
            for (var i = 0; i < MultiplierThresholds.Length; i++)
            {
                var needed = float.Parse(MultiplierThresholds[i], System.Globalization.CultureInfo.InvariantCulture);
                // A hair of tolerance: 1.5 built from tenths can land on 1.4999999.
                if (topMultiplier >= needed - 0.001f) Hooks.Emit("Multiplier." + MultiplierThresholds[i]);
            }

            long score;
            if (TryLong(GameApi.Member(GameApi.FindSingleton(Symbols.ScoreController), Symbols.Score), out score))
            {
                if (score < RunProgress.Now.LowestScore) RunProgress.Now.LowestScore = score;
                if (score <= NegativeTarget) Hooks.Emit(NegativeLocation);
            }
        }

        /// <summary>Recount for the Checks tab. Sends nothing: checks are made at the end of a turn only.</summary>
        static void CountIfStale()
        {
            if (_countedAt >= 0f && UnityEngine.Time.unscaledTime - _countedAt < MapFreshSeconds) return;
            // Mid-chain the map is still changing; keep the last count until it settles.
            var running = GameApi.Member(GameApi.FindSingleton(Symbols.TriggerQueue), Symbols.QueueIsRunning);
            if (_countedAt >= 0f && running is bool && (bool)running) return;
            float ignored;
            if (!CountMap(out ignored)) throw new InvalidOperationException("the map could not be read");
        }

        /// <summary>
        /// Walk the grid. Guilds are not taken from here: the map starts with special buildings (a Bandit
        /// Camp is Rogues, a Magic Portal Arcane) the player never built.
        /// </summary>
        static bool CountMap(out float topMultiplier)
        {
            topMultiplier = 0f;
            var grid = GameApi.Member(GameApi.FindSingleton(Symbols.MapController), Symbols.Grid) as IEnumerable;
            if (grid == null) return false;

            var buildings = 0;
            var left = 0;
            var anyTile = false;
            var wings = new HashSet<string>(StringComparer.Ordinal);
            MapChallenges.Begin();
            foreach (var tile in grid)
            {
                anyTile = true;
                var building = GameApi.Member(tile, Symbols.TileBuilding);
                // A destroyed Unity object is "null" to the game but not to C#.
                if (building is UnityEngine.Object && (UnityEngine.Object)building == null) building = null;
                if (building == null)
                {
                    // The game's own Ecumenopolis test: every tile built on or unbuildable.
                    if (!(GameApi.Member(tile, Symbols.CantBuildOn) is bool && (bool)GameApi.Member(tile, Symbols.CantBuildOn))) left++;
                    continue;
                }
                var tag = GameApi.Member(building, Symbols.Tag);
                var name = GameApi.NameOf(tag);
                if (!string.IsNullOrEmpty(name)) MapChallenges.Add(tile, building, name, IsHazard(tag, name));
                if (Array.IndexOf(TempleWings, name) >= 0) wings.Add(name);
                if (!IsCityBuilding(tag)) continue;
                buildings++;
                var multiplier = GameApi.Member(building, Symbols.Multiplier);
                if (multiplier is float && (float)multiplier > topMultiplier) topMultiplier = (float)multiplier;
            }
            if (!anyTile) return false;
            MapChallenges.Settle();
            _buildings = buildings;
            _tilesLeft = left;
            _wings = wings.Count;
            _countedAt = UnityEngine.Time.unscaledTime;
            return true;
        }

        static bool TryLong(object value, out long result)
        {
            result = 0;
            if (value == null) return false;
            try { result = Convert.ToInt64(value); return true; }
            catch (Exception) { return false; }
        }

        /// <summary>The score panel shows Enchantment as x(1 + Enchant); it decays each turn, so check every change.</summary>
        static void OnEnchantment(object scorer)
        {
            var value = GameApi.Member(scorer, Symbols.Enchant);
            if (!(value is float)) return;
            var enchant = (float)value;
            if (enchant > RunProgress.Now.PeakEnchant) RunProgress.Now.PeakEnchant = enchant;
            if (enchant + 1f >= EnchantTarget - 0.001f) Hooks.Emit(Enchant10Location);
        }

        /// <summary>
        /// A building the player's city is made of. Scenery (trees, rocks, fish, ore, herbs, flowers, berry
        /// bushes, lumber) has no major category, hazards are "Corrupted" buildings, and ruins are part of
        /// the map; none of those count.
        /// </summary>
        internal static bool IsCityBuilding(object tag)
        {
            var name = GameApi.NameOf(tag);
            if (string.IsNullOrEmpty(name) || name.StartsWith(HazardPrefix, StringComparison.Ordinal)) return false;
            if (Array.IndexOf(MapFeatures, name) >= 0) return false;
            var category = CategoryOf(tag);
            return category != null && category != "None" && category != "Hazard";
        }

        static bool IsHazard(object tag, string name)
        {
            return name.StartsWith(HazardPrefix, StringComparison.Ordinal) || CategoryOf(tag) == "Hazard";
        }

        /// <summary>This run's progress towards one of these checks, for the Checks tab (rows 102 and 127).</summary>
        internal static string Reading(string prefix, string rest)
        {
            var run = RunProgress.Now;
            switch (prefix)
            {
                case "Activations.": return "best " + run.PeakActivations + ", last week " + run.LastActivations;
                case "Multiplier.": return "best x" + Math.Max(1f, run.PeakMultiplier).ToString("0.##");
                case "Buildings.":
                    CountIfStale();
                    return rest == "Fill" ? _tilesLeft + " tiles left" : _buildings + " now";
                case "Temple.":
                    CountIfStale();
                    return _wings + " of " + TempleWings.Length + " wings";
                case "Challenge.": break;
                default: return null;
            }

            switch (rest)
            {
                case "NineGuilds": return run.GuildsBuilt.Count + " of " + GuildCount + MissingGuilds(run.GuildsBuilt);
                case "Enchant10":
                    var enchant = GameApi.Member(GameApi.FindSingleton(Symbols.ScoreController), Symbols.Enchant);
                    if (!(enchant is float)) throw new MissingMemberException(Symbols.Enchant);
                    return "x" + ((float)enchant + 1f).ToString("0.##") + " now, best x" + (run.PeakEnchant + 1f).ToString("0.##");
                case "Negative10000": return "lowest " + run.LowestScore;
                case "BanAll":
                    var pool = GameApi.FindSingleton(Symbols.BuildingPool);
                    if (pool == null) return null; // between runs
                    int banned, total;
                    if (!CountBans(pool, out banned, out total)) throw new MissingMemberException(Symbols.AllInPool);
                    return banned + " of " + total;
                default:
                    CountIfStale();
                    return MapChallenges.Reading(rest);
            }
        }

        static string MissingGuilds(List<string> built)
        {
            var missing = new List<string>();
            foreach (var guild in GuildCategories) if (!built.Contains(guild)) missing.Add(Names.Shown(guild));
            return missing.Count == 0 || missing.Count > 4 ? "" : ", missing " + string.Join(", ", missing.ToArray());
        }

        static void NoteGuild(object building)
        {
            var guild = GuildOf(GameApi.Member(building, Symbols.Tag));
            var built = RunProgress.Now.GuildsBuilt;
            if (guild == null || built.Contains(guild)) return;
            built.Add(guild);
            Log.Info("guilds built this run: " + built.Count + " (" + guild + ").");
            if (built.Count >= GuildCount) Hooks.Emit(NineGuildsLocation);
        }

        /// <summary>The building's guild (its major category, if that is one of the nine).</summary>
        static string GuildOf(object tag)
        {
            var category = CategoryOf(tag);
            return category != null && Array.IndexOf(GuildCategories, category) >= 0 ? category : null;
        }

        /// <summary>A building's major category by name ("Industrial", "None", ...), cached per tag.</summary>
        static string CategoryOf(object tag)
        {
            var name = GameApi.NameOf(tag);
            if (string.IsNullOrEmpty(name)) return null;
            string category;
            if (CategoryOfTag.TryGetValue(name, out category)) return category;

            var behaviours = GameApi.StaticMember(Symbols.BuildingBehaviours, Symbols.Instance);
            var lookup = behaviours == null ? null : GameApi.FindMethod(behaviours.GetType(), Symbols.GetBehaviourFor, 1);
            var behaviour = GameApi.Invoke(lookup, behaviours, tag);
            var major = behaviour == null ? null : GameApi.FindMethod(behaviour.GetType(), Symbols.GetBehaviourMajorCategory, 1);
            category = GameApi.NameOf(GameApi.Invoke(major, behaviour, new object[] { null }));
            if (category != null) CategoryOfTag[name] = category;
            return category;
        }

        /// <summary>GamePieceCategoryExtensions.IsGuildCategory: the seven majors, Arcane and Rogues.</summary>
        static readonly string[] GuildCategories =
        {
            "Agricultural", "Commercial", "Marine", "Civic", "Industrial", "Martial", "Frontier", "Arcane", "Rogues"
        };

        /// <summary>
        /// Every building this run could draft is banned. The pool is the game's <c>_allInPool</c> (both
        /// chosen guilds' buildings), narrowed to unlocked buildings that are either already banned or
        /// pass vanilla's own <c>CanAddToDraftingPool</c>. A locked building can never be offered, and
        /// neither can an unlocked one that vanilla currently excludes (a Temple wing whose partner is
        /// missing or which is already on the map, Reservoir/Irrigation's map conditions, Quay without
        /// a port, Inn without enough rares, a vote-gated Arcane/Rogues building, our own payoff gate);
        /// those can never be dismissed, so counting them made the challenge impossible.
        ///
        /// Most buildings are also held back by stage: a run opens with a few starters, the rest come at Tiny
        /// Hamlet and the Temple's wings at Quaint Village. Those will be offered, so until every stage gate
        /// is open all unlocked buildings count; otherwise the first four dismissals finished the challenge.
        /// </summary>
        static bool CountBans(object pool, out int bannedCount, out int total, List<string> skipped = null)
        {
            bannedCount = 0;
            total = 0;
            var all = GameApi.Member(pool, Symbols.AllInPool) as IEnumerable;
            var banned = GameApi.Member(pool, Symbols.Dismissed) as IEnumerable;
            if (all == null || banned == null) return false;

            var bannedNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tag in banned) bannedNames.Add(GameApi.NameOf(tag));

            var gatesOpen = StageGatesOpen();
            var behaviours = GameApi.StaticMember(Symbols.BuildingBehaviours, Symbols.Instance);
            var lookup = behaviours == null ? null : GameApi.FindMethod(behaviours.GetType(), Symbols.GetBehaviourFor, 1);
            foreach (var tag in all)
            {
                var behaviour = GameApi.Invoke(lookup, behaviours, tag);
                if (behaviour == null) continue;
                var unlocked = GameApi.FindMethod(behaviour.GetType(), Symbols.IsUnlocked, 0);
                var isUnlocked = GameApi.Invoke(unlocked, behaviour);
                if (!(isUnlocked is bool) || !(bool)isUnlocked) continue;
                var name = GameApi.NameOf(tag);
                if (bannedNames.Contains(name)) { total++; bannedCount++; continue; }
                if (!gatesOpen) { total++; continue; }
                var canDraft = GameApi.FindMethod(behaviour.GetType(), Symbols.CanAddToDraftingPool, 0);
                var draftable = canDraft == null ? null : GameApi.Invoke(canDraft, behaviour);
                if (draftable is bool && (bool)draftable) total++;
                else if (skipped != null) skipped.Add(name);
            }
            return true;
        }

        /// <summary>From Quaint Village on, no building is waiting for a later stage.</summary>
        static bool StageGatesOpen()
        {
            var milestone = GameApi.Member(GameApi.FindSingleton(Symbols.MilestoneManager), Symbols.CurrentMilestone);
            int size;
            return GameApi.TryInt(GameApi.Member(milestone, Symbols.CitySize), out size) && size >= LastStageGate;
        }

        static string _lastBanSummary;

        static void CheckBanAll(object pool)
        {
            int banned, total;
            var skipped = new List<string>();
            if (!CountBans(pool, out banned, out total, skipped)) return;
            var summary = "bans: " + banned + "/" + total + " of this run's pool banned" +
                          (skipped.Count > 0 ? "; not draftable now: " + string.Join(", ", skipped.ToArray()) : "");
            if (!string.Equals(summary, _lastBanSummary, StringComparison.Ordinal))
            {
                _lastBanSummary = summary;
                Log.Info(summary + ".");
            }
            if (total > 0 && banned == total) Hooks.Emit(BanAllLocation);
        }

        [HarmonyPatch]
        static class Patch_ExecuteNextTrigger
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.TriggerQueue, Symbols.ExecuteNextTrigger);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, float __result)
            {
                if (__result <= 0f) return;
                try
                {
                    int count;
                    if (GameApi.TryInt(GameApi.Member(__instance, Symbols.ScoringTriggerCounter), out count)) OnActivations(count);
                }
                catch (Exception e)
                {
                    Log.Once("activations:hook", "activation hook failed: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_TriggersCompleted
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.TriggersCompleted);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { OnTurnSettled(); }
                catch (Exception e) { Log.Once("map:hook", "map count hook failed: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_Built
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.TriggerController, Symbols.AddOnBuiltTrigger);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args)
            {
                try
                {
                    if (__args != null && __args.Length > 0 && __args[0] != null) NoteGuild(__args[0]);
                }
                catch (Exception e)
                {
                    Log.Once("guilds:hook", "nine-guilds hook failed: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_ChangeEnchantment
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ScoreController, Symbols.ChangeEnchantment);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try { OnEnchantment(__instance); }
                catch (Exception e) { Log.Once("enchant:hook", "enchantment hook failed: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_DismissTag
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.BuildingPool, Symbols.DismissTag);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try { CheckBanAll(__instance); }
                catch (Exception e) { Log.Once("banall:hook", "ban-everything hook failed: " + e.Message); }
            }
        }
    }
}
