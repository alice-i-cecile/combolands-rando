using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Rerolls and removes are locked until their items arrive (DESIGN 13, row 21), and so is the
    /// shop's Refresh button (row 25).
    ///
    /// The game has no mechanic for either, so the client enforces it:
    ///
    ///  - <b>Passive gains are dropped.</b> Every gain goes through ScoreController.ChangeRerolls /
    ///    ChangeRemoves; positive deltas are refused while locked, with a sound and a floating marker
    ///    so the player can see why (milestone rewards, building and heirloom effects).
    ///  - <b>Offers you pay for or choose are hidden.</b> The shop's buy buttons, the skip-a-building
    ///    button when its reward is a locked type, and skip-shop / quest rewards, which are swapped
    ///    for gold so a reward is never wasted on something the player cannot hold.
    ///
    /// Spending is untouched: with gains refused, the count simply stays at zero.
    /// </summary>
    internal static class RerollLock
    {
        internal const string Rerolls = "Rerolls";
        internal const string Removes = "Removes";
        internal const string ShopRefresh = "ShopRefresh";

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_ChangeRerolls), "lock: reroll gains");
            GameApi.PatchGroup(harmony, typeof(Patch_ChangeRemoves), "lock: remove gains");
            GameApi.PatchGroup(harmony, typeof(Patch_QuestReward), "lock: quest and skip-shop rewards");
            GameApi.PatchGroup(harmony, typeof(Patch_SkipBuildingPanel), "lock: skip-a-building reward");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopButtons), "lock: shop reroll/remove buttons");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopButtonPress), "lock: shop reroll/remove purchase");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopRefreshPress), "lock: shop refresh");
            GameApi.PatchGroup(harmony, typeof(Patch_MapButtons), "lock: map reroll/remove buttons");
        }

        internal static bool IsLocked(string kind)
        {
            return ApRuntime.Authoritative && !Grants.MechanicGranted(kind);
        }

        /// <summary>Map a game enum name (GameItemType, NumberObjectType, reward type) to a lock.</summary>
        static string KindOf(string gameName)
        {
            if (string.IsNullOrEmpty(gameName)) return null;
            if (gameName.IndexOf("Reroll", StringComparison.Ordinal) >= 0) return Rerolls;
            if (gameName.IndexOf("Remove", StringComparison.Ordinal) >= 0) return Removes;
            return null;
        }

        static bool IsLockedName(string gameName)
        {
            var kind = KindOf(gameName);
            return kind != null && IsLocked(kind);
        }

        static bool RefuseGain(string kind, object[] args)
        {
            if (!IsLocked(kind) || args == null || args.Length == 0) return false;

            int delta;
            if (!GameApi.TryInt(args[0], out delta) || delta <= 0) return false;

            var source = args.Length > 1 ? args[1] as Component : null;
            Ui.LockedGain((kind == Rerolls ? "Reroll" : "Remove") + " locked", source);
            GameApi.PlaySound(Symbols.LockedGainSound);
            Log.Once("lock:" + kind, kind + " are locked until their item arrives; gains are dropped.");
            return true;
        }

        [HarmonyPatch]
        static class Patch_ChangeRerolls
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ScoreController, Symbols.ChangeRerolls);
            }

            [HarmonyPrefix]
            static bool Prefix(object[] __args)
            {
                try
                {
                    return !RefuseGain(Rerolls, __args);
                }
                catch (Exception e)
                {
                    Log.Once("lock:rerolls:error", "reroll lock failed: " + e.Message);
                    return true;
                }
            }
        }

        [HarmonyPatch]
        static class Patch_ChangeRemoves
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ScoreController, Symbols.ChangeRemoves);
            }

            [HarmonyPrefix]
            static bool Prefix(object[] __args)
            {
                try
                {
                    return !RefuseGain(Removes, __args);
                }
                catch (Exception e)
                {
                    Log.Once("lock:removes:error", "remove lock failed: " + e.Message);
                    return true;
                }
            }
        }

        /// <summary>
        /// Quest rewards and skip-shop rewards are both QuestRewards, chosen in the constructor.
        /// A locked reroll/remove reward becomes the gold reward of the same tier: 5 for a quest
        /// (the game's SmallGold quest amount), 3 for a skip-shop reward (its SmallGold amount).
        /// The copy constructor is left alone; it copies an already-swapped reward.
        /// </summary>
        [HarmonyPatch]
        static class Patch_QuestReward
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                var type = GameApi.FindType(Symbols.QuestReward);
                if (type == null) throw new MissingMemberException("Combolands type 'QuestReward' not found.");

                var found = new List<MethodBase>();
                foreach (var ctor in type.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    var parameters = ctor.GetParameters();
                    if (parameters.Length == 1 && parameters[0].ParameterType == type) continue;
                    found.Add(ctor);
                }
                if (found.Count == 0) throw new MissingMemberException("QuestReward has no constructors to patch.");
                return found;
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args)
            {
                try
                {
                    var reward = Traverse.Create(__instance);
                    var type = reward.Field(Symbols.RewardType);
                    var typeName = GameApi.NameOf(type.GetValue());

                    // A pack reward with no unlocked pack to give is swapped too, rather than drawing a
                    // vanilla pack through the empty-bag safety net.
                    var lockedPack = typeName != null && typeName.EndsWith("Pack", StringComparison.Ordinal) &&
                                     ApRuntime.Authoritative && !ShopGate.AnyShopPackAvailable();
                    if (!lockedPack && !IsLockedName(typeName)) return;
                    if (lockedPack) reward.Field("RewardPackData").SetValue(null);

                    var gold = Enum.Parse(type.GetValueType(), Symbols.SmallGoldReward);
                    type.SetValue(gold);
                    reward.Field(Symbols.RewardAmount).SetValue(__args != null && __args.Length == 1 ? 3 : 5);
                }
                catch (Exception e)
                {
                    Log.Once("lock:reward", "could not swap a locked reroll/remove reward for gold: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_SkipBuildingPanel
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.SkipBuildingPanel, Symbols.ShouldShow);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, ref bool __result)
            {
                if (!__result) return;
                try
                {
                    var rewardType = Traverse.Create(__instance).Field(Symbols.SkipObjectType).GetValue();
                    if (IsLockedName(GameApi.NameOf(rewardType))) __result = false;
                }
                catch (Exception e)
                {
                    Log.Once("lock:skippanel", "could not read the skip-a-building reward type: " + e.Message);
                }
            }
        }

        /// <summary>Hide the reroll/remove buy buttons after the shop is populated, as vanilla does for Dismisses.</summary>
        [HarmonyPatch]
        static class Patch_ShopButtons
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.Populate);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try
                {
                    var panel = __instance as Component;
                    var buttonType = GameApi.FindType(Symbols.SpecialConsumablesPurchaseButton);
                    if (panel == null || buttonType == null) return;

                    // The Refresh button is an unlock too (DESIGN 13, row 25). Vanilla only greys it
                    // out when unaffordable; locked, it is hidden.
                    var refresh = Traverse.Create(panel).Field(Symbols.ShopRefreshButton).GetValue() as Component;
                    if (refresh != null) refresh.gameObject.SetActive(!IsLocked(ShopRefresh));

                    foreach (var button in panel.GetComponentsInChildren(buttonType, true))
                    {
                        var itemType = Traverse.Create(button).Field(Symbols.ShopButtonItemType).GetValue();
                        var kind = KindOf(GameApi.NameOf(itemType));
                        if (kind == null) continue;
                        button.gameObject.SetActive(!IsLocked(kind));
                    }
                }
                catch (Exception e)
                {
                    Log.Once("lock:shopbuttons", "could not hide the locked shop buttons: " + e.Message);
                }
            }
        }

        /// <summary>
        /// The map screen's reroll and remove buttons hide while locked, as vanilla does for Dismisses
        /// (ConsumablesPanel.RefreshSpecialConsumablesUI).
        /// </summary>
        [HarmonyPatch]
        static class Patch_MapButtons
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPanel, Symbols.RefreshSpecialConsumablesUI);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                if (!ApRuntime.Authoritative) return;
                try
                {
                    var panel = Traverse.Create(__instance);
                    var rerolls = panel.Field(Symbols.RerollsButton).GetValue() as Component;
                    var removes = panel.Field(Symbols.RemovesButton).GetValue() as Component;
                    if (rerolls != null) rerolls.gameObject.SetActive(!IsLocked(Rerolls));
                    if (removes != null) removes.gameObject.SetActive(!IsLocked(Removes));

                    // The divider separates consumable slots from these buttons; with none of them
                    // showing it is a line over nothing, so it hides too.
                    var dismisses = panel.Field(Symbols.DismissesButton).GetValue() as Component;
                    var divider = panel.Field(Symbols.ConsumablesDivider).GetValue() as GameObject;
                    if (divider != null)
                    {
                        var anyShown = (rerolls != null && rerolls.gameObject.activeSelf) ||
                                       (removes != null && removes.gameObject.activeSelf) ||
                                       (dismisses != null && dismisses.gameObject.activeSelf);
                        divider.SetActive(anyShown);
                    }
                }
                catch (Exception e)
                {
                    Log.Once("lock:mapbuttons", "could not hide the map reroll/remove buttons: " + e.Message);
                }
            }
        }

        /// <summary>
        /// An unlock arriving mid-run shows its button straight away. Vanilla only re-lays the panel out
        /// in Start and when a consumable slot is added, so without RebuildLayout the frame keeps its old
        /// size and the new button hangs off it (Bans, playtest 2026-12-11).
        /// </summary>
        internal static void OnItem(string item)
        {
            var mechanic = Filler.MechanicFor(item);
            if (mechanic != Rerolls && mechanic != Removes && mechanic != "Dismisses") return;
            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            GameApi.InvokeByName(panel, Symbols.RefreshSpecialConsumablesUI, true, true, true);
            GameApi.InvokeByName(panel, Symbols.ConsumablesRebuildLayout);
        }

        /// <summary>Belt and braces: a locked Refresh never takes gold, even if the button is still visible.</summary>
        [HarmonyPatch]
        static class Patch_ShopRefreshPress
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.PressRefreshButton);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                return !IsLocked(ShopRefresh);
            }
        }

        /// <summary>Belt and braces: a locked buy button never takes gold, even if it is still visible.</summary>
        [HarmonyPatch]
        static class Patch_ShopButtonPress
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.SpecialConsumablesPurchaseButton, Symbols.Press);
            }

            [HarmonyPrefix]
            static bool Prefix(object __instance)
            {
                try
                {
                    var itemType = Traverse.Create(__instance).Field(Symbols.ShopButtonItemType).GetValue();
                    return !IsLockedName(GameApi.NameOf(itemType));
                }
                catch (Exception)
                {
                    return true;
                }
            }
        }
    }
}
