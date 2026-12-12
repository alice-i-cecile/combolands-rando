using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Buildings whose only payoff is a mechanic that may still be locked are kept out of the draft
    /// until it is held, as Red/Green paint are (DESIGN 13, rows 69, 82, 83). Read from each building's
    /// Activate: the Wizard's Tower only hands out a potion; Arsenal only gains removes; Grove, Kelp
    /// Field and Lantern only gain rerolls; Wheat Field gains a reroll and a remove, so it waits only
    /// while both are locked. Buildings that also score, earn gold or activate others are left alone
    /// (Herb Garden, Sparring Yard, Bank, Shaman).
    ///
    /// The Wizard's Tower overrides CanAddToDraftingPool without calling the base, so the patch targets
    /// each listed building's own override plus the base method (for buildings that do not override).
    /// </summary>
    internal static class BuildingGate
    {
        /// <summary>Building class → the mechanics its payoff uses; drafted once any one is held.</summary>
        /// <summary>Gated buildings never take a Starter role (row 81): early on they may not draft at all.</summary>
        internal static IEnumerable<string> GatedBuildings
        {
            get { return MechanicForBuilding.Keys; }
        }

        static readonly Dictionary<string, string[]> MechanicForBuilding = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            { "WizardsTower", new[] { "Potions" } },
            { "Arsenal", new[] { RerollLock.Removes } },
            { "Grove", new[] { RerollLock.Rerolls } },
            { "KelpField", new[] { RerollLock.Rerolls } },
            { "Lantern", new[] { RerollLock.Rerolls } },
            { "WheatField", new[] { RerollLock.Rerolls, RerollLock.Removes } },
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
                string[] mechanics;
                if (!MechanicForBuilding.TryGetValue(__instance.GetType().Name, out mechanics)) return;
                foreach (var mechanic in mechanics) if (Grants.MechanicGranted(mechanic)) return;
                __result = false;
            }
        }
    }
}
