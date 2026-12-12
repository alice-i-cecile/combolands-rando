using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Buildings whose payoff is a mechanic that may still be locked are kept out of the draft until it
    /// is held, as Red/Green paint are (DESIGN 13, rows 69 and 82). The Wizard's Tower hands out a
    /// random potion each activation, so it waits for Potions.
    ///
    /// The Wizard's Tower overrides CanAddToDraftingPool without calling the base, so the patch targets
    /// each listed building's own override plus the base method (for buildings that do not override).
    /// </summary>
    internal static class BuildingGate
    {
        static readonly Dictionary<string, string> MechanicForBuilding = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "WizardsTower", "Potions" },
        };

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_CanAddToDraftingPool), "buildings: payoff mechanic required to draft");
        }

        [HarmonyPatch]
        static class Patch_CanAddToDraftingPool
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var method in GameApi.Require(Symbols.BuildingBehaviourBase, Symbols.CanAddToDraftingPool)) yield return method;
                foreach (var building in MechanicForBuilding.Keys)
                {
                    foreach (var method in GameApi.Require(building, Symbols.CanAddToDraftingPool))
                    {
                        if (method.DeclaringType != null && method.DeclaringType.Name == building) yield return method;
                    }
                }
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, ref bool __result)
            {
                if (!__result || !ApRuntime.Authoritative || __instance == null) return;
                string mechanic;
                if (!MechanicForBuilding.TryGetValue(__instance.GetType().Name, out mechanic)) return;
                if (!Grants.MechanicGranted(mechanic)) __result = false;
            }
        }
    }
}
