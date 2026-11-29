using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Neuter the achievement system (DESIGN 15).
    ///
    /// Why it has to happen at all: <c>AchievementsHandler.EvaluateAchievements</c> derives its whole
    /// result from <c>VictoriesState</c> and lifetime stats, and runs from Start, Update and
    /// AddVictory. On an established profile it would fire WinAll21Combos, WinAll21CombosRank10,
    /// UnlockArcane, UnlockRogues and all ten rank achievements the moment the game launches —
    /// auto-completing a large block of the location list before the player has done anything.
    ///
    /// Mechanism: DESIGN 15 specifies swapping the handler's <c>IAchievementPlatform</c> for a no-op
    /// and re-arming per scene, because <c>AchievementsHandler</c> is a scene singleton. This client
    /// instead no-ops the two handler methods, which is strictly stronger here:
    ///
    ///   * the patch is IL-level on the type, so there is nothing to re-arm and scene churn cannot
    ///     drop it — the trap the field swap exists to work around cannot happen;
    ///   * a no-op platform would still have to be an implementation of <c>IAchievementPlatform</c>,
    ///     whose four members are only knowable from a decompile, so the field swap cannot be built
    ///     against a verified symbol table.
    ///
    /// Effect is the same: no achievement is computed, no platform (Steam) call is made, and no
    /// achievement state is written. The only difference is <c>UnlockState._achievedBuildings</c>,
    /// which nothing in the unlock path reads — AP owns the predicates, so this is cosmetic at worst.
    /// </summary>
    internal static class Achievements
    {
        static bool _active;

        internal static void Install(Harmony harmony)
        {
            var evaluation = GameApi.PatchGroup(harmony, typeof(Patch_EvaluateAchievements), "achievements: EvaluateAchievements neutered");
            var achieve = GameApi.PatchGroup(harmony, typeof(Patch_Achieve), "achievements: Achieve neutered");
            _active = evaluation && achieve;
        }

        /// <summary>
        /// Called on every scene load. There is deliberately nothing to re-arm; this reports the one
        /// case that matters — if a patch failed, a pre-existing profile can still fire achievements.
        /// </summary>
        internal static void OnSceneChanged()
        {
            if (_active) return;
            Log.Once("achievements:inactive",
                "achievement neutering is not active (a patch failed at startup); a profile with existing " +
                "victories may fire achievements. AP unlocks and checks are unaffected.");
        }

        static bool SkipWhileAuthoritative()
        {
            try
            {
                return !ApRuntime.Authoritative;
            }
            catch (Exception)
            {
                return true;
            }
        }

        [HarmonyPatch]
        static class Patch_EvaluateAchievements
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.AchievementsHandler, Symbols.EvaluateAchievements);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                return SkipWhileAuthoritative();
            }
        }

        [HarmonyPatch]
        static class Patch_Achieve
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.AchievementsHandler, Symbols.Achieve);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                return SkipWhileAuthoritative();
            }
        }
    }
}
