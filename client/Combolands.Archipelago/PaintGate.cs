using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Paint is one unlock (DESIGN 13, row 42). Vanilla has no paint switch: paints are building
    /// supplies in ConsumablesPool, which rebuilds its sets in RefreshPool before every roll. A postfix
    /// strips paints from those sets while Paint is locked.
    ///
    /// GetPaintRoll is the exception: Painter's Stall and the Artist's votes ask for a paint
    /// explicitly and index the result, so an empty roll would crash. Those deliberate paint makers
    /// see the full set.
    /// </summary>
    internal static class PaintGate
    {
        static bool _bypass;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_RefreshPool), "paint: strip paints while locked");
            GameApi.PatchGroup(harmony, typeof(Patch_GetPaintRoll), "paint: explicit paint makers still work");
        }

        static bool Locked
        {
            get { return ApRuntime.Authoritative && !Grants.MechanicGranted("Paint"); }
        }

        static void Strip(object pool, string field)
        {
            var set = Traverse.Create(pool).Field(field).GetValue();
            if (set == null) return;

            var paints = new List<object>();
            foreach (var tag in (IEnumerable)set)
            {
                var name = GameApi.NameOf(tag);
                if (name != null && name.StartsWith("Bs", StringComparison.Ordinal) && name.Contains("Paint")) paints.Add(tag);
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
                if (_bypass || !Locked) return;
                try
                {
                    Strip(__instance, "_buildingSupplyTags");
                    Strip(__instance, "_allConsumableTags");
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
