using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Filler items (DESIGN 13, rows 39, 62 and 63): small gifts, banked until the player claims them.
    ///
    /// The bank is a count, not a list of events: the sidecar records how many of each kind have been
    /// claimed, and anything received beyond that is in the bank. So a gift is never lost or doubled,
    /// whenever it arrives, and the player chooses the run (and the moment) to spend it.
    ///
    /// The "Progressive" kinds spend their first copy unlocking a mechanic (see Grants.Parse), so only
    /// the copies after it are gifts, and a gift can never arrive before the unlock it needs.
    /// </summary>
    internal static class Filler
    {
        internal const string GoldPurse = "Gold Purse";
        internal const string CouncilFavour = "Council Favour";
        internal const string ExtraWeek = "Extra Week";
        internal const string FreeBlueprint = "Free Blueprint";
        internal const string FreeHeirloom = "Free Heirloom";
        internal const string FreePack = "Free Pack";

        /// <summary>Progressive item -> the mechanic its first copy unlocks (worlds/combolands/data.py).</summary>
        static readonly Dictionary<string, string> Unlocks = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "Progressive Rerolls", "Rerolls" },
            { "Progressive Removes", "Removes" },
            { "Progressive Bans", "Dismisses" },
            { "Progressive Potions", "Potions" },
            { "Progressive Supplies", "BuildingSupplies" },
        };

        static readonly string[] Kinds =
        {
            GoldPurse, "Progressive Rerolls", "Progressive Removes", "Progressive Bans",
            "Progressive Potions", "Progressive Supplies", CouncilFavour, ExtraWeek,
            FreeBlueprint, FreeHeirloom, FreePack
        };


        internal static bool IsFiller(string item)
        {
            return Array.IndexOf(Kinds, item) >= 0;
        }

        /// <summary>The mechanic a progressive item's first copy unlocks, or null.</summary>
        internal static string MechanicFor(string item)
        {
            string mechanic;
            return Unlocks.TryGetValue(item, out mechanic) ? mechanic : null;
        }

        internal static string ItemForMechanic(string mechanic)
        {
            foreach (var pair in Unlocks) if (pair.Value == mechanic) return pair.Key;
            return Grants.MechanicPrefix + mechanic;
        }

        static int ReceivedCount(string item)
        {
            var count = 0;
            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) if (string.Equals(received[i], item, StringComparison.Ordinal)) count++;
            return count;
        }

        /// <summary>Copies that are gifts rather than the unlock.</summary>
        static int Gifts(string item)
        {
            return Math.Max(0, ReceivedCount(item) - (Unlocks.ContainsKey(item) ? 1 : 0));
        }

        internal static string Describe(string item)
        {
            var mechanic = MechanicFor(item);
            if (mechanic != null && Gifts(item) == 0)
            {
                return (mechanic == "Dismisses" ? "Bans" : mechanic == "BuildingSupplies" ? "Building Supplies" : mechanic) + " unlocked";
            }
            return Title(item) + " banked" + (Effect(item) == "" ? "" : " (" + Effect(item) + ")");
        }

        internal static IList<string> AllKinds
        {
            get { return Kinds; }
        }

        /// <summary>Gifts of this kind waiting in the bank.</summary>
        internal static int Banked(string kind)
        {
            return Math.Max(0, Gifts(kind) - Paid(kind));
        }

        internal static int TotalBanked
        {
            get
            {
                var total = 0;
                for (var i = 0; i < Kinds.Length; i++) total += Banked(Kinds[i]);
                return total;
            }
        }

        /// <summary>One line on what a gift of this kind gives.</summary>
        internal static string Effect(string kind)
        {
            switch (kind)
            {
                case GoldPurse: return "+10 gold";
                case "Progressive Rerolls": return "+3 rerolls";
                case "Progressive Removes": return "+3 removes";
                case "Progressive Bans": return "+2 bans";
                case "Progressive Potions": return "a random potion";
                case "Progressive Supplies": return "a random building supply";
                case CouncilFavour: return "a vote for a random councillor";
                case ExtraWeek: return "+1 week this stage";
                case FreeBlueprint: return "a blueprint of a random unlocked building";
                case FreeHeirloom: return "a random heirloom";
                // Free Pack has no second line: the title says it (Alice, 2026-12-12).
                default: return "";
            }
        }

        internal static string Title(string kind)
        {
            switch (kind)
            {
                case "Progressive Rerolls": return "Reroll Bundle";
                case "Progressive Removes": return "Remove Bundle";
                case "Progressive Bans": return "Ban Bundle";
                case "Progressive Potions": return "Potion";
                case "Progressive Supplies": return "Building Supply";
                default: return kind;
            }
        }

        /// <summary>Why a gift cannot be claimed right now, or null if it can.</summary>
        internal static string CannotClaim(string kind)
        {
            if (!ApRuntime.Authoritative) return "not connected";
            if (Time.timeSinceLevelLoad < 2f || GameApi.FindSingleton(Symbols.ScoreController) == null ||
                GameApi.FindSingleton(Symbols.MilestoneManager) == null)
            {
                return "start a run first";
            }

            // Gold is safe at any moment. The rest only while the player is choosing a building, so
            // nothing lands mid-animation, in the shop or on the end screen.
            if (kind == GoldPurse) return null;
            var state = GameApi.Member(GameApi.FindSingleton(Symbols.InteractionController), Symbols.CurrentInteractionState);
            if (state == null || state.GetType().Name != Symbols.SelectingBuilding) return "claim while choosing a building";
            if ((kind == "Progressive Potions" || kind == "Progressive Supplies" || kind == FreeBlueprint) && !HasFreeSlot()) return "no free consumable slot";
            if (kind == FreeBlueprint && !Grants.MechanicGranted("Blueprints")) return "needs Blueprints";
            if (kind == FreeHeirloom && !HasFreeHeirloomSlot()) return "no free heirloom slot";
            if (kind == FreePack && !PackAvailable()) return "no pack unlocked yet";
            return null;
        }

        /// <summary>
        /// Row 89: every <c>BankRechargeWins</c> wins (one shared timer, wins only, so resetting runs
        /// earns nothing), every gift already claimed comes back. Off for seeds that do not send it.
        /// </summary>
        internal static void OnWin()
        {
            var every = ApState.Data.BankRechargeWins;
            if (every <= 0 || !ApRuntime.Authoritative) return;
            ApState.Data.WinsSinceRecharge++;
            if (ApState.Data.WinsSinceRecharge >= every)
            {
                ApState.Data.WinsSinceRecharge = 0;
                var returned = 0;
                foreach (var paid in ApState.Data.FillerPaid.Values) returned += paid;
                ApState.Data.FillerPaid.Clear();
                if (returned > 0) Ui.Notice("The bank has recharged: " + returned + " claimed gift(s) are back", Ui.RankUpColor);
                Log.Info("bank recharged after " + every + " wins: " + returned + " gift(s) back.");
            }
            ApState.Save();
        }

        /// <summary>"refreshes in 2 wins", or null when the seed's bank does not recharge.</summary>
        internal static string RechargeLine()
        {
            var every = ApState.Data.BankRechargeWins;
            if (every <= 0) return null;
            var left = Math.Max(1, every - ApState.Data.WinsSinceRecharge);
            return "Claimed gifts come back in " + left + (left == 1 ? " win" : " wins") + ".";
        }

        /// <summary>Spend one banked gift. Recorded only if the game took it.</summary>
        internal static bool Claim(string kind)
        {
            if (Banked(kind) <= 0 || CannotClaim(kind) != null) return false;
            try
            {
                if (!Pay(kind, GameApi.FindSingleton(Symbols.ScoreController))) return false;
            }
            catch (Exception e)
            {
                Log.Once("bank:" + kind, "could not claim " + kind + ": " + e.Message);
                return false;
            }
            ApState.Data.FillerPaid[kind] = Paid(kind) + 1;
            ApState.Save();
            Log.Info("claimed from the bank: " + kind + ".");
            return true;
        }

        static bool HasFreeSlot()
        {
            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            var hasSpace = panel == null ? null : panel.GetType().GetMethod("HasSpace", new[] { typeof(bool) });
            return hasSpace != null && (bool)hasSpace.Invoke(panel, new object[] { false });
        }

        static int Paid(string kind)
        {
            int paid;
            return ApState.Data.FillerPaid.TryGetValue(kind, out paid) ? paid : 0;
        }

        /// <summary>Hand over one gift; false means "not now" and it stays owed.</summary>
        static bool Pay(string kind, object scorer)
        {
            switch (kind)
            {
                // No triggers: these come from the multiworld, not from something a building did.
                case GoldPurse: return GameApi.InvokeByName(scorer, Symbols.ChangeMoney, 10, null, false);
                case "Progressive Rerolls": return GameApi.InvokeByName(scorer, Symbols.ChangeRerolls, 3, null, false);
                case "Progressive Removes": return GameApi.InvokeByName(scorer, Symbols.ChangeRemoves, 3, null, false);
                case "Progressive Bans": return GameApi.InvokeByName(scorer, Symbols.ChangeDismisses, 2);
                case "Progressive Potions": return GiveConsumable(Symbols.GetSpellSingle);
                case "Progressive Supplies": return GiveConsumable(Symbols.GetBuildingSupplySingle);
                case CouncilFavour: return GiveVote();
                case FreeBlueprint: return GiveConsumable(Symbols.GetBlueprintSingle);
                case FreeHeirloom: return GiveHeirloom();
                case FreePack: return GivePack();
                case ExtraWeek:
                    if (!GameApi.InvokeByName(GameApi.FindSingleton(Symbols.GameController), Symbols.AddExtraWeek)) return false;
                    // Refresh "N weeks remaining", as the game does after a rewind.
                    GameApi.InvokeByName(GameApi.FindSingleton(Symbols.ScorePanel), Symbols.UpdateGoalText, false);
                    return true;
                default: return false;
            }
        }

        static bool HasFreeHeirloomSlot()
        {
            // Not HeirloomsPanel.HasSpace: that also flashes "no space" on the shop panel.
            var panel = GameApi.FindSingleton(Symbols.HeirloomsPanel);
            var first = panel == null ? null : GameApi.FindMethod(panel.GetType(), Symbols.GetFirstAvailableSlot, 0);
            return first != null && GameApi.Invoke(first, panel) != null;
        }

        /// <summary>A random heirloom, rolled as a council request's heirloom reward is.</summary>
        static bool GiveHeirloom()
        {
            if (!HasFreeHeirloomSlot()) return false;
            var pool = GameApi.FindSingleton(Symbols.ItemPool);
            var panel = GameApi.FindSingleton(Symbols.HeirloomsPanel);
            var targets = GameApi.FindType(Symbols.GameTagExtensions);
            var targetTags = targets == null ? null : targets.GetMethod(Symbols.RandomTargetHeirloomTags, BindingFlags.Public | BindingFlags.Static);
            var roll = pool == null ? null : GameApi.FindMethod(pool.GetType(), Symbols.GetSingleRoll, 2);
            if (panel == null || roll == null || targetTags == null) return false;

            var tag = roll.Invoke(pool, new[] { (object)true, targetTags.Invoke(null, null) });
            if (tag == null || Convert.ToInt32(tag) == 0) return false;
            return GameApi.InvokeByName(panel, Symbols.AddHeirloom, tag, null);
        }

        /// <summary>The shop's skip-reward pack: a vanilla QuestReward(SkipPack), processed as the shop does.</summary>
        static bool GivePack()
        {
            var reward = NewSkipPack();
            if (reward == null) return false;
            var process = GameApi.FindMethod(reward.GetType(), Symbols.ProcessReward, 2);
            var result = GameApi.Invoke(process, reward, Vector3.zero, false);
            return result is bool && (bool)result;
        }

        /// <summary>
        /// A rolled skip-pack reward, or null when no pack kind is unlocked yet (every pack is gated by
        /// its mechanic and pack tier, so a fresh seed has none; the game's bag is then empty).
        /// </summary>
        // The Bank tab asks every frame; rolling a pack that often is wasteful, so the answer is kept briefly.
        static float _packCheckedAt = -10f;
        static bool _packAvailable;

        static bool PackAvailable()
        {
            if (Time.unscaledTime - _packCheckedAt < 1f) return _packAvailable;
            _packCheckedAt = Time.unscaledTime;
            _packAvailable = NewSkipPack() != null;
            return _packAvailable;
        }

        static object NewSkipPack()
        {
            var rewardType = GameApi.FindType(Symbols.QuestReward);
            var kindType = GameApi.FindType(Symbols.CouncilQuestRewardType);
            var ctor = rewardType == null || kindType == null ? null : rewardType.GetConstructor(new[] { kindType });
            if (ctor == null) return null;
            var reward = ctor.Invoke(new[] { Enum.Parse(kindType, "SkipPack") });
            return GameApi.Member(reward, Symbols.RewardPackData) == null ? null : reward;
        }

        /// <summary>Roll one consumable the way the game does; waits for a free slot.</summary>
        static bool GiveConsumable(string rollMethod)
        {
            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            var pool = GameApi.FindSingleton(Symbols.ConsumablesPool);
            if (panel == null || pool == null) return false;

            var hasSpace = panel.GetType().GetMethod("HasSpace", new[] { typeof(bool) });
            if (hasSpace == null || !(bool)hasSpace.Invoke(panel, new object[] { false })) return false;

            var roll = pool.GetType().GetMethod(rollMethod);
            if (roll == null) return false;
            var tagType = roll.ReturnType;
            var tag = roll.Invoke(pool, new object[] { Array.CreateInstance(tagType, 0) });
            if (tag == null || Convert.ToInt32(tag) == 0) return false;

            return GameApi.InvokeByName(panel, Symbols.AddConsumable, tag, 0);
        }

        /// <summary>
        /// A vote for a random councillor the player has, or for any ordinary one if they have none. The
        /// Wizard and the Spymaster only count once earned: their first vote is itself a check (row 41).
        /// </summary>
        static bool GiveVote()
        {
            var council = GameApi.FindSingleton(Symbols.CouncilFavour);
            var type = GameApi.FindType("CouncilCharacter");
            if (council == null || type == null) return false;

            var unlocked = new List<object>();
            var ordinary = new List<object>();
            foreach (var character in Enum.GetValues(type))
            {
                var name = character.ToString();
                if (name == "None") continue;
                if (Grants.CouncillorGranted(name)) unlocked.Add(character);
                if (name != "Wizard" && name != "Spymaster") ordinary.Add(character);
            }
            var choices = unlocked.Count > 0 ? unlocked : ordinary;
            if (choices.Count == 0) return false;

            var add = council.GetType().GetMethod(Symbols.AddVoteFor, new[] { type });
            if (add == null) return false;
            add.Invoke(council, new[] { choices[UnityEngine.Random.Range(0, choices.Count)] });
            return true;
        }
    }
}
