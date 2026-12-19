using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Council rewards (DESIGN 13, row 91): when the Council offers its three requests, the hard one
    /// has a 30% chance to pay an Archipelago item instead of its gold, pack, blueprint or heirloom, while any of the seed's
    /// twenty <c>Reward.Council.NN</c> locations remain. They are handed out in order when claimed.
    ///
    /// The mark lives in the reward itself, so it survives the game's save and reload (a saved quest
    /// keeps its <c>QuestReward</c>, and the copy constructor copies the fields): <c>RewardAmount</c> is
    /// set to <see cref="Marker"/>, a value no vanilla reward uses. <c>Description</c> and
    /// <c>ProcessReward</c> are then replaced for marked rewards only. The councillor's vote that comes on
    /// top of every vanilla reward is still paid (row 137).
    /// </summary>
    internal static class CouncilRewards
    {
        internal const int Count = 20;
        const int Marker = -7091;
        const float OfferChance = 0.3f;
        const int HardDifficulty = 3;
        const string Text = "an Archipelago item";

        internal static string Location(int index)
        {
            return "Reward.Council." + index.ToString("00");
        }

        internal static void Install(Harmony harmony)
        {
            GameApi.PatchGroup(harmony, typeof(Patch_GenerateQuests), "council requests -> Archipelago reward offer");
            GameApi.PatchGroup(harmony, typeof(Patch_Description), "council reward text -> Archipelago item");
            GameApi.PatchGroup(harmony, typeof(Patch_ProcessReward), "council reward claimed -> council reward check");
        }

        /// <summary>The next reward location this seed has and has not checked, or null.</summary>
        static string NextUnclaimed()
        {
            for (var i = 1; i <= Count; i++)
            {
                var location = Location(i);
                if (!ApState.InSeed(location)) return null; // older seeds have none
                if (!ApState.IsDone(location)) return location;
            }
            return null;
        }

        static bool IsMarked(object reward)
        {
            int amount;
            return reward != null && GameApi.TryInt(GameApi.Member(reward, Symbols.RewardAmount), out amount) && amount == Marker;
        }

        /// <summary>The request under way (or waiting to be claimed) pays an Archipelago item.</summary>
        internal static bool OnOffer(object quest)
        {
            var reward = GameApi.Member(quest, Symbols.QuestReward);
            var claimed = GameApi.Member(reward, Symbols.RewardClaimed);
            return IsMarked(reward) && !(claimed is bool && (bool)claimed);
        }

        static void OnQuestsGenerated(object[] args, Array quests)
        {
            if (!ApRuntime.Authoritative || quests == null || args == null || args.Length < 2) return;
            var difficulties = args[1] as int[];
            if (difficulties == null || NextUnclaimed() == null) return;
            if (UnityEngine.Random.value >= OfferChance) return;

            // GenerateQuests builds its result in difficulty order and stops early only if it runs out.
            for (var i = 0; i < quests.Length && i < difficulties.Length; i++)
            {
                if (difficulties[i] != HardDifficulty) continue;
                var reward = GameApi.Member(quests.GetValue(i), Symbols.QuestReward);
                if (reward == null) return;
                Traverse.Create(reward).Field(Symbols.RewardAmount).SetValue(Marker);
                Log.Info("council: the hard request (" + GameApi.NameOf(GameApi.Member(quests.GetValue(i), "Type")) +
                         ") pays an Archipelago item.");
                return;
            }
        }

        /// <summary>
        /// The favour this request pays, or null: normally on top of the reward, but the Spymaster's first
        /// request (and any introductory one) has it as the reward itself.
        /// </summary>
        static object Vote(object reward)
        {
            foreach (var field in new[] { Symbols.VoteReward, Symbols.RewardTag })
            {
                var tag = GameApi.Member(reward, field);
                var name = GameApi.NameOf(tag);
                if (name != null && name.StartsWith("Favour", StringComparison.Ordinal)) return tag;
            }
            return null;
        }

        /// <summary>Pay the vote as vanilla does: a favour to hold, or cast at once when the slots are full.</summary>
        static void PayVote(object reward)
        {
            var vote = Vote(reward);
            if (vote == null) return;

            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            var hasSpace = panel == null ? null : panel.GetType().GetMethod("HasSpace", new[] { typeof(bool) });
            if (hasSpace != null && (bool)hasSpace.Invoke(panel, new object[] { false }) &&
                GameApi.InvokeByName(panel, Symbols.AddConsumable, vote, 0)) return;

            var favour = GameApi.FindSingleton(Symbols.CouncilFavour);
            // AddVoteFor is overloaded (GameTag, CouncilCharacter).
            var cast = favour == null ? null : favour.GetType().GetMethod(Symbols.AddVoteFor, new[] { vote.GetType() });
            if (cast == null) throw new MissingMethodException(Symbols.CouncilFavour, Symbols.AddVoteFor);
            cast.Invoke(favour, new[] { vote });
        }

        /// <summary>The reward line, built the way the game builds its own.</summary>
        static object Describe(object reward, bool questCompleted, bool prependSuccess)
        {
            var text = string.Empty;
            if (prependSuccess)
            {
                var lookup = GameApi.StaticMember(Symbols.StringLookup, Symbols.Instance);
                var prepend = GameApi.Member(lookup, Symbols.QuestRewardPrepend);
                var getText = prepend == null ? null : GameApi.FindMethod(prepend.GetType(), Symbols.GetText, 0);
                text += GameApi.Invoke(getText, prepend) as string ?? "";
            }
            // Plain: the game's text processor applies a colour tag to the first word only.
            text += Text;
            var vote = Vote(reward);
            if (vote != null) text += " & [" + GameApi.NameOf(vote) + "]";
            if (questCompleted) text = "<invalid>" + text + "</invalid>";

            var processor = GameApi.FindType(Symbols.StringProcessor);
            if (processor == null) return null;
            foreach (var method in processor.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (method.Name != Symbols.GetProcessedString) continue;
                var parameters = method.GetParameters();
                if (parameters.Length < 6) continue;
                var args = new object[parameters.Length];
                for (var i = 0; i < parameters.Length; i++)
                {
                    args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                    if (args[i] == null && parameters[i].ParameterType.IsValueType)
                        args[i] = Activator.CreateInstance(parameters[i].ParameterType);
                }
                args[0] = text;
                for (var i = 0; i < parameters.Length; i++)
                {
                    if (parameters[i].ParameterType.IsInstanceOfType(reward)) args[i] = reward;
                    if (parameters[i].Name == "forceDropShadow") args[i] = true;
                }
                return method.Invoke(null, args);
            }
            return null;
        }

        /// <summary>Send the next council reward check in place of the vanilla reward.</summary>
        static void Pay(object reward)
        {
            Traverse.Create(reward).Field(Symbols.RewardClaimed).SetValue(true);
            var location = NextUnclaimed();
            if (location == null)
            {
                Log.Warn("council: an Archipelago reward was claimed but every council reward is already checked.");
                return;
            }
            Hooks.Emit(location);
            Ui.Notice("Council reward sent to the multiworld", Ui.RankUpColor);
        }

        [HarmonyPatch]
        static class Patch_GenerateQuests
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.CouncilQuestController, Symbols.GenerateQuests);
            }

            [HarmonyPostfix]
            static void Postfix(object[] __args, object __result)
            {
                try { OnQuestsGenerated(__args, __result as Array); }
                catch (Exception e) { Log.Once("council:reward:offer", "could not offer a council reward: " + e.Message); }
            }
        }

        [HarmonyPatch]
        static class Patch_Description
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.QuestReward, Symbols.Description);
            }

            [HarmonyPostfix]
            static void Postfix(object __instance, object[] __args, ref object __result)
            {
                if (!IsMarked(__instance)) return;
                try
                {
                    var completed = __args != null && __args.Length > 0 && __args[0] is bool && (bool)__args[0];
                    var prepend = __args == null || __args.Length < 2 || !(__args[1] is bool) || (bool)__args[1];
                    var described = Describe(__instance, completed, prepend);
                    if (described != null) __result = described;
                }
                catch (Exception e)
                {
                    Log.Once("council:reward:text", "could not describe a council reward: " + e.Message);
                }
            }
        }

        [HarmonyPatch]
        static class Patch_ProcessReward
        {
            static IEnumerable<MethodBase> TargetMethods()
            {
                return GameApi.Require(Symbols.QuestReward, Symbols.ProcessReward);
            }

            [HarmonyPrefix]
            static bool Prefix(object __instance, ref bool __result)
            {
                if (!IsMarked(__instance)) return true;
                try
                {
                    Pay(__instance);
                }
                catch (Exception e)
                {
                    Log.Error("council reward claim failed: " + e);
                }
                try
                {
                    PayVote(__instance);
                }
                catch (Exception e)
                {
                    Log.Error("council reward: the councillor's vote was not paid: " + e);
                }
                __result = true;
                return false;
            }
        }
    }
}
