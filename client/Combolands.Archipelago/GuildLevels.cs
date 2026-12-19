using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Guild levels follow AP progress (DESIGN 13, row 70).
    ///
    /// Vanilla levels guilds with XP, which UnlockGate suppresses, so every guild in an AP profile sat
    /// at level 0. Two milestone bonuses read that level (MilestoneScreen: +1 ban at Village per picked
    /// major guild at level 5 or more, +1 at Small City per guild at max level), as do guild select
    /// and the end screens. A postfix on UnlockStateController.GetUnlockStateForGuild, which all of
    /// them go through, writes the level the held building tiers stand for: T1 -> 2, T2 -> 4,
    /// T3 -> 7, T4 -> max (10), the TierPositions edges. Audited: the level only derives unlocks in
    /// UnlockState.AddExpToGuild, reached from the suppressed AddXp and debug unlock-all cheats.
    /// </summary>
    internal static class GuildLevels
    {
        static readonly int[] LevelForTier = { 0, 2, 4, 7, 10 };

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_GetUnlockStateForGuild), "guild levels follow held tiers");
        }

        /// <summary>A guild's saved state with its AP level already written, or null.</summary>
        internal static object StateOf(string guild)
        {
            var controller = GameApi.FindSingleton(Symbols.UnlockStateController);
            var categoryType = GameApi.FindType(Symbols.GamePieceCategory);
            if (controller == null || categoryType == null || !Enum.IsDefined(categoryType, guild)) return null;
            var read = GameApi.FindMethod(controller.GetType(), Symbols.GetUnlockStateForGuild, 1);
            return GameApi.Invoke(read, controller, Enum.Parse(categoryType, guild));
        }

        /// <summary>
        /// Touch every guild's state so the postfix writes it now, not only when a screen asks. The end
        /// screen builds itself once, possibly before the connection is authoritative, and would show
        /// stale vanilla flags (first live check, 2026-12-11). Run on connect and on each item.
        /// </summary>
        internal static void SyncAll()
        {
            if (!ApRuntime.Authoritative) return;
            try
            {
                var controller = GameApi.FindSingleton(Symbols.UnlockStateController);
                var categoryType = GameApi.FindType(Symbols.GamePieceCategory);
                if (controller == null || categoryType == null) return;
                foreach (var guild in GameApi.AllGuildNames)
                {
                    if (guild == "Neutral") continue;
                    object category;
                    try { category = Enum.Parse(categoryType, guild); }
                    catch (Exception) { continue; }
                    GameApi.InvokeByName(controller, Symbols.GetUnlockStateForGuild, category);
                }
                EndScreen.Refresh();
            }
            catch (Exception e)
            {
                Log.Once("guildlevels:sync", "could not sync guild states: " + e.Message);
            }
        }

        [HarmonyPatch]
        static class Patch_GetUnlockStateForGuild
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.GetUnlockStateForGuild);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, object __result)
            {
                if (!ApRuntime.Authoritative || __result == null || __args == null || __args.Length == 0) return;
                try
                {
                    var guild = GameApi.NameOf(__args[0]);
                    if (string.IsNullOrEmpty(guild) || guild == "Neutral") return;

                    // The end screen decides locked/unlocked from this flag, not from AP (row 71).
                    var unlocked = Traverse.Create(__result).Field(Symbols.GuildStateIsUnlocked);
                    var granted = Grants.GuildGranted(guild);
                    if (!(unlocked.GetValue() is bool) || (bool)unlocked.GetValue() != granted)
                    {
                        unlocked.SetValue(granted);
                        Log.Info("guild state: " + guild + " unlocked flag set to " + granted + " (AP).");
                    }

                    if (!Grants.IsMajorGuild(guild)) return;
                    var level = LevelForTier[Math.Max(0, Math.Min(4, Grants.HighestBuildingTier(guild)))];
                    var field = Traverse.Create(__result).Field(Symbols.CurrentLevel);
                    int current;
                    if (GameApi.TryInt(field.GetValue(), out current) && current == level) return;
                    field.SetValue(level);
                }
                catch (Exception e)
                {
                    Log.Once("guildlevels", "could not set a guild level from AP progress: " + e.Message);
                }
            }
        }
    }
}
