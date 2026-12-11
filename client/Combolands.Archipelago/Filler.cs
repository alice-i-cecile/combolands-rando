using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Filler items (DESIGN 13, rows 39 and 62): small gifts handed over in a run.
    ///
    /// Delivery is by count, not by event: the sidecar records how many of each kind have been paid
    /// out, and any received beyond that are paid when the run can take them. So a gift that arrives at
    /// the main menu, offline, or with every slot full is paid exactly once, at the next opportunity.
    ///
    /// The "Progressive" kinds spend their first copy unlocking a mechanic (see Grants.Parse), so only
    /// the copies after it are gifts, and a gift can never arrive before the unlock it needs.
    /// </summary>
    internal static class Filler
    {
        internal const string GoldPurse = "Gold Purse";
        internal const string CouncilFavour = "Council Favour";
        internal const string ExtraWeek = "Extra Week";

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
            "Progressive Potions", "Progressive Supplies", CouncilFavour, ExtraWeek
        };

        static float _nextCheck;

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
            switch (item)
            {
                case GoldPurse: return "Gold Purse: +10 gold";
                case "Progressive Rerolls": return "+3 rerolls";
                case "Progressive Removes": return "+3 removes";
                case "Progressive Bans": return "+2 bans";
                case "Progressive Potions": return "A random potion";
                case "Progressive Supplies": return "A random building supply";
                case CouncilFavour: return "Council Favour: a vote for a random councillor";
                case ExtraWeek: return "Extra Week: one more week this stage";
                default: return item;
            }
        }

        /// <summary>Called from the plugin's Update; cheap, and looks for something to pay once a second.</summary>
        internal static void Update()
        {
            if (!ApRuntime.Authoritative || Time.unscaledTime < _nextCheck) return;
            _nextCheck = Time.unscaledTime + 1f;

            string pending = null;
            for (var i = 0; i < Kinds.Length && pending == null; i++) if (Gifts(Kinds[i]) > Paid(Kinds[i])) pending = Kinds[i];
            if (pending == null) return;

            // A run is live once its scene has settled: the score controller exists and has run Start.
            if (Time.timeSinceLevelLoad < 2f) return;
            var scorer = GameApi.FindSingleton(Symbols.ScoreController);
            if (scorer == null || GameApi.FindSingleton(Symbols.MilestoneManager) == null) return;

            // Gold is safe at any moment. Everything else waits until the player is choosing a building,
            // so nothing lands mid-animation, in the shop or on the end screen.
            var state = GameApi.Member(GameApi.FindSingleton(Symbols.InteractionController), Symbols.CurrentInteractionState);
            var calm = state != null && state.GetType().Name == Symbols.SelectingBuilding;

            for (var i = 0; i < Kinds.Length; i++)
            {
                var kind = Kinds[i];
                if (Gifts(kind) <= Paid(kind) || (kind != GoldPurse && !calm)) continue;

                // Recorded before the next one is tried, and one at a time, so a failure cannot repeat a gift.
                if (!Pay(kind, scorer)) continue;
                ApState.Data.FillerPaid[kind] = Paid(kind) + 1;
                ApState.Save();
                Log.Info("paid filler: " + kind + ".");
            }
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
                case ExtraWeek: return GameApi.InvokeByName(GameApi.FindSingleton(Symbols.GameController), Symbols.AddExtraWeek);
                default: return false;
            }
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
