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
            GameApi.PatchGroup(harmony, typeof(Patch_CreateConsumableSlot), "slots: resize the panel for any new consumable slot");
            GameApi.PatchGroup(harmony, typeof(Patch_StartingRewinds), "rewinds: starting count");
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

        internal const string RewindItem = "Progressive Rewind";
        const int VanillaRewinds = 3;
        internal const int RewindUnlockCopies = 2;

        /// <summary>Rewinds a new run starts with: 1, plus one per Progressive Rewind (DESIGN 13, row 65).</summary>
        static int StartingRewinds()
        {
            var found = 0;
            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) if (received[i] == RewindItem) found++;
            return VanillaRewinds - RewindUnlockCopies + Math.Min(found, RewindUnlockCopies);
        }

        /// <summary>
        /// A new run gets vanilla's 3 rewinds in GameController.Start (a continued run keeps its saved
        /// count, and is left alone). The postfix trims them to the AP count.
        /// </summary>
        [HarmonyPatch]
        static class Patch_StartingRewinds
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.GameController, Symbols.UnityStart);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                if (!ApRuntime.Authoritative) return;
                try
                {
                    var orchestrator = GameApi.FindSingleton(Symbols.SceneOrchestrator);
                    if (GameApi.Member(orchestrator, Symbols.SavedGame) != null) return; // a continued run
                    var scorer = GameApi.FindSingleton(Symbols.ScoreController);
                    int rewinds;
                    if (!GameApi.TryInt(GameApi.Member(scorer, Symbols.Rewinds), out rewinds)) return;
                    var change = StartingRewinds() - rewinds;
                    if (change != 0) GameApi.InvokeByName(scorer, Symbols.ChangeRewinds, change);
                    Log.Info("run starts with " + StartingRewinds() + " rewind(s).");
                }
                catch (Exception e)
                {
                    Log.Once("rewinds:start", "could not set the starting rewinds: " + e.Message);
                }
            }
        }

        /// <summary>Apply a Slot item that arrived during a run: add the slot now, not next run.</summary>
        internal static void OnSlotItem(string item)
        {
            if (!ApRuntime.Authoritative) return;
            try
            {
                if (string.Equals(item, RewindItem, StringComparison.Ordinal))
                {
                    // Copies past the starting weeks go to the bank instead (Filler, row 169).
                    var copies = 0;
                    var received = ApState.Data.Received;
                    for (var i = 0; i < received.Count; i++) if (received[i] == RewindItem) copies++;
                    if (copies > RewindUnlockCopies) return;
                    // Mid-run: the extra rewind applies to this run too.
                    var scorer = GameApi.FindSingleton(Symbols.ScoreController);
                    if (scorer != null && GameApi.FindSingleton(Symbols.MilestoneManager) != null)
                    {
                        GameApi.InvokeByName(scorer, Symbols.ChangeRewinds, 1);
                    }
                }
                else if (string.Equals(item, Grants.SlotHeirloom, StringComparison.Ordinal))
                {
                    var panel = GameApi.FindSingleton(Symbols.HeirloomsPanel);
                    if (panel != null && GameApi.InvokeByName(panel, Symbols.AddHeirloomSlot)) PanelLayout.Refresh(Symbols.HeirloomsPanel);
                }
                else if (string.Equals(item, Grants.SlotConsumable, StringComparison.Ordinal))
                {
                    var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel) as Component;
                    if (panel != null) GameApi.InvokeByName(panel, Symbols.CreateConsumableSlot, true);
                }
            }
            catch (Exception e)
            {
                Log.Once("slots:live", "could not add a slot mid-run: " + e.Message);
            }
        }

        /// <summary>
        /// Every new consumable slot resizes the panel, whoever adds it: a Slot item, or the Artist's
        /// second and fourth votes, which call this directly (playtest 2026-12-18).
        /// </summary>
        [HarmonyPatch]
        static class Patch_CreateConsumableSlot
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPanel, Symbols.CreateConsumableSlot);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                if (ApRuntime.Authoritative) PanelLayout.Refresh(Symbols.ConsumablesPanel);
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
