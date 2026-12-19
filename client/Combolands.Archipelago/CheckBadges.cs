using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace Combolands.Archipelago
{
    /// <summary>
    /// A small Archipelago icon where the game offers a choice that leads to a check: in colour while the
    /// check is still to be had, faded once it is done, and none if this seed has no such check. It never
    /// names the item (DESIGN 13, rows 140 and 141).
    ///
    ///  - a council request: its type (lower right) and maxing out its councillor (on their icon);
    ///  - a portrait in the council room: maxing out that councillor;
    ///  - a guild banner at the start of a run: winning with that guild.
    /// </summary>
    internal static class CheckBadges
    {
        const string BadgeName = "ArchipelagoBadge";
        const float FallbackSize = 16f;
        static readonly Color Done = new Color(0.6f, 0.6f, 0.6f, 0.7f);

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_Request), "council request card -> check badges");
            GameApi.PatchGroup(harmony, typeof(Patch_Portrait), "council room portrait -> check badge");
            GameApi.PatchGroup(harmony, typeof(Patch_Banner), "guild banner -> check badge");
        }

        static float SizeOf(RectTransform rect)
        {
            var size = rect == null ? 0f : Mathf.Min(rect.rect.width, rect.rect.height);
            return size > 0f ? size : FallbackSize;
        }

        /// <summary>Put, update or hide the badge at a point of <paramref name="parent"/>.</summary>
        static void Show(Transform parent, string location, Vector2 at, float size)
        {
            if (parent == null) return;
            var existing = parent.Find(BadgeName);
            if (location == null || !ApState.InSeed(location))
            {
                if (existing != null) existing.gameObject.SetActive(false);
                return;
            }

            GameObject badge;
            if (existing != null) badge = existing.gameObject;
            else
            {
                badge = new GameObject(BadgeName, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                badge.layer = parent.gameObject.layer;
                badge.GetComponent<LayoutElement>().ignoreLayout = true;
                badge.transform.SetParent(parent, false);
            }
            badge.SetActive(true);

            var image = badge.GetComponent<Image>();
            image.sprite = Theme.ArchipelagoIcon;
            image.preserveAspect = true;
            image.raycastTarget = false; // whatever is underneath takes the click
            image.color = ApState.IsDone(location) ? Done : Color.white;

            var rect = (RectTransform)badge.transform;
            rect.anchorMin = rect.anchorMax = at;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(size, size);
            rect.SetAsLastSibling();
        }

        static string MaxOut(object councillor)
        {
            var name = GameApi.NameOf(councillor);
            return string.IsNullOrEmpty(name) || name == "None" ? null : "Council." + name;
        }

        [HarmonyPatch]
        static class Patch_Request
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilQuestOptionButton, Symbols.RequestCardInit);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args)
            {
                var card = __instance as Component;
                if (!ApRuntime.Authoritative || card == null || __args == null || __args.Length < 2) return;
                try
                {
                    var icon = Traverse.Create(card).Field(Symbols.RequestCardIcon).GetValue() as Image;
                    var size = SizeOf(icon == null ? null : icon.rectTransform);
                    var type = GameApi.NameOf(GameApi.Member(__args[0], Symbols.QuestType));
                    // Lower right, the one part of the card the text, the portrait and the reward leave free.
                    Show(card.transform, string.IsNullOrEmpty(type) ? null : Ids.Quest(type), new Vector2(0.88f, 0.3f), size * 0.5f);
                    if (icon != null) Show(icon.transform, MaxOut(__args[1]), new Vector2(1f, 0f), size * 0.45f);
                }
                catch (Exception e) { Log.Once("badge:request", "could not badge a council request: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_Portrait
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilCharacterHover, Symbols.PortraitInit);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args)
            {
                if (!ApRuntime.Authoritative || __args == null || __args.Length == 0) return;
                try
                {
                    var portrait = Traverse.Create(__instance).Field(Symbols.PortraitImage).GetValue() as Image;
                    if (portrait != null) Show(portrait.transform, MaxOut(__args[0]), new Vector2(0.5f, 1.03f), SizeOf(portrait.rectTransform) * 0.25f);
                }
                catch (Exception e) { Log.Once("badge:portrait", "could not badge a councillor: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_Banner
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CategoryBanner, Symbols.SetBannerMode);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                var banner = __instance as Component;
                if (!ApRuntime.Authoritative || banner == null) return;
                try
                {
                    var guild = GameApi.NameOf(GameApi.Member(banner, Symbols.BannerCategory));
                    var open = !string.IsNullOrEmpty(guild) && Grants.GuildGranted(guild);
                    var cloth = Traverse.Create(banner).Field(Symbols.BannerImage).GetValue() as Image;
                    if (cloth == null) return;
                    // In the point of the cloth, under the circle that marks a picked guild.
                    Show(cloth.transform, open ? Ids.Faction(guild) : null, new Vector2(0.5f, 0.133f), SizeOf(cloth.rectTransform) * 0.14f);
                }
                catch (Exception e) { Log.Once("badge:banner", "could not badge a guild: " + e.Message); }
            }
        }
    }
}
