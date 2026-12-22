using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Shop caches (DESIGN 8 and 13, rows 110 and 152): the seed's one-shot locations, bought with
    /// in-game gold as an ordinary shop card.
    ///
    /// When the shop is stocked there is a chance that a cache takes one of its card slots. The game has
    /// no card type for it and ShopSingle.Init needs real game data, so the last card it dealt is
    /// restyled: our name, text, icon and price, and our own purchase action in place of the card's.
    /// The card keeps the game's price tag, hover panel, click handling and affordability check. An
    /// unbought cache is not consumed: its location stays unchecked and can be offered again.
    /// </summary>
    internal static class ShopCacheCard
    {
        const int Price = 25;

        /// <summary>Chance that a stocked shop holds a cache at all.</summary>
        const float OfferChance = 0.6f;

        const string Title = "Archipelago Cache";
        const string Text = "Something from the multiworld, for you or for another player.";

        static Component _forSale;
        static string _forSaleLocation;

        static bool _revealed;

        /// <summary>This cache's card is in the shop the player is in.</summary>
        internal static bool ForSale(string location)
        {
            return _forSaleLocation == location && Seen();
        }

        /// <summary>The player is inside with the card. The shop is stocked while they are still outside, free to skip it.</summary>
        static bool Seen()
        {
            if (_forSale == null) return false;
            var state = GameApi.Member(GameApi.FindSingleton(Symbols.InteractionController), Symbols.CurrentInteractionState);
            if (state == null || state.GetType().Name != Symbols.Shopping) return false;
            var exterior = GameApi.Member(GameApi.FindSingleton(Symbols.ShopPanel), Symbols.ShopExterior);
            var outside = GameApi.Member(exterior, Symbols.ShopExteriorIsShown);
            return outside is bool && !(bool)outside;
        }

        /// <summary>Called every frame: log the cache's item as a hint once the player has seen the card (row 139).</summary>
        internal static void Update()
        {
            if (_revealed || _forSale == null || !Seen()) return;
            _revealed = true;
            Previews.Reveal(_forSaleLocation);
        }

        /// <summary>The cards dealt by the Populate call in progress, or null outside one.</summary>
        static List<Component> _dealt;

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_Populate), "shop populate -> cache card");
            GameApi.PatchGroup(harmony, typeof(Patch_CreateShopSingle), "shop card dealt -> cache card");
        }

        static string PickUnclaimed()
        {
            var unclaimed = new List<string>();
            for (var i = 1; i <= Ids.ShopCacheCount; i++)
            {
                var location = Ids.ShopCache(i);
                if (ApState.InSeed(location) && !ApState.IsDone(location)) unclaimed.Add(location);
            }
            return unclaimed.Count == 0 ? null : unclaimed[UnityEngine.Random.Range(0, unclaimed.Count)];
        }

        static void Offer(List<Component> cards)
        {
            if (!ApRuntime.Authoritative || cards.Count == 0) return;
            var location = PickUnclaimed();
            if (location == null || UnityEngine.Random.value > OfferChance) return;

            var card = cards[cards.Count - 1];
            if (card == null) return;
            Restyle(card, location);
            _forSale = card;
            _forSaleLocation = location;
            _revealed = false;
            Log.Info("shop cache on offer: " + location + " for " + Price + " gold, in place of 1 of " + cards.Count + " card(s).");
        }

        static void Restyle(Component card, string location)
        {
            var itemType = GameApi.FindType(Symbols.ShopItem);
            var item = itemType == null ? null : card.GetComponent(itemType);
            var fields = Traverse.Create(item);
            if (item == null || !fields.Field(Symbols.ShopItemOnBuy).FieldExists())
            {
                throw new MissingMemberException("the shop card's item could not be read.");
            }

            // The card names the item it unlocks (row 138), if the server has told us.
            var preview = Previews.At(location);
            var shownTitle = preview == null ? Title : preview.Item;

            // What the hover panel shows, with nothing left over from the card underneath.
            fields.Field(Symbols.ShopItemName).SetValue(shownTitle);
            fields.Field(Symbols.ShopItemDesc).SetValue(preview == null ? Text : Title + ", " + preview.For + ".");
            foreach (var name in new[] { Symbols.ShopItemType, Symbols.ShopItemCategory, Symbols.ShopItemRarity, Symbols.ShopItemTag })
            {
                var field = fields.Field(name);
                field.SetValue(Enum.ToObject(field.GetValueType(), 0));
            }
            foreach (var name in new[] { Symbols.ShopItemCategories, Symbols.ShopItemRarities, Symbols.ShopItemExtraInfo, Symbols.ShopItemTiles })
            {
                var field = fields.Field(name);
                field.SetValue(Activator.CreateInstance(field.GetValueType()));
            }
            fields.Field(Symbols.ShopItemRandomTargets).SetValue(null);
            fields.Field(Symbols.ShopItemCantActivate).SetValue(false);

            // The game takes the gold, then runs this. A cache needs no free slot.
            fields.Field(Symbols.ShopItemCanBuy).SetValue((Func<bool>)(() => ApRuntime.Authoritative));
            fields.Field(Symbols.ShopItemOnBuy).SetValue((Action)(() => Buy(card, location)));

            var priceTag = fields.Field(Symbols.ShopItemPriceTag).GetValue() as Component;
            if (priceTag == null) throw new MissingMemberException("the shop card has no price tag.");
            priceTag.gameObject.SetActive(true);
            // Discountable, like any other card (the Merchant's fourth vote).
            if (!GameApi.InvokeByName(priceTag, Symbols.SetPrice, Price, true)) throw new MissingMemberException("PriceTag.SetPrice");

            var face = Traverse.Create(card);
            // No data, so the shop does not count this as the card it replaced (GetTagsCurrentlyForSale).
            face.Field(Symbols.ShopSingleData).SetValue(null);
            var title = face.Field(Symbols.ShopSingleName).GetValue() as TextMeshProUGUI;
            if (title != null)
            {
                // Other games' item names can be long; shrink them rather than spill off the card.
                title.fontSizeMax = title.fontSize;
                title.fontSizeMin = title.fontSize * 0.5f;
                title.enableAutoSizing = true;
                // The hover panel has the full name.
                title.text = shownTitle.StartsWith("Progressive ", StringComparison.Ordinal) ? shownTitle.Substring("Progressive ".Length) : shownTitle;
            }
            var icon = face.Field(Symbols.ShopSingleIcon).GetValue() as Image;
            if (icon != null)
            {
                icon.sprite = Theme.ArchipelagoIcon;
                icon.preserveAspect = true;
            }
            var count = face.Field(Symbols.ShopSinglePlacementCount).GetValue();
            var countParent = count == null ? null : Traverse.Create(count).Field(Symbols.PlacementCountParent).GetValue() as GameObject;
            if (countParent != null) countParent.SetActive(false);
        }

        static void Buy(Component card, string location)
        {
            try
            {
                Log.Info("shop cache bought: " + location + ".");
                Hooks.Emit(location);
            }
            finally
            {
                if (card != null) UnityEngine.Object.Destroy(card.gameObject);
            }
        }

        // Every patch class needs [HarmonyPatch]: without it CreateClassProcessor patches nothing and
        // PatchGroup still logs "patched" (the first version of these hooks never ran).
        [HarmonyPatch]
        static class Patch_Populate
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.Populate);
            }

            [HarmonyPrefix]
            static void Prefix()
            {
                _dealt = new List<Component>();
            }

            [HarmonyPostfix]
            static void Postfix()
            {
                try { Offer(_dealt); }
                catch (Exception e) { Log.Error("could not put a cache in the shop: " + e); }
            }

            [HarmonyFinalizer]
            static void Finalizer()
            {
                _dealt = null;
            }
        }

        /// <summary>
        /// Populate destroys the old cards at the end of the frame, so the panel still holds them when it
        /// returns; only the cards dealt during this call are candidates.
        /// </summary>
        [HarmonyPatch]
        static class Patch_CreateShopSingle
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ShopPanel, Symbols.CreateShopSingle);
            }

            [HarmonyPostfix]
            static void Postfix(object __result)
            {
                var card = __result as Component;
                if (_dealt != null && card != null) _dealt.Add(card);
            }
        }
    }
}
