using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Council requests only offer what can be done (playtest 2026-12-11).
    ///
    /// Vanilla's CouncilQuestController.GenerateQuests and GenerateInitialFavourQuests already drop
    /// DismissBuildings while Dismisses is locked. Under AP more mechanics are items, so a prefix hands
    /// both methods a copy of <c>_possibleQuests</c> without the request types whose mechanic is not
    /// held, and a finalizer puts the full list back (loading a saved quest looks types up in it). The
    /// map mirrors the world's QUEST_MECHANIC_ITEM, which already keeps each quest check behind its
    /// mechanic in logic. Five types need no extra mechanic, so a round of three always fills.
    /// </summary>
    internal static class QuestGate
    {
        static readonly Dictionary<string, string> MechanicForQuest = new Dictionary<string, string>
        {
            { "RerollTimes", RerollLock.Rerolls },
            { "RemoveBuildings", RerollLock.Removes },
            { "DismissBuildings", "Dismisses" },
            { "FinishEarly", "ChooseWhenToEndMilestone" },
            { "BuildBlueprints", "Blueprints" },
            { "UseBuildingSupplies", "BuildingSupplies" },
            { "UseSpells", "Potions" },
        };

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_GenerateQuests), "council requests: only possible ones");
        }

        static bool Possible(object questData)
        {
            var type = GameApi.Member(questData, Symbols.CouncilQuestTypeProperty);
            string mechanic;
            if (type == null || !MechanicForQuest.TryGetValue(type.ToString(), out mechanic)) return true;
            return Grants.MechanicGranted(mechanic);
        }

        [HarmonyPatch]
        static class Patch_GenerateQuests
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var method in GameApi.Require(Symbols.CouncilQuestController, Symbols.GenerateQuests)) yield return method;
                foreach (var method in GameApi.Require(Symbols.CouncilQuestController, Symbols.GenerateInitialFavourQuests)) yield return method;
            }

            [HarmonyPrefix]
            static void Prefix(object __instance, out object __state)
            {
                __state = null;
                if (!ApRuntime.Authoritative) return;
                try
                {
                    var field = Traverse.Create(__instance).Field(Symbols.PossibleQuests);
                    var all = field.GetValue() as IList;
                    if (all == null) return;

                    var possible = (IList)Activator.CreateInstance(all.GetType());
                    var dropped = new List<string>();
                    foreach (var quest in all)
                    {
                        if (Possible(quest)) possible.Add(quest);
                        else dropped.Add(Convert.ToString(GameApi.Member(quest, Symbols.CouncilQuestTypeProperty)));
                    }
                    if (dropped.Count == 0) return;

                    Log.Once("quests:" + string.Join(",", dropped.ToArray()),
                             "council requests: not offering " + string.Join(", ", dropped.ToArray()) + " (mechanic not unlocked).");
                    __state = all;
                    field.SetValue(possible);
                }
                catch (Exception e)
                {
                    Log.Once("quests:filter", "could not filter council requests; offering vanilla's: " + e.Message);
                }
            }

            [HarmonyFinalizer]
            static void Finalizer(object __instance, object __state)
            {
                if (__state == null) return;
                try
                {
                    Traverse.Create(__instance).Field(Symbols.PossibleQuests).SetValue(__state);
                }
                catch (Exception e)
                {
                    Log.Once("quests:restore", "could not restore the council request list: " + e.Message);
                }
            }
        }
    }
}
