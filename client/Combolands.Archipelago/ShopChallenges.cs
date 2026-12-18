using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Two challenges about what the player buys and holds (DESIGN 13, rows 129-130): win a run without
    /// buying anything from the shop, and hold one blueprint with 20 charges.
    ///
    /// Buying is paying gold for a card, a pack, a reroll, a remove or a ban. Refreshing and repairing the
    /// shop are not, and neither are the free cards inside a pack.
    /// </summary>
    internal static class ShopChallenges
    {
        const string NoShop = "Challenge.NoShop";
        const string BigStack = "Challenge.BigStack";
        const int ChargeTarget = 20;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_BuyCard), "shop card or pack bought -> no-shopping challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_BuyResource), "shop reroll/remove/ban bought -> no-shopping challenge");
            GameApi.PatchGroup(harmony, typeof(Patch_AddConsumable), "blueprint gained -> 20 charges challenge");
        }

        internal static void OnVictory()
        {
            if (string.IsNullOrEmpty(RunProgress.Now.FirstPurchase)) Hooks.Emit(NoShop);
        }

        static void OnBought(string what)
        {
            if (!string.IsNullOrEmpty(RunProgress.Now.FirstPurchase)) return;
            RunProgress.Now.FirstPurchase = string.IsNullOrEmpty(what) ? "something" : what;
            Log.Info("first shop purchase this run: " + RunProgress.Now.FirstPurchase + ".");
        }

        /// <summary>The most charges on one blueprint held now; blueprints of the same building stack.</summary>
        static int MostCharges()
        {
            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            var current = panel == null ? null : GameApi.FindMethod(panel.GetType(), Symbols.GetCurrentConsumables, 0);
            var held = GameApi.Invoke(current, panel) as IEnumerable;
            if (held == null) throw new MissingMemberException(Symbols.GetCurrentConsumables);

            var best = 0;
            foreach (var consumable in held)
            {
                var blueprint = GameApi.Member(consumable, Symbols.IsBlueprint);
                if (!(blueprint is bool) || !(bool)blueprint) continue;
                best = Math.Max(best, RunProgress.Int(consumable, Symbols.PlacementCount));
            }
            return best;
        }

        /// <summary>This run's progress for the Checks tab, or null for another challenge.</summary>
        internal static string Reading(string challenge)
        {
            switch (challenge)
            {
                case "NoShop":
                    var bought = RunProgress.Now.FirstPurchase;
                    return string.IsNullOrEmpty(bought) ? "still possible this run" : "not this run: bought " + bought;
                case "BigStack": return MostCharges() + " now";
                default: return null;
            }
        }

        static int Gold()
        {
            int money;
            return GameApi.TryGetMoney(out money) ? money : 0;
        }

        [HarmonyPatch]
        static class Patch_BuyCard
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopItem, Symbols.OnPointerClick);
            }

            /// <summary>The state is the price about to be paid, or 0 if this card was already bought.</summary>
            [HarmonyPrefix]
            static void Prefix(object __instance, out int __state)
            {
                __state = 0;
                var bought = GameApi.Member(__instance, Symbols.ShopItemAlreadyBought);
                if (!(bought is bool) || (bool)bought) return;
                // A free card (inside a pack) hides its price tag without setting it.
                var tag = GameApi.Member(__instance, Symbols.ShopItemPriceTag) as UnityEngine.Component;
                if (tag != null && tag.gameObject.activeSelf) GameApi.TryInt(GameApi.Member(tag, Symbols.Price), out __state);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, int __state)
            {
                if (__state <= 0) return;
                try
                {
                    var bought = GameApi.Member(__instance, Symbols.ShopItemAlreadyBought);
                    if (bought is bool && (bool)bought) OnBought(GameApi.Member(__instance, Symbols.ShopItemName) as string);
                }
                catch (Exception e) { Log.Once("bought:card", "shop purchase hook failed: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_BuyResource
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.SpecialConsumablesPurchaseButton, Symbols.Press);
            }

            [HarmonyPrefix]
            static void Prefix(out int __state)
            {
                __state = Gold();
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, int __state)
            {
                try
                {
                    if (Gold() >= __state) return; // locked, or not enough gold
                    var kind = GameApi.NameOf(GameApi.Member(__instance, Symbols.ShopButtonItemType));
                    OnBought(kind == "Dismiss" ? "a dismissal" : "a " + (kind ?? "resource").ToLowerInvariant());
                }
                catch (Exception e) { Log.Once("bought:resource", "shop purchase hook failed: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_AddConsumable
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ConsumablesPanel, Symbols.AddConsumable);
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { if (MostCharges() >= ChargeTarget) Hooks.Emit(BigStack); }
                catch (Exception e) { Log.Once("stack:hook", "blueprint stack hook failed: " + e.Message); }
            }
        }
    }
}
