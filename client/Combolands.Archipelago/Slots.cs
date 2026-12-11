using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Heirloom and consumable slots start at 1 and grow with Slot items (DESIGN 13, row 26).
    ///
    /// Vanilla starts every run with 6 heirloom slots and 3 consumable slots, from a readonly
    /// <c>_startingSlotCount</c> on each panel, read in the panel's Start. A prefix sets it to
    /// 1 + the Slot items received before the panel builds. A continued run keeps its saved count,
    /// as vanilla does. Slot items that arrive mid-run add a slot immediately.
    ///
    /// The consumable panel is always present under AP (Consumables is always on), so the one
    /// starting consumable slot exists from the first run.
    /// </summary>
    internal static class Slots
    {
        const int BaseSlots = 1;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_HeirloomsStart), "slots: heirloom starting count");
            GameApi.PatchGroup(harmony, typeof(Patch_ConsumablesStart), "slots: consumable starting count");
        }

        static void SetStartingCount(object panel, int count)
        {
            if (!ApRuntime.Authoritative || panel == null) return;
            try
            {
                Traverse.Create(panel).Field(Symbols.StartingSlotCount).SetValue(count);
            }
            catch (Exception e)
            {
                Log.Once("slots:start:" + panel.GetType().Name, "could not set the starting slot count on " +
                                                               panel.GetType().Name + ": " + e.Message);
            }
        }

        /// <summary>Apply a Slot item that arrived during a run: add the slot now, not next run.</summary>
        internal static void OnSlotItem(string item)
        {
            if (!ApRuntime.Authoritative) return;
            try
            {
                if (string.Equals(item, Grants.SlotHeirloom, StringComparison.Ordinal))
                {
                    var panel = GameApi.FindSingleton(Symbols.HeirloomsPanel);
                    if (panel != null) GameApi.InvokeByName(panel, Symbols.AddHeirloomSlot);
                }
                else if (string.Equals(item, Grants.SlotConsumable, StringComparison.Ordinal))
                {
                    var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel) as Component;
                    if (panel != null)
                    {
                        GameApi.InvokeByName(panel, Symbols.CreateConsumableSlot, true);
                    }
                }
            }
            catch (Exception e)
            {
                Log.Once("slots:live", "could not add a slot mid-run: " + e.Message);
            }
        }

        [HarmonyPatch]
        static class Patch_HeirloomsStart
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.HeirloomsPanel, Symbols.UnityStart);
            }

            [HarmonyPrefix]
            static void Prefix(object __instance)
            {
                SetStartingCount(__instance, BaseSlots + Grants.HeirloomSlots);
            }
        }

        [HarmonyPatch]
        static class Patch_ConsumablesStart
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPanel, Symbols.UnityStart);
            }

            [HarmonyPrefix]
            static void Prefix(object __instance)
            {
                SetStartingCount(__instance, BaseSlots + Grants.ConsumableSlots);
            }
        }
    }
}
