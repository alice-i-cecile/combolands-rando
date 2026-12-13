using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The two heirloom challenges (DESIGN 13, rows 125-126): three copies of one heirloom held at once,
    /// and 10 gold from a single Furniture payout.
    /// </summary>
    internal static class HeirloomChallenges
    {
        const string ThreeAlike = "Challenge.ThreeAlike";
        const string FurnitureLocation = "Challenge.Furniture";
        const int AlikeTarget = 3;
        const int PayoutTarget = 10;

        /// <summary>The building Furniture pays for; the game shows it as "Estate".</summary>
        const string EstateTag = "HouseResidence";

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_AddHeirloom), "heirloom gained -> three-alike challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_Furniture), "Furniture payout -> 10 gold challenge");
        }

        static IEnumerable Held()
        {
            var held = GameApi.Member(GameApi.FindSingleton(Symbols.ItemHeirloomController), Symbols.ItemsIncludingExtraHeirloomPanels) as IEnumerable;
            if (held == null) throw new MissingMemberException(Symbols.ItemsIncludingExtraHeirloomPanels);
            return held;
        }

        internal static bool Holding(string heirloom)
        {
            foreach (var held in Held()) if (GameApi.NameOf(GameApi.Member(held, Symbols.Tag)) == heirloom) return true;
            return false;
        }

        /// <summary>The most copies of one heirloom held now, gems and tomes in their containers included.</summary>
        static int MostAlike()
        {
            var best = 0;
            var alike = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var heirloom in Held())
            {
                var tag = GameApi.NameOf(GameApi.Member(heirloom, Symbols.Tag));
                if (string.IsNullOrEmpty(tag)) continue;
                int count;
                alike.TryGetValue(tag, out count);
                alike[tag] = ++count;
                if (count > best) best = count;
            }
            return best;
        }

        /// <summary>This run's number for the Checks tab (row 102), or null for another challenge.</summary>
        internal static string Reading(string challenge)
        {
            switch (challenge)
            {
                case "ThreeAlike": return MostAlike() + " now";
                case "Furniture": return Estates() + " Estates now, best payout " + RunProgress.Now.BestFurniture;
                default: return null;
            }
        }

        static int Estates()
        {
            var buildings = GameApi.Member(GameApi.FindSingleton(Symbols.BuildingController), Symbols.Buildings) as IEnumerable;
            if (buildings == null) throw new MissingMemberException(Symbols.Buildings);
            var estates = 0;
            foreach (var building in buildings)
            {
                if (GameApi.NameOf(GameApi.Member(building, Symbols.Tag)) == EstateTag) estates++;
            }
            return estates;
        }

        static void OnFurniturePaid(object behaviour)
        {
            int each;
            var money = GameApi.FindMethod(behaviour.GetType(), Symbols.GetMoneyParam, 0);
            if (!GameApi.TryInt(GameApi.Invoke(money, behaviour), out each)) return;

            var paid = Estates() * each;
            if (paid > RunProgress.Now.BestFurniture) RunProgress.Now.BestFurniture = paid;
            if (paid >= PayoutTarget) Hooks.Emit(FurnitureLocation);
        }

        [HarmonyPatch]
        static class Patch_AddHeirloom
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.HeirloomsPanel, Symbols.AddHeirloom);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { if (MostAlike() >= AlikeTarget) Hooks.Emit(ThreeAlike); }
                catch (Exception e) { Log.Once("alike:hook", "three-alike hook failed: " + e.Message); }
            }
        }

        /// <summary>Furniture's trigger returns above zero only on the turn it pays out.</summary>
        [HarmonyPatch]
        static class Patch_Furniture
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return ExtraChecks.DeclaredOnly(Symbols.Furniture, Symbols.Trigger);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, float __result)
            {
                if (__result <= 0f) return;
                try { OnFurniturePaid(__instance); }
                catch (Exception e) { Log.Once("furniture:hook", "Furniture hook failed: " + e.Message); }
            }
        }
    }
}
