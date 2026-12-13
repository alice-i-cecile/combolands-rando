using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Makes Archipelago the only source of unlocks (DESIGN 11.4).
    ///
    /// Two halves:
    ///   * the six unlock predicates consult <see cref="Grants"/> instead of the vanilla save, which
    ///     is what moves the draft pool and the UI without touching a single asset;
    ///   * the five vanilla progression mutators become no-ops, so a handful of runs cannot
    ///     silently unlock everything regardless of what the multiworld sent.
    ///
    /// Everything is a no-op while <see cref="ApRuntime.Authoritative"/> is false, so an AP-less
    /// session is byte-for-byte vanilla behaviour.
    ///
    /// Argument handling: Harmony's <c>object[] __args</c> is used rather than typed parameters.
    /// That keeps this file free of any game enum type, so a renamed or re-numbered enum cannot break
    /// the build, and the sparse, unstable <c>GamePieceCategory</c> / <c>GameTag</c> integers are
    /// never keyed on: identity is always the enum's name, except for the building/heirloom split,
    /// which needs the id range (buildings &lt; 500, heirlooms &gt;= 500).
    /// </summary>
    internal static class UnlockGate
    {
        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_IsBuildingUnlocked), "gate: buildings");
            GameApi.PatchGroup(harmony, typeof(Patch_IsHeirloomUnlocked), "gate: heirlooms");
            GameApi.PatchGroup(harmony, typeof(Patch_IsMechanicUnlocked), "gate: mechanics");
            GameApi.PatchGroup(harmony, typeof(Patch_IsCharacterUnlocked), "gate: councillors");
            GameApi.PatchGroup(harmony, typeof(Patch_AllUnlockedCharacters), "gate: councillor count");
            GameApi.PatchGroup(harmony, typeof(Patch_IsGuildUnlocked), "gate: guilds");
            GameApi.PatchGroup(harmony, typeof(Patch_IsGameTagUnlocked), "gate: generic tags");

            GameApi.PatchGroup(harmony, typeof(Patch_SuppressAddXp), "suppress: AddXp");
            GameApi.PatchGroup(harmony, typeof(Patch_SuppressAddUnlockValue), "suppress: AddUnlockValue");
            GameApi.PatchGroup(harmony, typeof(Patch_SuppressAddAccumulatedUnlockProgress), "suppress: AddAccumulatedUnlockProgress");
            GameApi.PatchGroup(harmony, typeof(Patch_SuppressAddToUnlockTargetValue), "suppress: UnlockState.AddToUnlockTargetValue");
            GameApi.PatchGroup(harmony, typeof(Patch_SuppressAddToUnlockedMidRun), "suppress: GameController.AddToUnlockedMidRun");

            GameApi.PatchGroup(harmony, typeof(Patch_HighestAccessibleRank), "rank ladder: HighestAccessibleRank");
            GameApi.PatchGroup(harmony, typeof(Patch_LockedGuildBanner), "guild picker: locked-banner text");
        }

        /// <summary>
        /// Text shown on a locked guild's banner in the picker while AP is authoritative. Vanilla shows
        /// the profile's own unlock condition ("Earn 0 more gold to unlock"), which AP ignores, so it
        /// read as a bug. Kept short: the banner fits about three short lines.
        /// </summary>
        internal const string LockedGuildText = "Find this guild in the multiworld";

        // ---- helpers ----

        static bool TryTagId(object[] args, out int tagId)
        {
            tagId = 0;
            if (args == null || args.Length == 0) return false;
            return GameApi.TryInt(args[0], out tagId);
        }

        static string ArgName(object[] args)
        {
            if (args == null || args.Length == 0) return null;
            return GameApi.NameOf(args[0]);
        }

        // ---- the six predicates ----

        internal static void OnIsBuildingUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;
            int tagId;
            if (!TryTagId(args, out tagId)) return;
            result = Grants.BuildingGranted(tagId);
        }

        internal static void OnIsHeirloomUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;
            int tagId;
            if (!TryTagId(args, out tagId)) return;
            result = Grants.HeirloomGranted(tagId, result);
        }

        internal static void OnIsMechanicUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;
            var mechanic = ArgName(args);
            if (string.IsNullOrEmpty(mechanic)) return;
            result = Grants.MechanicGranted(mechanic);
        }

        internal static void OnIsCharacterUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;
            var councillor = ArgName(args);
            if (string.IsNullOrEmpty(councillor)) return;
            result = Grants.CouncillorGranted(councillor);
        }

        internal static void OnIsGuildUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;
            var guild = ArgName(args);
            if (string.IsNullOrEmpty(guild)) return;

            // Neutral is a content track, never a selectable faction; it is gated like anything else.
            result = Grants.GuildGranted(guild);
        }

        /// <summary>
        /// The generic gate covers both families, so the split is by id range. A tag that is neither a
        /// building nor an heirloom cannot be granted by any item, so it is left alone rather than
        /// being locked off.
        /// </summary>
        internal static void OnIsGameTagUnlocked(object[] args, ref bool result)
        {
            if (!ApRuntime.Authoritative) return;

            int tagId;
            if (!TryTagId(args, out tagId)) return;
            if (tagId < 0) return;

            result = tagId >= GameApi.HeirloomTagMinId
                ? Grants.HeirloomGranted(tagId, result)
                : Grants.BuildingGranted(tagId);
        }

        // ---- vanilla progression suppression (DESIGN 11.4) ----
        //
        // A prefix returning false skips the original. Where the original has a return value the
        // caller receives default(T): AddXp reports "nothing happened" rather than a bogus amount,
        // which is what we want.

        internal static bool SkipVanillaProgression()
        {
            return !ApRuntime.Authoritative;
        }

        // ---- rank ladder (DESIGN 5) ----
        //
        // This is the one place a game type appears at compile time: a postfix that replaces an enum
        // return needs that enum as a `ref` parameter. Progression.ProgressionRank is verified:
        // None=-1, Explorer=0, Villager=1 .. Regent=10.

        internal static void OnHighestAccessibleRank(ref Progression.ProgressionRank result)
        {
            if (!ApRuntime.Authoritative) return;

            // Every difficulty above Explorer (rank 0) is found, one per Progressive Difficulty (row 119).
            var rank = Grants.RankUps;
            if (rank > Ids.TopRank) rank = Ids.TopRank;
            if (rank < 0) rank = 0;

            result = (Progression.ProgressionRank)rank;
        }

        // ---- patch classes: one per symbol, installed individually ----

        /// <summary>
        /// PackManager offers big favour packs once more than five councillors are unlocked, and counts
        /// them from the profile rather than through IsCharacterUnlocked. The AP profile is always
        /// fresh, so without this the count is always zero and the pack never rolls.
        /// </summary>
        [HarmonyPatch]
        static class Patch_AllUnlockedCharacters
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.GetAllUnlockedCharacters);
            }

            [HarmonyPostfix]
            static void Postfix(ref object __result)
            {
                if (!ApRuntime.Authoritative || __result == null) return;
                try
                {
                    var setType = __result.GetType();
                    var character = setType.GetGenericArguments()[0];
                    var add = setType.GetMethod("Add", new[] { character });
                    var granted = Activator.CreateInstance(setType);
                    foreach (var value in Enum.GetValues(character))
                    {
                        if (Grants.CouncillorGranted(value.ToString())) add.Invoke(granted, new[] { value });
                    }
                    __result = granted;
                }
                catch (Exception e)
                {
                    Log.Once("gate:charactercount", "could not count AP councillors: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_LockedGuildBanner
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CategoryBanner, Symbols.SetUpUnlocksSlider);
            }

            // Replaces the vanilla body while authoritative. Vanilla's version also throws an
            // ArgumentNullException for banners whose condition string is null (seen in every run).
            [HarmonyPrefix]
            static bool Prefix(object __instance)
            {
                if (!ApRuntime.Authoritative) return true;
                try
                {
                    var banner = Traverse.Create(__instance);
                    banner.Field("_unlockProgressSlider").Property("value").SetValue(0f);
                    banner.Field("_unlockConditionText").Property("text").SetValue(LockedGuildText);
                }
                catch (Exception e)
                {
                    Log.Once("banner:text", "could not replace the locked-guild banner text: " + e.Message);
                }
                return false;
            }
        }

        [HarmonyPatch]
        static class Patch_IsBuildingUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsBuildingUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsBuildingUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsBuildingUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_IsHeirloomUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsHeirloomUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsHeirloomUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsHeirloomUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_IsMechanicUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsMechanicUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsMechanicUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsMechanicUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_IsCharacterUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsCharacterUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsCharacterUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsCharacterUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_IsGuildUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsGuildUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsGuildUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsGuildUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_IsGameTagUnlocked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.IsGameTagUnlocked);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, ref bool __result)
            {
                try
                {
                    OnIsGameTagUnlocked(__args, ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("IsGameTagUnlocked gate failed: " + e);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SuppressAddXp
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.AddXp);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                try
                {
                    return SkipVanillaProgression();
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SuppressAddUnlockValue
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.AddUnlockValue);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                try
                {
                    return SkipVanillaProgression();
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SuppressAddAccumulatedUnlockProgress
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.AddAccumulatedUnlockProgress);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                try
                {
                    return SkipVanillaProgression();
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SuppressAddToUnlockTargetValue
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockState, Symbols.AddToUnlockTargetValue);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                try
                {
                    return SkipVanillaProgression();
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SuppressAddToUnlockedMidRun
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.AddToUnlockedMidRun);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                try
                {
                    return SkipVanillaProgression();
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_HighestAccessibleRank
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.VictoriesState, Symbols.GetHighestAccessibleRank);
            }

            [HarmonyPostfix]
            static void Postfix(ref Progression.ProgressionRank __result)
            {
                try
                {
                    OnHighestAccessibleRank(ref __result);
                }
                catch (Exception e)
                {
                    Log.Error("HighestAccessibleRank gate failed: " + e);
                }
            }
        }
    }
}
