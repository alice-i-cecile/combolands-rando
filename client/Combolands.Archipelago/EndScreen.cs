using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The end-of-run guild screen speaks AP (DESIGN 13, row 71).
    ///
    /// UnlockScreenGuild shows vanilla's unlock condition for locked guilds ("earn N more ... to
    /// unlock", a slider, "will unlock at end of run") and an XP bar for unlocked ones. Under AP guilds
    /// only unlock through their item and XP is suppressed, so: locked guilds say "Find X in the
    /// multiworld" and hide the slider; unlocked guilds show the next step to find instead of XP. Level
    /// and level-up blocks come from GuildLevels (row 70), and GuildLevels also keeps the state's
    /// IsUnlocked flag in step with AP, which ToggleState reads. The sequence itself still runs: score
    /// checks hook the AddXp it triggers.
    /// </summary>
    internal static class EndScreen
    {
        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_Locked), "end screen: locked guilds say find it in the multiworld");
            GameApi.PatchGroup(harmony, typeof(Patch_Progress), "end screen: next step instead of XP");
            GameApi.PatchGroup(harmony, typeof(Patch_ShowRetoggle), "end screen: guild rows follow AP when shown");
            GameApi.PatchGroup(harmony, typeof(Patch_VictoryProgressInit), "victory screen: next step instead of XP");
            GameApi.PatchGroup(harmony, typeof(Patch_VictoryProgressAddXp), "victory screen: next step after the XP animation");
        }

        static string GuildOf(object screen)
        {
            return GameApi.NameOf(GameApi.Member(screen, Symbols.ScreenGuild));
        }

        static void SetText(object screen, string field, string text)
        {
            var label = Traverse.Create(screen).Field(field).GetValue();
            if (label != null) Traverse.Create(label).Property("text").SetValue(text);
        }

        static void Hide(object screen, string field)
        {
            var component = Traverse.Create(screen).Field(field).GetValue() as Component;
            if (component != null) component.gameObject.SetActive(false);
        }

        static void ShowLocked(object screen)
        {
            var guild = GuildOf(screen);
            if (string.IsNullOrEmpty(guild) || Grants.GuildGranted(guild)) return;
            var label = Traverse.Create(screen).Field(Symbols.ScreenGuildName).GetValue();
            var shown = label == null ? guild : Convert.ToString(GameApi.Member(label, "text"));
            SetText(screen, Symbols.ScreenUnlockCondition, "Find " + (string.IsNullOrEmpty(shown) ? guild : shown) + " in the multiworld");
            Hide(screen, Symbols.ScreenUnlockSlider);
        }

        static void ShowNextStep(object screen)
        {
            var guild = GuildOf(screen);
            if (string.IsNullOrEmpty(guild) || !Grants.GuildGranted(guild)) return;
            SetText(screen, Symbols.ScreenGuildProgress, Grants.NextStepText(guild) ?? "all steps found");
            Hide(screen, Symbols.ScreenProgressSlider);
        }

        /// <summary>
        /// Both screens write a guild's level once, when they are built, so a tier that arrived later still
        /// showed Level 0: the victory panels when the win itself sent it, the Guild Progress rows for any
        /// guild outside the run (playtest 2026-12-12). The panels last shown are kept, and every item
        /// refreshes them.
        /// </summary>
        static readonly List<object> VictoryPanels = new List<object>();
        static object _progressScreen;

        static bool IsAlive(object panel)
        {
            return panel is Component component && component != null;
        }

        internal static void Refresh()
        {
            VictoryPanels.RemoveAll(panel => !IsAlive(panel));
            for (var i = 0; i < VictoryPanels.Count; i++) Patch_VictoryProgressInit.Refresh(VictoryPanels[i]);
            // A hidden Guild Progress screen is brought up to date when it is next shown.
            if (IsAlive(_progressScreen) && ((Component)_progressScreen).gameObject.activeInHierarchy) Patch_ShowRetoggle.Refresh(_progressScreen);
        }

        static void ShowLevel(object panel, string guild)
        {
            var state = GuildLevels.StateOf(guild);
            int level;
            if (state == null || !GameApi.TryInt(GameApi.Member(state, Symbols.CurrentLevel), out level)) return;
            var text = GameApi.Invoke(GameApi.FindMethod(state.GetType(), Symbols.LevelAsString, 1), state, level) as string;
            if (!string.IsNullOrEmpty(text)) SetText(panel, Symbols.ScreenGuildLevel, text);
        }

        /// <summary>
        /// The Guild Progress screen sets each row locked or unlocked once, in Start; Show never redoes it
        /// for the major guilds, so guilds found later still showed locked and vanilla's default guilds
        /// unlocked (second seed, 2026-12-11). Re-toggle every row from AP whenever it is shown.
        /// </summary>
        [HarmonyPatch]
        static class Patch_ShowRetoggle
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockScreenController, Symbols.Show);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                _progressScreen = __instance;
                Refresh(__instance);
            }

            internal static void Refresh(object screen)
            {
                if (!ApRuntime.Authoritative) return;
                try
                {
                    var rows = GameApi.Member(screen, Symbols.UnlockScreenGuilds) as System.Collections.IEnumerable;
                    if (rows == null) return;
                    foreach (var row in rows)
                    {
                        var guild = GuildOf(row);
                        if (string.IsNullOrEmpty(guild) || guild == "Neutral") continue;
                        var granted = Grants.GuildGranted(guild);
                        if ((guild == "Arcane" || guild == "Rogues") && row is Component component)
                        {
                            component.gameObject.SetActive(granted);
                        }
                        GameApi.InvokeByName(row, Symbols.ToggleState, granted ? 0 : 1);
                        if (!granted) continue;
                        ShowNextStep(row);
                        var state = GuildLevels.StateOf(guild);
                        if (state != null) GameApi.InvokeByName(row, Symbols.SyncLevelUpBlocksAndText, state);
                    }
                }
                catch (Exception e)
                {
                    Log.Once("endscreen:retoggle", "end screen: could not re-toggle guild rows: " + e.Message);
                }
            }
        }

        /// <summary>The defeat/victory screen's guild panels (VictoryScreenGuildProgress): same idea.</summary>
        [HarmonyPatch]
        static class Patch_VictoryProgressInit
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.VictoryScreenGuildProgress, Symbols.VictoryProgressInit);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                if (!VictoryPanels.Contains(__instance)) VictoryPanels.Add(__instance);
                Refresh(__instance);
            }

            internal static void Refresh(object panel)
            {
                if (!ApRuntime.Authoritative) return;
                try
                {
                    var guild = GameApi.NameOf(Traverse.Create(panel).Field(Symbols.VictoryGuildField).GetValue());
                    if (string.IsNullOrEmpty(guild) || guild == "Neutral") return;
                    ShowLevel(panel, guild);
                    SetText(panel, Symbols.ScreenGuildProgress, Grants.NextStepText(guild) ?? "all steps found");
                    Hide(panel, Symbols.ScreenProgressSlider);
                }
                catch (Exception e)
                {
                    Log.Once("endscreen:victory", "victory screen: could not show the next step: " + e.Message);
                }
            }
        }

        /// <summary>
        /// The XP-bar animation rewrites the text, so run it as vanilla does and write the next step
        /// when it ends. Skipping it outright let the sequence race past the defeat and score screen.
        /// </summary>
        [HarmonyPatch]
        static class Patch_VictoryProgressAddXp
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.VictoryScreenGuildProgress, Symbols.VictoryProgressAddXp);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, ref System.Collections.IEnumerator __result)
            {
                if (!ApRuntime.Authoritative || __result == null) return;
                __result = Then(__result, __instance);
            }

            static System.Collections.IEnumerator Then(System.Collections.IEnumerator inner, object panel)
            {
                while (inner.MoveNext()) yield return inner.Current;
                Patch_VictoryProgressInit.Refresh(panel);
            }
        }

        [HarmonyPatch]
        static class Patch_Locked
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var m in GameApi.Require(Symbols.UnlockScreenGuild, Symbols.ToggleState)) yield return m;
                foreach (var m in GameApi.Require(Symbols.UnlockScreenGuild, Symbols.SetUpUnlocksSlider)) yield return m;
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                if (!ApRuntime.Authoritative) return;
                try { ShowLocked(__instance); }
                catch (Exception e) { Log.Once("endscreen:locked", "end screen: could not rewrite a locked guild: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_Progress
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                foreach (var m in GameApi.Require(Symbols.UnlockScreenGuild, Symbols.Initialize)) yield return m;
                foreach (var m in GameApi.Require(Symbols.UnlockScreenGuild, Symbols.UpdateLevelAndXp)) yield return m;
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                if (!ApRuntime.Authoritative) return;
                try { ShowNextStep(__instance); }
                catch (Exception e) { Log.Once("endscreen:progress", "end screen: could not show the next step: " + e.Message); }
            }
        }
    }
}
