using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Council rewards (DESIGN 13, rows 91 and 152): when the Council offers its three requests, the hard one
    /// has a 30% chance to pay an Archipelago item instead of its gold, pack, blueprint or heirloom, while any of the seed's
    /// <c>Reward.Council.NN</c> locations remain. Which one is drawn at random when the request is
    /// offered, so the request can name its item (row 138); one not taken goes back.
    ///
    /// The mark lives in the reward itself, so it survives the game's save and reload (a saved quest
    /// keeps its <c>QuestReward</c>, and the copy constructor copies the fields): <c>RewardAmount</c> is
    /// set to <see cref="Marker"/> minus the reward's number, values no vanilla reward uses. <c>Description</c> and
    /// <c>ProcessReward</c> are then replaced for marked rewards only. The councillor's vote that comes on
    /// top of every vanilla reward is still paid (row 137).
    /// </summary>
    internal static class CouncilRewards
    {
        internal static int Count
        {
            get { return Ids.CouncilRewardCount; }
        }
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

        static bool Unclaimed(int index)
        {
            var location = Location(index);
            return ApState.InSeed(location) && !ApState.IsDone(location);
        }

        /// <summary>The number of a random reward this seed has and has not checked, or 0.</summary>
        static int PickUnclaimed()
        {
            var unclaimed = new List<int>();
            for (var i = 1; i <= Count; i++) if (Unclaimed(i)) unclaimed.Add(i);
            return unclaimed.Count == 0 ? 0 : unclaimed[UnityEngine.Random.Range(0, unclaimed.Count)];
        }

        /// <summary>
        /// The reward number a marked reward carries: 0 in a run saved before row 138, -1 if not marked.
        /// Do not bound this by the seed's current count: a saved request can carry a reward index from
        /// before a seed change (an old seed has 20 rewards, a new one 10), and rejecting it would make
        /// the marker leak into the vanilla description and payout as negative gold.
        /// </summary>
        static int MarkedIndex(object reward)
        {
            int amount;
            if (reward == null || !GameApi.TryInt(GameApi.Member(reward, Symbols.RewardAmount), out amount)) return -1;
            var index = Marker - amount;
            return index >= 1 && index <= 99 ? index : -1;
        }

        static bool IsMarked(object reward)
        {
            return MarkedIndex(reward) >= 0;
        }

        /// <summary>The request under way (or waiting to be claimed) pays this reward location.</summary>
        internal static bool OnOffer(object quest, string location)
        {
            var reward = GameApi.Member(quest, Symbols.QuestReward);
            var claimed = GameApi.Member(reward, Symbols.RewardClaimed);
            var index = MarkedIndex(reward);
            return index > 0 && Location(index) == location && !(claimed is bool && (bool)claimed);
        }

        static void OnQuestsGenerated(object[] args, Array quests)
        {
            if (!ApRuntime.Authoritative || quests == null || args == null || args.Length < 2) return;
            var difficulties = args[1] as int[];
            if (difficulties == null || UnityEngine.Random.value >= OfferChance) return;
            var index = PickUnclaimed();
            if (index == 0) return;

            // GenerateQuests builds its result in difficulty order and stops early only if it runs out.
            for (var i = 0; i < quests.Length && i < difficulties.Length; i++)
            {
                if (difficulties[i] != HardDifficulty) continue;
                var reward = GameApi.Member(quests.GetValue(i), Symbols.QuestReward);
                if (reward == null) return;
                Traverse.Create(reward).Field(Symbols.RewardAmount).SetValue(Marker - index);
                Log.Info("council: the hard request (" + GameApi.NameOf(GameApi.Member(quests.GetValue(i), "Type")) +
                         ") pays " + Location(index) + ".");
                Previews.Reveal(Location(index)); // the selection is on screen as soon as it is generated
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
            if (text.Length > 0 && !char.IsWhiteSpace(text[text.Length - 1])) text += " ";
            // Plain: the game's text processor applies a colour tag to the first word only.
            var index = MarkedIndex(reward);
            var preview = index > 0 && Unclaimed(index) ? Previews.At(Location(index)) : null;
            text += preview == null ? Text : preview.Item + " " + preview.For;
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

        /// <summary>Send the council reward check on offer in place of the vanilla reward.</summary>
        static void Pay(object reward)
        {
            Traverse.Create(reward).Field(Symbols.RewardClaimed).SetValue(true);
            var index = MarkedIndex(reward);
            // Checked some other way since it was offered (a release, say): pay another one.
            if (index <= 0 || !Unclaimed(index)) index = PickUnclaimed();
            if (index == 0)
            {
                Log.Warn("council: an Archipelago reward was claimed but every council reward is already checked.");
                return;
            }
            Hooks.Emit(Location(index)); // the check's own toast says what was sent, and to whom (row 99)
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
