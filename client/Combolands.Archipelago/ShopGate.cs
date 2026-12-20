using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Packs and shop size (DESIGN 13, rows 28-29).
    ///
    /// <b>Packs.</b> Every pack bag (shop, skip-shop, quest reward) is filled through
    /// PackManager.AddPack. A prefix refuses a pack whose contents are locked: its mechanic for every
    /// kind (vanilla only checks this in the shop and skip-shop bags, not quest rewards), plus the
    /// blueprint pack's rarity tier and the heirloom and councillor packs' size from the progressive pack items.
    ///
    /// <b>Shop size.</b> Each visit shows vanilla's ShopConfig count minus the shop-slot items not yet
    /// found: at least one single card, and packs down to zero. A prefix on ShopPanel.Populate hands
    /// the game a reduced copy of that visit's config; the table itself is never touched. If no pack
    /// can roll at all, the visit has no pack slots rather than crashing on an empty bag.
    /// </summary>
    internal static class ShopGate
    {
        /// <summary>Shop-slot items of each kind shipped per seed (worlds/combolands/data.py).</summary>
        const int ShopSlotItemsPerKind = 2;

        static readonly string[] BlueprintRarities = { "Common", "Uncommon", "Rare", "Masterwork" };

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_AddPack), "packs: gate by mechanic and blueprint tier");
            GameApi.PatchGroup(harmony, typeof(Patch_ShopSize), "shop: slots from ShopSlot items");
            GameApi.PatchGroup(harmony, typeof(Patch_EmptyPackBag), "packs: never crash on an empty bag");
            GameApi.PatchGroup(harmony, typeof(Patch_FirstShop), "packs: first-shop heirloom gift is gated too");
        }

        static string MechanicFor(string contentsType)
        {
            switch (contentsType)
            {
                case "Blueprint": return "Blueprints";
                case "Heirloom": return "Heirlooms";
                case "CouncilVote": return "Council";
                case "Potion": return "Potions";
                case "BuildingUpgrade": return "BuildingSupplies";
                default: return null;
            }
        }

        /// <summary>Whether a pack configuration may roll under the current unlocks.</summary>
        internal static bool PackAllowed(object packConfig)
        {
            if (!ApRuntime.Authoritative || packConfig == null) return true;

            var config = Traverse.Create(packConfig);
            var contents = GameApi.NameOf(config.Field(Symbols.PackContentsType).GetValue());
            var mechanic = MechanicFor(contents);
            if (mechanic != null && !Grants.MechanicGranted(mechanic)) return false;

            if (contents == "CouncilVote")
            {
                var packType = GameApi.NameOf(config.Field(Symbols.PackType).GetValue());
                var needed = packType == "SmallFavourPack" ? 1 : packType == "LargeFavourPack" ? 2 : 0;
                if (needed > Grants.CouncillorPackTier) return false;
            }

            if (contents == "Heirloom")
            {
                var packType = GameApi.NameOf(config.Field(Symbols.PackType).GetValue());
                var needed = packType == "SmallHeirloomPack" ? 1 : packType == "LargeHeirloomPack" ? 2 : 0;
                if (needed > Grants.HeirloomPackTier) return false;
            }

            if (contents == "Blueprint")
            {
                var rarities = config.Field(Symbols.PackSpecificRarities).GetValue() as Array;
                if (rarities != null && rarities.Length == 1)
                {
                    var tier = Array.IndexOf(BlueprintRarities, GameApi.NameOf(rarities.GetValue(0))) + 1;
                    if (tier > 0 && tier > Grants.BlueprintPackTier) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Whether any shop pack can roll: mirrors PackManager.GetRandomShopPack's bag under our gates.
        /// </summary>
        internal static bool AnyShopPackAvailable()
        {
            return (Grants.MechanicGranted("Blueprints") && Grants.BlueprintPackTier > 0) ||
                   (Grants.MechanicGranted("Heirlooms") && Grants.HeirloomPackTier > 0) ||
                   (Grants.MechanicGranted("Council") && Grants.CouncillorPackTier > 0) ||
                   Grants.MechanicGranted("Potions") ||
                   Grants.MechanicGranted("BuildingSupplies");
        }

        /// <summary>Set while a draw is retried with the gates off; see Patch_EmptyPackBag.</summary>
        static bool _bypass;

        [HarmonyPatch]
        static class Patch_AddPack
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.PackManager, Symbols.AddPack);
            }

            [HarmonyPrefix]
            static bool Prefix(object[] __args)
            {
                try
                {
                    return _bypass || __args == null || __args.Length < 2 || PackAllowed(__args[1]);
                }
                catch (Exception e)
                {
                    Log.Once("packs:gate", "pack gate failed, allowing the pack: " + e.Message);
                    return true;
                }
            }
        }

        /// <summary>
        /// Every PackManager draw builds a bag and calls Choose(), which throws on an empty bag. Our
        /// gates can empty a bag in rare unlock combinations (a quest's big pack with only Council and
        /// three councillors, say). Rather than crash the shop or the quest, retry that one draw with
        /// the gates off: a vanilla pack is a far smaller wrong than a broken screen.
        /// </summary>
        [HarmonyPatch]
        static class Patch_EmptyPackBag
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                var found = new List<MethodBase>();
                foreach (var name in new[]
                         {
                             Symbols.GetRandomShopPack, Symbols.GetRandomShopSkipPack, Symbols.GetRandomQuestRewardPackSmall,
                             Symbols.GetRandomQuestRewardPackMed, Symbols.GetRandomQuestRewardPackBig
                         })
                {
                    found.AddRange(GameApi.Require(Symbols.PackManager, name));
                }
                return found;
            }

            [HarmonyFinalizer]
            static Exception Finalizer(Exception __exception, MethodBase __originalMethod, object __instance, ref object __result)
            {
                if (__exception == null || _bypass) return __exception;
                try
                {
                    _bypass = true;
                    __result = __originalMethod.Invoke(__instance, null);
                    Log.Once("packs:empty:" + __originalMethod.Name, __originalMethod.Name +
                             " had no unlocked pack to roll; drew a vanilla pack instead.");
                    return null;
                }
                catch (Exception retry)
                {
                    Log.Once("packs:retry:" + __originalMethod.Name, "retrying " + __originalMethod.Name + " failed: " + retry.Message);
                    return __exception;
                }
                finally
                {
                    _bypass = false;
                }
            }
        }

        static float _emptyNoticeUntil;

        [HarmonyPatch]
        static class Patch_ShopSize
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.Populate);
            }

            // Shrink the real config for the duration of the call, then restore it: replacing the
            // argument through __args did not reach the original method (2026-12-11 rehearsal: the
            // log said "showing 1 + 0" and the shop still rolled vanilla's packs). The config is the
            // shared ShopConfigLookup entry, so it must never stay modified.
            [HarmonyPrefix]
            static void Prefix(object[] __args, out int[] __state)
            {
                __state = null;
                if (!ApRuntime.Authoritative || __args == null || __args.Length == 0 || __args[0] == null) return;
                try
                {
                    var config = Traverse.Create(__args[0]);
                    var individuals = (int)config.Field(Symbols.ShopNumIndividuals).GetValue();
                    var packs = (int)config.Field(Symbols.ShopNumPacks).GetValue();
                    var visits = config.Field(Symbols.ShopVisitsReq).GetValue();

                    var shownIndividuals = Math.Max(1, individuals - (ShopSlotItemsPerKind - Math.Min(Grants.ShopIndividualSlots, ShopSlotItemsPerKind)));
                    // No card type held: no single cards at all, rather than a fallback type (row 72).
                    // GetRandomShopCard throws on an empty bag, and Populate only calls it per card.
                    if (!Grants.AnyShopCardMechanic())
                    {
                        shownIndividuals = 0;
                        // Populate runs more than once per visit; say it once. The Items tab names the
                        // unlocks that stock the shop.
                        if (UnityEngine.Time.unscaledTime > _emptyNoticeUntil)
                        {
                            Ui.Notice("The shop has nothing to sell yet", Theme.InkMuted);
                            _emptyNoticeUntil = UnityEngine.Time.unscaledTime + 10f;
                        }
                    }
                    var shownPacks = Math.Max(0, packs - (ShopSlotItemsPerKind - Math.Min(Grants.ShopPackSlots, ShopSlotItemsPerKind)));
                    if (!AnyShopPackAvailable()) shownPacks = 0;

                    Log.InfoOnce("shop:config:" + visits + ":" + individuals + ":" + packs + ":" + shownIndividuals + ":" + shownPacks,
                             "shop config (visits >= " + visits + "): vanilla " + individuals + " cards + " + packs +
                             " packs; showing " + shownIndividuals + " + " + shownPacks + ".");

                    __state = new[] { individuals, packs };
                    config.Field(Symbols.ShopNumIndividuals).SetValue(shownIndividuals);
                    config.Field(Symbols.ShopNumPacks).SetValue(shownPacks);
                }
                catch (Exception e)
                {
                    Log.Once("shop:size", "could not resize the shop; showing vanilla's: " + e.Message);
                }
            }

            [HarmonyFinalizer]
            static void Finalizer(object[] __args, int[] __state)
            {
                if (__state == null) return;
                try
                {
                    var config = Traverse.Create(__args[0]);
                    config.Field(Symbols.ShopNumIndividuals).SetValue(__state[0]);
                    config.Field(Symbols.ShopNumPacks).SetValue(__state[1]);
                }
                catch (Exception e)
                {
                    Log.Once("shop:restore", "could not restore the shop config: " + e.Message);
                }
            }
        }

        /// <summary>
        /// Vanilla's first shop always gifts a Small Heirloom Pack, outside every pack bag. Under AP it
        /// only appears once Small heirloom packs are unlocked.
        /// </summary>
        [HarmonyPatch]
        static class Patch_FirstShop
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.FirstShop);
            }

            [HarmonyPrefix]
            static bool Prefix()
            {
                if (!ApRuntime.Authoritative) return true;
                return Grants.MechanicGranted("Heirlooms") && Grants.HeirloomPackTier >= 1;
            }
        }
    }
}
