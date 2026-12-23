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
            "Progressive Potions", "Progressive Supplies", Grants.CouncilItem, ExtraWeek,
            FreeBlueprint, FreeHeirloom, FreePack, Grants.PaintsItem, Slots.RewindItem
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

        static int RawCount(string item)
        {
            var count = 0;
            var received = ApState.Data.Received;
            for (var i = 0; i < received.Count; i++) if (string.Equals(received[i], item, StringComparison.Ordinal)) count++;
            return count;
        }

        /// <summary>Copies that are gifts rather than the unlock.</summary>
        static int Gifts(string item)
        {
            if (string.Equals(item, Grants.CouncilItem, StringComparison.Ordinal))
            {
                // Row 148: Council Votes are Progressive Council copies past the unlock chain.
                var chain = Grants.CouncilChainLength;
                return chain > 0 ? Math.Max(0, RawCount(item) - chain) : 0;
            }
            if (string.Equals(item, Grants.PaintsItem, StringComparison.Ordinal))
            {
                // Row 149: the first two copies unlock Basic then Advanced Paints; later copies bank
                // Free Paint gifts.
                var chain = Grants.PaintUnlockCopies;
                return Math.Max(0, RawCount(item) - chain);
            }
            // Row 169: the first two copies are starting weeks; later copies bank Extra Weeks.
            if (string.Equals(item, Slots.RewindItem, StringComparison.Ordinal))
            {
                return Math.Max(0, RawCount(item) - Slots.RewindUnlockCopies);
            }
            return Math.Max(0, RawCount(item) - (Unlocks.ContainsKey(item) ? 1 : 0));
        }

        internal static string Describe(string item)
        {
            var mechanic = MechanicFor(item);
            if (mechanic != null && Gifts(item) == 0)
            {
                return (mechanic == "Dismisses" ? "Dismisses" : mechanic == "BuildingSupplies" ? "Building Upgrades" : mechanic) + " unlocked";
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
                case "Progressive Bans": return "+2 dismisses";
                case "Progressive Potions": return "a random potion";
                case "Progressive Supplies": return "a random building upgrade";
                case Grants.CouncilItem: return "a random councillor's vote";
                case ExtraWeek:
                case Slots.RewindItem: return "+1 week this stage";
                case FreeBlueprint: return "a random blueprint";
                case FreeHeirloom: return "a random heirloom";
                case Grants.PaintsItem: return "a random paint";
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
                case "Progressive Bans": return "Dismiss Bundle";
                case "Progressive Potions": return "Potion";
                case "Progressive Supplies": return "Building Upgrade";
                case Grants.CouncilItem: return "Council Vote";
                case Grants.PaintsItem: return "Free Paint";
                case Slots.RewindItem: return ExtraWeek;
                default: return kind;
            }
        }

        /// <summary>
        /// What a banked gift is waiting for, or null if it can be claimed now. The Bank tab only uses
        /// the null check, greying an unavailable gift's text instead of explaining when it can be used
        /// (DESIGN 13, rows 105 and 147). Nothing is lost by waiting.
        /// </summary>
        internal static string WaitingFor(string kind)
        {
            if (!ApRuntime.Authoritative) return "kept until you connect";
            if (Time.timeSinceLevelLoad < 2f || GameApi.FindSingleton(Symbols.ScoreController) == null ||
                GameApi.FindSingleton(Symbols.MilestoneManager) == null)
            {
                return "kept until you start a run";
            }

            // Gold is safe at any moment. The rest only on a settled screen, choosing a building or in the
            // shop (row 103), so nothing lands mid-animation or on the end screen.
            if (kind == GoldPurse) return null;
            var state = GameApi.Member(GameApi.FindSingleton(Symbols.InteractionController), Symbols.CurrentInteractionState);
            var screen = state == null ? null : state.GetType().Name;
            // The next stage resets its week count after the shop closes, so a week claimed there is lost.
            if (kind == ExtraWeek || kind == Slots.RewindItem) return screen == Symbols.SelectingBuilding ? null : "kept until you are choosing a building";
            if (screen != Symbols.SelectingBuilding && screen != Symbols.Shopping) return "kept until you are choosing a building or in the shop";
            if (kind == Grants.CouncilItem && !Grants.MechanicGranted("Council")) return "kept until the Council is unlocked";
            if (kind == FreeBlueprint && !Grants.MechanicGranted("Blueprints")) return "kept until Blueprints are unlocked";
            if (kind == FreePack && !PackAvailable()) return "kept until a kind of pack is unlocked";
            if (TakesConsumableSlot(kind) && !HasFreeSlot()) return "kept until you have a free consumable slot";
            if (kind == FreeHeirloom && !HasFreeHeirloomSlot()) return "kept until you have a free heirloom slot";
            if (kind == Grants.PaintsItem &&
                (!Grants.MechanicGranted("BasicPaints") || !Grants.MechanicGranted("BuildingSupplies")))
            {
                return "kept until Basic Paints and Building Supplies are unlocked";
            }
            return null;
        }

        static bool TakesConsumableSlot(string kind)
        {
            return kind == "Progressive Potions" || kind == "Progressive Supplies" || kind == FreeBlueprint ||
                   kind == Grants.CouncilItem || kind == Grants.PaintsItem;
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
                if (returned > 0) Ui.Notice("Bank recharged: " + returned + " gift(s) back", Ui.RankUpColor);
                Log.Info("bank recharged after " + every + " wins: " + returned + " gift(s) back.");
            }
            ApState.Save();
        }

        /// <summary>"Gifts are one-time bonuses. Gifts reset in 2 wins." (without the reset clause when the seed's bank does not recharge).</summary>
        internal static string RechargeLine()
        {
            const string oneTime = "Gifts are one-time bonuses.";
            var every = ApState.Data.BankRechargeWins;
            if (every <= 0) return oneTime;
            var left = Math.Max(1, every - ApState.Data.WinsSinceRecharge);
            return oneTime + " Gifts reset in " + left + (left == 1 ? " win" : " wins") + ".";
        }

        /// <summary>Spend one banked gift. Recorded only if the game took it.</summary>
        internal static bool Claim(string kind)
        {
            if (Banked(kind) <= 0 || WaitingFor(kind) != null) return false;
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
                case Grants.CouncilItem: return GiveFavour();
                case FreeBlueprint: return GiveConsumable(Symbols.GetBlueprintSingle);
                case FreeHeirloom: return GiveHeirloom();
                case FreePack: return GivePack();
                case Grants.PaintsItem: return GivePaint();
                case ExtraWeek:
                case Slots.RewindItem:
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

        /// <summary>Roll any paint currently valid for this run (payoff locks still apply) into a consumable slot.</summary>
        static bool GivePaint()
        {
            var panel = GameApi.FindSingleton(Symbols.ConsumablesPanel);
            var pool = GameApi.FindSingleton(Symbols.ConsumablesPool);
            if (panel == null || pool == null) return false;

            var hasSpace = panel.GetType().GetMethod("HasSpace", new[] { typeof(bool) });
            if (hasSpace == null || !(bool)hasSpace.Invoke(panel, new object[] { false })) return false;

            // Refresh first so PaintGate's payoff strip and the unlocked mechanics are current.
            GameApi.InvokeByName(pool, Symbols.RefreshPool);
            var roll = GameApi.FindMethod(pool.GetType(), Symbols.GetPaintRoll, 2);
            if (roll == null) return false;
            var tagType = roll.ReturnType.GetElementType();
            if (tagType == null) return false;
            var ignore = Array.CreateInstance(tagType, 0);
            var rolled = roll.Invoke(pool, new object[] { 1, ignore }) as Array;
            if (rolled == null || rolled.Length == 0) return false;
            var tag = rolled.GetValue(0);
            if (tag == null || Convert.ToInt32(tag) == 0) return false;

            return GameApi.InvokeByName(panel, Symbols.AddConsumable, tag, 0);
        }

        /// <summary>
        /// A councillor's favour as the consumable the shop sells, so the player chooses when the vote
        /// lands. The game rolls it from the unlocked councillors; that list is refreshed first, since a
        /// councillor can join mid-run.
        /// </summary>
        static bool GiveFavour()
        {
            GameApi.InvokeByName(GameApi.FindSingleton(Symbols.ConsumablesPool), Symbols.RefreshPool);
            return GiveConsumable(Symbols.GetFavourSingle);
        }
    }
}
