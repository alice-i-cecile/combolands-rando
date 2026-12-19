using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Finishing each type of council request for the first time is a check (<c>Quest.&lt;Type&gt;</c>). A badge
    /// on the corner of each request on offer says whether that check is still to be had: the Archipelago
    /// icon in colour if so, faded once it is done, and none if this seed has no such check. It does not
    /// name the item (DESIGN 13, row 140).
    /// </summary>
    internal static class QuestBadge
    {
        const string BadgeName = "ArchipelagoBadge";
        const float FallbackSize = 16f;
        static readonly Color Done = new Color(0.4f, 0.4f, 0.4f, 0.6f);

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_Init), "council request card -> request type badge");
        }

        static void Mark(Component card, object quest)
        {
            var type = GameApi.NameOf(GameApi.Member(quest, Symbols.QuestType));
            if (card == null || string.IsNullOrEmpty(type)) return;
            var location = Ids.Quest(type);
            if (!ApState.InSeed(location)) return;

            var badge = new GameObject(BadgeName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            badge.layer = card.gameObject.layer;
            badge.GetComponent<LayoutElement>().ignoreLayout = true;

            var image = badge.GetComponent<Image>();
            image.sprite = Theme.ArchipelagoIcon;
            image.preserveAspect = true;
            image.raycastTarget = false; // the card underneath takes the click
            image.color = ApState.IsDone(location) ? Done : Color.white;

            // On the top right corner, as big as the councillor's own icon.
            var icon = Traverse.Create(card).Field(Symbols.RequestCardIcon).GetValue() as Image;
            var size = icon == null ? 0f : Mathf.Min(icon.rectTransform.rect.width, icon.rectTransform.rect.height);
            if (size <= 0f) size = FallbackSize;
            var rect = (RectTransform)badge.transform;
            rect.SetParent(card.transform, false);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            rect.SetAsLastSibling();
        }

        [HarmonyPatch]
        static class Patch_Init
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilQuestOptionButton, Symbols.RequestCardInit);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args)
            {
                if (!ApRuntime.Authoritative || __args == null || __args.Length == 0) return;
                try { Mark(__instance as Component, __args[0]); }
                catch (Exception e) { Log.Once("quest:badge", "could not badge a council request: " + e.Message); }
            }
        }
    }
}
