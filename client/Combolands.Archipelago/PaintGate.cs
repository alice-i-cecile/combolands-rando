using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Paints come from the Progressive Paints chain (DESIGN 13, rows 53 and 149): copy 1 unlocks
    /// Basic Paints, copy 2 Advanced Paints (Rainbow and Ghost), and later copies bank Free Paint
    /// gifts. Advanced Paints are vanilla mechanics, so the mechanic gate covers them. Vanilla has no
    /// switch for the rest: they are building supplies in ConsumablesPool, which rebuilds its sets in
    /// RefreshPool before every roll, and a postfix strips them from those sets while Basic Paints is
    /// locked.
    ///
    /// GetPaintRoll is the exception: Painter's Stall and the Artist's votes ask for a paint
    /// explicitly and index the result, so an empty roll would crash. Those deliberate paint makers
    /// see every basic paint, even before Building Supplies (which vanilla always starts with).
    ///
    /// Paints whose payoff is a locked mechanic are stripped everywhere, explicit makers included
    /// (row 69): Red grants a remove, Green a reroll, and a locked payoff is refused, so the paint
    /// would do nothing. Vanilla already treats Blue (bans) this way. Both makers roll a single
    /// paint, and Gold and White are never gated, so the roll cannot come back empty.
    /// </summary>
    internal static class PaintGate
    {
        static bool _bypass;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_RefreshPool), "paint: strip basic paints while locked, and Red/Green until Removes/Rerolls");
            GameApi.PatchGroup(harmony, typeof(Patch_GetPaintRoll), "paint: explicit paint makers still work");
        }

        static bool Locked
        {
            get
            {
                return ApRuntime.Authoritative &&
                       !(Grants.MechanicGranted("BasicPaints") && Grants.MechanicGranted("BuildingSupplies"));
            }
        }

        /// <summary>True while an explicit paint maker is rolling; see Patch_GetPaintRoll.</summary>
        internal static bool MakingPaint
        {
            get { return _bypass; }
        }

        static bool IsBasicPaint(string name)
        {
            return name != null && name.StartsWith("Bs", StringComparison.Ordinal) && name.Contains("Paint") &&
                   name != "BsRainbowPaint" && name != "BsSpectralPaint";
        }

        /// <summary>Red pays out removes and Green rerolls (_BuildingBehaviour.Activate).</summary>
        static bool PayoffLocked(string name)
        {
            if (name == "BsRedPaint") return RerollLock.IsLocked(RerollLock.Removes);
            if (name == "BsGreenPaint") return RerollLock.IsLocked(RerollLock.Rerolls);
            return false;
        }

        static void Strip(object pool, string field, bool basicPaints)
        {
            var set = Traverse.Create(pool).Field(field).GetValue();
            if (set == null) return;

            var paints = new List<object>();
            foreach (var tag in (IEnumerable)set)
            {
                var name = GameApi.NameOf(tag);
                if ((basicPaints && IsBasicPaint(name)) || PayoffLocked(name)) paints.Add(tag);
            }
            var remove = set.GetType().GetMethod("Remove");
            if (remove == null) return;
            for (var i = 0; i < paints.Count; i++) remove.Invoke(set, new[] { paints[i] });
        }

        [HarmonyPatch]
        static class Patch_RefreshPool
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPool, Symbols.RefreshPool);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                if (!ApRuntime.Authoritative) return;
                var basicPaints = !_bypass && !Grants.MechanicGranted("BasicPaints");
                try
                {
                    Strip(__instance, "_buildingSupplyTags", basicPaints);
                    Strip(__instance, "_allConsumableTags", basicPaints);
                }
                catch (Exception e)
                {
                    Log.Once("paint:strip", "could not strip paints from the supply pool: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_GetPaintRoll
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPool, Symbols.GetPaintRoll);
            }

            // Restore the full set for this roll only, then strip again afterwards.
            [HarmonyPrefix]
            static void Prefix(object __instance)
            {
                if (!Locked) return;
                _bypass = true;
                GameApi.InvokeByName(__instance, Symbols.RefreshPool);
            }

            [HarmonyFinalizer]
            static void Finalizer(object __instance)
            {
                if (!_bypass) return;
                _bypass = false;
                GameApi.InvokeByName(__instance, Symbols.RefreshPool);
            }
        }
    }
}
