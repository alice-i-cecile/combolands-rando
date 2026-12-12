using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Draft roles follow the tier shuffle's deal (DESIGN 13, row 67).
    ///
    /// _BuildingBehaviour.CanAddToDraftingPool switches on the building's BuildingData.DraftGroup:
    /// Starter buildings draft from the first milestone, Secondary from Dwelling, Default from Hamlet.
    /// When the deal gives a building a different role (Grants.TryDraftRole), a prefix answers with
    /// vanilla's own rule for that role instead. Overrides that call the base (Statue, Irrigation,
    /// Quay, Lamppost) keep their extra conditions; HousePlot, which hardcodes the Starter rule,
    /// is patched the same way. The patch is on the reader, not the DraftGroup getter, which is a
    /// trivial auto-property the JIT may inline.
    /// </summary>
    internal static class DraftRoles
    {
        static FieldInfo _dataField;
        static readonly Dictionary<string, MethodInfo> Rules = new Dictionary<string, MethodInfo>();

        static readonly Dictionary<string, string> RuleForRole = new Dictionary<string, string>
        {
            { "Starter", "StartingBuildingCanAddToDraftingPool" },
            { "Secondary", "SecondaryBuildingCanAddToDraftingPool" },
            { "Default", "GuildCanAddToDraftingPool" },
        };

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_CanAddToDraftingPool), "tier shuffle: draft roles follow the deal");
            GameApi.PatchGroup(harmony, typeof(Patch_HousePlot), "tier shuffle: draft roles follow the deal (House Plot)");
        }

        static MethodInfo Rule(Type behaviourBase, string role)
        {
            MethodInfo rule;
            if (Rules.TryGetValue(role, out rule)) return rule;
            string name;
            if (!RuleForRole.TryGetValue(role, out name)) return null;
            rule = AccessTools.Method(behaviourBase, name);
            Rules[role] = rule;
            if (rule == null) Log.Once("draftroles:rule:" + role, "draft roles: " + behaviourBase.Name + "." + name + " not found.");
            return rule;
        }

        [HarmonyPatch]
        static class Patch_CanAddToDraftingPool
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.BuildingBehaviourBase, Symbols.CanAddToDraftingPool);
            }

            [HarmonyPrefix]
            static bool Prefix(object __instance, ref bool __result)
            {
                return Apply(__instance, ref __result);
            }
        }

        [HarmonyPatch]
        static class Patch_HousePlot
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                // Only House Plot's own override; Require also returns the base, patched above.
                foreach (var method in GameApi.Require(Symbols.HousePlotBehaviour, Symbols.CanAddToDraftingPool))
                {
                    if (method.DeclaringType != null && method.DeclaringType.Name == Symbols.HousePlotBehaviour) yield return method;
                }
            }

            [HarmonyPrefix]
            static bool Prefix(object __instance, ref bool __result)
            {
                return Apply(__instance, ref __result);
            }
        }

        static bool Apply(object __instance, ref bool __result)
        {
            {
                if (!ApRuntime.Authoritative || ApState.Data.BuildingTierSeed == 0 || __instance == null) return true;
                try
                {
                    var behaviourBase = GameApi.FindType(Symbols.BuildingBehaviourBase);
                    if (behaviourBase == null) return true;
                    if (_dataField == null) _dataField = AccessTools.Field(behaviourBase, Symbols.BehaviourData);
                    var data = _dataField == null ? null : _dataField.GetValue(__instance);
                    int tag;
                    if (data == null || !GameApi.TryInt(GameApi.Member(data, Symbols.GameTagProperty), out tag)) return true;

                    string role;
                    if (!Grants.TryDraftRole(tag, out role)) return true;
                    var vanilla = Convert.ToString(GameApi.Member(data, Symbols.DraftGroup));
                    if (role == vanilla && __instance.GetType().Name != Symbols.HousePlotBehaviour) return true;

                    var rule = Rule(behaviourBase, role);
                    if (rule == null) return true;
                    __result = (bool)rule.Invoke(__instance, null);
                    return false;
                }
                catch (Exception e)
                {
                    Log.Once("draftroles:prefix", "draft roles: could not apply the dealt role; using vanilla's: " + e.Message);
                    return true;
                }
            }
        }
    }
}
