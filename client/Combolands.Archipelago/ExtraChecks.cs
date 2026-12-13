using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Checks added on 2026-12-11 (DESIGN 13, rows 32-36): Endless depth, the Temple, the two
    /// collections, gold hoarding, and the first Wizard / Spymaster vote.
    /// </summary>
    internal static class ExtraChecks
    {
        static readonly int[] EndlessDepths = { 1, 3, 5, 10, 15 };
        static readonly int[] GoldThresholds = { 30, 60, 100, 200, 500 };
        static readonly int[] ScoreThresholds = { 500, 1000, 2000, 3500, 5000 };
        static readonly int[] HoldThresholds = { 10, 20, 100 };
        static readonly string[] HoldResources = { "Rerolls", "Removes", "Dismisses" };

        const string TempleLocation = "Temple.Complete";
        const string TempleLastWing = "TempleSouthWing";
        const string BookshelfLocation = "Collection.Bookshelf";
        const string JewelleryBoxLocation = "Collection.JewelleryBox";

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_CreateBuilding), "temple -> temple check");
            GameApi.PatchGroup(harmony, typeof(Patch_Bookshelf), "bookshelf -> collection check");
            GameApi.PatchGroup(harmony, typeof(Patch_JewelleryBox), "jewellery box -> collection check");
            GameApi.PatchGroup(harmony, typeof(Patch_ChangeMoney), "gold held -> gold checks");
            GameApi.PatchGroup(harmony, typeof(Patch_HoldResources), "rerolls/removes/dismisses held -> stockpile checks");
            GameApi.PatchGroup(harmony, typeof(Patch_RunScore), "end-of-run score -> score checks");
            GameApi.PatchGroup(harmony, typeof(Patch_AddVote), "first Wizard/Spymaster vote -> unlock checks");
        }

        /// <summary>1, 3, 5, 10, 15 Endless stages finished: at-least, so a deep endless credits every shallower rung.</summary>
        internal static void OnMilestoneAdvanced()
        {
            int depth;
            if (!GameApi.TryInt(GameApi.Member(GameApi.FindSingleton(Symbols.MilestoneManager), Symbols.EndlessIndex), out depth)) return;
            OnEndlessDepth(depth);
        }

        internal static void OnEndlessDepth(int depth)
        {
            for (var i = 0; i < EndlessDepths.Length; i++)
            {
                if (depth >= EndlessDepths[i]) Hooks.Emit(Ids.EndlessDepth(EndlessDepths[i]));
            }
        }

        /// <summary>How much of a stockpile the player holds now, for the Checks tab (row 102).</summary>
        internal static int HeldNow(string resource)
        {
            return RunProgress.Int(GameApi.FindSingleton(Symbols.ScoreController), resource == "Gold" ? Symbols.Money : resource);
        }

        static void OnGold(int money)
        {
            if (money > RunProgress.Now.PeakGold) RunProgress.Now.PeakGold = money;
            for (var i = 0; i < GoldThresholds.Length; i++)
            {
                if (money >= GoldThresholds[i]) Hooks.Emit("Hold.Gold." + GoldThresholds[i]);
            }
        }

        [HarmonyPatch]
        static class Patch_CreateBuilding
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilQuestController, Symbols.CreateBuilding);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args)
            {
                try
                {
                    if (__args == null || __args.Length == 0 || __args[0] == null) return;
                    var tag = GameApi.NameOf(Traverse.Create(__args[0]).Property("Tag").GetValue());
                    if (tag == TempleLastWing) Hooks.Emit(TempleLocation);
                }
                catch (Exception e)
                {
                    Log.Once("temple:hook", "temple hook failed: " + e.Message);
                }
            }
        }

        /// <summary>
        /// The container's own override only. GameApi.Require walks base classes, which here would
        /// also patch _ItemBehaviour.Trigger and so every heirloom in the game.
        /// </summary>
        internal static IEnumerable<MethodBase> DeclaredOnly(string typeName, string methodName)
        {
            var type = GameApi.FindType(typeName);
            if (type == null) throw new MissingMemberException("Combolands type '" + typeName + "' not found.");
            var found = new List<MethodBase>();
            foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                if (method.Name == methodName && !method.IsAbstract) found.Add(method);
            }
            if (found.Count == 0) throw new MissingMemberException(typeName + "." + methodName + " is not declared on the type.");
            return found;
        }

        /// <summary>A full container that is unequipped transforms; that moment is the check.</summary>
        static void OnContainerTrigger(object[] args, string panelMember, string location)
        {
            if (args == null || args.Length < 4 || GameApi.NameOf(args[3]) != "OnUnequip") return;

            var heirlooms = GameApi.FindSingleton(Symbols.HeirloomsPanel);
            var panel = GameApi.Member(heirlooms, panelMember);
            if (panel == null) return;

            var hasSpace = panel.GetType().GetMethod("HasSpace", Type.EmptyTypes);
            if (hasSpace != null && !(bool)hasSpace.Invoke(panel, null)) Hooks.Emit(location);
        }

        [HarmonyPatch]
        static class Patch_Bookshelf
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return DeclaredOnly(Symbols.Bookshelf, Symbols.Trigger);
            }

            // Prefix: the container empties itself during the trigger.
            [HarmonyPrefix]
            static void Prefix(object[] __args)
            {
                try
                {
                    OnContainerTrigger(__args, Symbols.BookshelfPanel, BookshelfLocation);
                }
                catch (Exception e)
                {
                    Log.Once("bookshelf:hook", "bookshelf hook failed: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_JewelleryBox
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return DeclaredOnly(Symbols.JewelleryBox, Symbols.Trigger);
            }

            [HarmonyPrefix]
            static void Prefix(object[] __args)
            {
                try
                {
                    OnContainerTrigger(__args, Symbols.JewelleryBoxPanel, JewelleryBoxLocation);
                }
                catch (Exception e)
                {
                    Log.Once("jewellery:hook", "jewellery box hook failed: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_ChangeMoney
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.ScoreController, Symbols.ChangeMoney);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try
                {
                    int money;
                    if (GameApi.TryInt(GameApi.Member(__instance, Symbols.Money), out money)) OnGold(money);
                }
                catch (Exception e)
                {
                    Log.Once("gold:hook", "gold hook failed: " + e.Message);
                }
            }
        }

        /// <summary>
        /// Score.&lt;N&gt; (row 61). The end screen hands its SCORE total, win or lose, to AddXp once per
        /// guild and nothing else calls it. UnlockGate suppresses AddXp with a prefix; a postfix still
        /// runs, and the argument is the total exactly as shown.
        /// </summary>
        [HarmonyPatch]
        static class Patch_RunScore
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.UnlockStateController, Symbols.AddXp);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args)
            {
                try
                {
                    int score;
                    if (__args == null || __args.Length < 2 || !GameApi.TryInt(__args[1], out score)) return;
                    Log.Info("end-of-run score: " + score + ".");
                    for (var i = 0; i < ScoreThresholds.Length; i++)
                    {
                        if (score >= ScoreThresholds[i]) Hooks.Emit("Score." + ScoreThresholds[i]);
                    }
                }
                catch (Exception e)
                {
                    Log.Once("score:hook", "score hook failed: " + e.Message);
                }
            }
        }

        /// <summary>Hold.&lt;Resource&gt;.&lt;N&gt; (row 51): checked whenever any of the three counts changes.</summary>
        [HarmonyPatch]
        static class Patch_HoldResources
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                var found = new List<MethodBase>();
                foreach (var name in new[] { Symbols.ChangeRerolls, Symbols.ChangeRemoves, Symbols.ChangeDismisses })
                {
                    found.AddRange(GameApi.Require(Symbols.ScoreController, name));
                }
                return found;
            }

            [HarmonyPostfix]
            static void Postfix(object __instance)
            {
                try
                {
                    for (var r = 0; r < HoldResources.Length; r++)
                    {
                        int held;
                        if (!GameApi.TryInt(GameApi.Member(__instance, HoldResources[r]), out held)) continue;
                        for (var t = 0; t < HoldThresholds.Length; t++)
                        {
                            if (held >= HoldThresholds[t]) Hooks.Emit("Hold." + HoldResources[r] + "." + HoldThresholds[t]);
                        }
                    }
                }
                catch (Exception e)
                {
                    Log.Once("hold:hook", "stockpile hook failed: " + e.Message);
                }
            }
        }

        /// <summary>
        /// Council.&lt;Name&gt; (row 38): tier n needs n votes, and a councillor has one tier per effect
        /// line, exactly as the council hover lists them. Read from the game, never hardcoded.
        /// </summary>
        static bool TryVotes(object favour, object character, out int votes, out int tiers)
        {
            votes = 0;
            tiers = 0;
            if (favour == null || character == null) return false;
            var getVotes = favour.GetType().GetMethod(Symbols.GetVotesFor, new[] { character.GetType() });
            if (getVotes == null || !GameApi.TryInt(getVotes.Invoke(favour, new[] { character }), out votes)) return false;

            var holder = GameApi.FindSingleton(Symbols.GamePieceDataHolder);
            var getData = holder == null ? null : holder.GetType().GetMethod(Symbols.GetCouncilDataFor, new[] { character.GetType() });
            var data = getData == null ? null : getData.Invoke(holder, new[] { character });
            var effects = GameApi.Member(data, Symbols.EffectStrings) as System.Collections.ICollection;
            if (effects == null || effects.Count == 0) return false;
            tiers = effects.Count;
            return true;
        }

        static void CheckTopTier(object favour, object character, string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            int votes, tiers;
            if (!TryVotes(favour, character, out votes, out tiers))
            {
                Log.Once("council:tiers:" + name, "could not read " + name + "'s tiers; its top-tier check waits.");
                return;
            }
            if (votes >= tiers) Hooks.Emit("Council." + name);
        }

        /// <summary>"2 of 4 votes" for the Checks tab; a secret guild's check needs only the first.</summary>
        internal static string Votes(string councillor)
        {
            int votes, tiers;
            var character = GameApi.MakeEnum("CouncilCharacter", councillor);
            if (!TryVotes(GameApi.FindSingleton(Symbols.CouncilFavour), character, out votes, out tiers)) throw new MissingMemberException(councillor + "'s votes");
            return votes + " of " + tiers + " votes";
        }

        [HarmonyPatch]
        static class Patch_AddVote
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                // AddVoteFor is overloaded (GameTag, CouncilCharacter); the GameTag one forwards here.
                foreach (var method in GameApi.Require(Symbols.CouncilFavour, Symbols.AddVoteFor))
                {
                    var parameters = ((MethodInfo)method).GetParameters();
                    if (parameters.Length == 1 && parameters[0].ParameterType.Name == "CouncilCharacter") yield return method;
                }
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args)
            {
                try
                {
                    var character = __args != null && __args.Length > 0 ? __args[0] : null;
                    var name = GameApi.NameOf(character);
                    if (name == "Wizard" || name == "Spymaster")
                    {
                        var unlock = name == "Wizard" ? "Unlock.Arcane" : "Unlock.Rogues";
                        var first = !ApState.IsDone(unlock);
                        Hooks.Emit(unlock);
                        // That check unlocks the councillor for good, and the secret guild with it (row 85):
                        // let their favours roll and the guild's content draft from now on.
                        if (first)
                        {
                            GameApi.InvokeByName(GameApi.FindSingleton(Symbols.ConsumablesPool), Symbols.RefreshPool);
                            Grants.InvalidateTagCache();
                            Plugin.RequestPoolRefresh();
                            GuildLevels.SyncAll();
                            Ui.Notice("Secret guild found: " + (name == "Wizard" ? "Arcane" : "Rogues"), Ui.RankUpColor);
                        }
                    }

                    CheckTopTier(__instance, character, name);
                }
                catch (Exception e)
                {
                    Log.Once("vote:hook", "vote hook failed: " + e.Message);
                }
            }
        }
    }
}
