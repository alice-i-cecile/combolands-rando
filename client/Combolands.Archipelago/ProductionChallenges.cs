using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Brown Gold (DESIGN 13, row 154): produce 5 or more Manure in a single week. A week is one
    /// game turn (one placement and its trigger chain), reset at GameController.EndTurn. SheepFarm
    /// produces a Manure building through BuildingController.BuildBuildingAt, so count each Manure
    /// created and emit once five have appeared in the week.
    /// </summary>
    internal static class ProductionChallenges
    {
        const string BrownGold = "Challenge.BrownGold";
        const string ManureTag = "Manure";
        const int Target = 5;

        static int _thisWeek;
        static int _bestWeek;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_EndTurn), "week start -> reset manure production");
            GameApi.PatchGroup(harmony, typeof(Patch_ManureBuilt), "manure produced -> Brown Gold challenge");
        }

        internal static void Forget()
        {
            _thisWeek = 0;
            _bestWeek = 0;
        }

        internal static void OnManureProduced()
        {
            if (!RunProgress.RunIsLive()) return;
            _thisWeek++;
            if (_thisWeek > _bestWeek) _bestWeek = _thisWeek;
            if (_thisWeek >= Target) Hooks.Emit(BrownGold);
        }

        internal static string Reading(string challenge)
        {
            if (challenge != "BrownGold") return null;
            return _thisWeek + " this week" + (_bestWeek > _thisWeek ? ", best " + _bestWeek : "");
        }

        [HarmonyPatch]
        static class Patch_EndTurn
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.EndTurn);
            }

            [HarmonyPrefix]
            static void Prefix()
            {
                _thisWeek = 0;
            }
        }

        [HarmonyPatch]
        static class Patch_ManureBuilt
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.BuildingController, Symbols.BuildBuildingAt);
            }

            [HarmonyPostfix]
            static void Postfix(object __result)
            {
                try
                {
                    if (__result == null) return;
                    if (GameApi.NameOf(GameApi.Member(__result, Symbols.Tag)) != ManureTag) return;
                    OnManureProduced();
                }
                catch (Exception e)
                {
                    Log.Once("browngold:hook", "Brown Gold manure hook failed: " + e.Message);
                }
            }
        }
    }
}
