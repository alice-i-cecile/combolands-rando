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
        static readonly int[] BuildingThresholds = { 10, 25, 50, 75, 100 };
        static readonly int[] ActivationThresholds = { 10, 25, 50, 100, 250, 500 };
        static readonly string[] MultiplierThresholds = { "1.5", "2", "5", "10", "25", "100" };

        const string Enchant10Location = "Challenge.Enchant10";
        const string NegativeLocation = "Challenge.Negative10000";
        const float EnchantTarget = 10f;
        const long NegativeTarget = -10000;

        const string FillLocation = "Buildings.Fill";
        const string BanAllLocation = "Challenge.BanAll";
        const string NineGuildsLocation = "Challenge.NineGuilds";
        const int GuildCount = 9;

        /// <summary>Hazards are buildings too ("Corrupted Mine" and so on); they do not count as yours.</summary>
        const string HazardPrefix = "Corrupted";

        /// <summary>Map features with a real category: the ruins the map starts with.</summary>
        static readonly string[] MapFeatures = { "Ruin", "MagicRuin" };

        static int _buildings;
        static int _peakBuildings;
        static int _peakActivations;
        static float _peakMultiplier;
        static float _peakEnchant;
        static long _lowestScore;
        static int _poolSize;
        static int _poolBanned;
        static readonly HashSet<string> GuildsBuilt = new HashSet<string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> CategoryOfTag = new Dictionary<string, string>(StringComparer.Ordinal);

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_ExecuteNextTrigger), "activations -> activations-in-one-turn checks");
            GameApi.PatchGroup(harmony, typeof(Patch_TriggersCompleted), "end of turn -> buildings-on-map checks");
            GameApi.PatchGroup(harmony, typeof(Patch_Built), "building built -> nine-guilds challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_DismissTag), "ban -> ban-the-whole-pool challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_ChangeEnchantment), "enchantment -> x10 enchantment challenge");
        }

        /// <summary>Run start: report the last run's peaks (for retuning row 94), then reset.</summary>
        internal static void OnRunBoundary()
        {
            if (_peakBuildings > 0 || _peakActivations > 0)
            {
                Log.Info("last run's peaks: " + _peakBuildings + " buildings on the map, " + _peakActivations +
                         " activations in one turn, x" + _peakMultiplier.ToString("0.##") + " building multiplier, x" +
                         (_peakEnchant + 1f).ToString("0.##") + " enchantment, lowest score " + _lowestScore + ".");
            }
            _buildings = 0;
            _peakBuildings = 0;
            _peakActivations = 0;
            _peakMultiplier = 0f;
            _peakEnchant = 0f;
            _lowestScore = 0;
            GuildsBuilt.Clear();
            _poolSize = 0;
            _poolBanned = 0;
        }

        static void OnActivations(int count)
        {
            if (count > _peakActivations) _peakActivations = count;
            for (var i = 0; i < ActivationThresholds.Length; i++)
            {
                if (count >= ActivationThresholds[i]) Hooks.Emit("Activations." + ActivationThresholds[i]);
            }
        }

        /// <summary>
        /// Count the map once the turn's chain has settled. Guilds are not taken from here: the map starts
        /// with special buildings (a Bandit Camp is Rogues, a Magic Portal Arcane) the player never built.
        /// </summary>
        static void OnTurnSettled()
        {
            var grid = GameApi.Member(GameApi.FindSingleton(Symbols.MapController), Symbols.Grid) as IEnumerable;
            if (grid == null) return;

            var buildings = 0;
            var topMultiplier = 0f;
            var full = true;
            var anyTile = false;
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
                    if (!(GameApi.Member(tile, Symbols.CantBuildOn) is bool && (bool)GameApi.Member(tile, Symbols.CantBuildOn))) full = false;
                    continue;
                }
                var tag = GameApi.Member(building, Symbols.Tag);
                var name = GameApi.NameOf(tag);
                if (!string.IsNullOrEmpty(name)) MapChallenges.Add(tile, building, name, IsHazard(tag, name));
                if (!IsCityBuilding(tag)) continue;
                buildings++;
                var multiplier = GameApi.Member(building, Symbols.Multiplier);
                if (multiplier is float && (float)multiplier > topMultiplier) topMultiplier = (float)multiplier;
            }
            if (!anyTile) return;
            MapChallenges.Settle();

            _buildings = buildings;
            if (buildings > _peakBuildings) _peakBuildings = buildings;
            Log.Debug("map: " + buildings + " city buildings" + (full ? ", every tile filled" : "") + ".");
            for (var i = 0; i < BuildingThresholds.Length; i++)
            {
                if (buildings >= BuildingThresholds[i]) Hooks.Emit("Buildings." + BuildingThresholds[i]);
            }
            if (full) Hooks.Emit(FillLocation);

            if (topMultiplier > _peakMultiplier) _peakMultiplier = topMultiplier;
            for (var i = 0; i < MultiplierThresholds.Length; i++)
            {
                var needed = float.Parse(MultiplierThresholds[i], System.Globalization.CultureInfo.InvariantCulture);
                // A hair of tolerance: 1.5 built from tenths can land on 1.4999999.
                if (topMultiplier >= needed - 0.001f) Hooks.Emit("Multiplier." + MultiplierThresholds[i]);
            }

            long score;
            if (TryLong(GameApi.Member(GameApi.FindSingleton(Symbols.ScoreController), Symbols.Score), out score))
            {
                if (score < _lowestScore) _lowestScore = score;
                if (score <= NegativeTarget) Hooks.Emit(NegativeLocation);
            }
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
            if (enchant > _peakEnchant) _peakEnchant = enchant;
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

        /// <summary>
        /// This run's number behind one of these checks, for the Checks tab (row 102), or null. Buildings
        /// is the count now; the others are this run's best, which is what their checks ask for.
        /// </summary>
        internal static string Reading(string prefix, string rest)
        {
            switch (prefix)
            {
                case "Buildings.": return rest == "Fill" ? null : _buildings + " now";
                case "Activations.": return "best " + _peakActivations;
                case "Multiplier.": return "best x" + Math.Max(1f, _peakMultiplier).ToString("0.##");
                case "Challenge.":
                    switch (rest)
                    {
                        case "NineGuilds": return GuildsBuilt.Count + " so far";
                        case "Enchant10": return "best x" + (_peakEnchant + 1f).ToString("0.##");
                        case "Negative10000": return "lowest " + _lowestScore;
                        case "BanAll": return _poolSize > 0 ? _poolBanned + " of " + _poolSize : null;
                        default: return MapChallenges.Reading(rest) ?? HeirloomChallenges.Reading(rest);
                    }
                default: return null;
            }
        }

        static void NoteGuild(object building)
        {
            var guild = GuildOf(GameApi.Member(building, Symbols.Tag));
            if (guild == null || !GuildsBuilt.Add(guild)) return;
            Log.Info("guilds built this run: " + GuildsBuilt.Count + " (" + guild + ").");
            if (GuildsBuilt.Count >= GuildCount) Hooks.Emit(NineGuildsLocation);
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
        /// chosen guilds' buildings), narrowed to the ones unlocked, since a locked building can never be
        /// offered and so can never be banned.
        /// </summary>
        static void CheckBanAll(object pool)
        {
            var all = GameApi.Member(pool, Symbols.AllInPool) as IEnumerable;
            var banned = GameApi.Member(pool, Symbols.Dismissed) as IEnumerable;
            if (all == null || banned == null) return;

            var bannedNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tag in banned) bannedNames.Add(GameApi.NameOf(tag));

            var behaviours = GameApi.StaticMember(Symbols.BuildingBehaviours, Symbols.Instance);
            var lookup = behaviours == null ? null : GameApi.FindMethod(behaviours.GetType(), Symbols.GetBehaviourFor, 1);
            var remaining = 0;
            var total = 0;
            foreach (var tag in all)
            {
                var behaviour = GameApi.Invoke(lookup, behaviours, tag);
                var unlocked = behaviour == null ? null : GameApi.FindMethod(behaviour.GetType(), Symbols.IsUnlocked, 0);
                var isUnlocked = GameApi.Invoke(unlocked, behaviour);
                if (!(isUnlocked is bool) || !(bool)isUnlocked) continue;
                total++;
                if (!bannedNames.Contains(GameApi.NameOf(tag))) remaining++;
            }
            Log.Info("bans: " + (total - remaining) + "/" + total + " of this run's pool banned.");
            _poolSize = total;
            _poolBanned = total - remaining;
            if (total > 0 && remaining == 0) Hooks.Emit(BanAllLocation);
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
