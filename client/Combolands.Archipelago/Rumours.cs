using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Combolands.Archipelago
{
    /// <summary>One Council rumour from slot_data: where one of our items is.</summary>
    internal sealed class RumourData
    {
        [JsonProperty("player")] public int Player { get; set; }
        [JsonProperty("location")] public long Location { get; set; }
        [JsonProperty("item")] public string Item { get; set; }
        [JsonProperty("where")] public string Where { get; set; }
        [JsonProperty("finder")] public string Finder { get; set; }
    }

    /// <summary>
    /// Council rumours (DESIGN 13, rows 77 and 96): the world bakes an ordered list of hints into
    /// slot_data, one per real item, progression first and earliest sphere first. Completed council
    /// requests reveal them at the seed's rate (by difficulty), each Rumour gift reveals one, and stale
    /// entries are skipped. A revealed rumour becomes a real server hint (CreateHints), so it
    /// shows in the Hints tab, beside its item in the Items tab, and in every other client.
    /// </summary>
    internal static class Rumours
    {
        internal const string Item = "Rumour";

        internal static int Remaining
        {
            get
            {
                var list = ApState.Data.Rumours;
                return list == null ? 0 : Math.Max(0, list.Count - ApState.Data.RumoursRevealed);
            }
        }

        // (finding player, location) of every item received this session. The server replays the whole
        // item history on connect, so this is complete once connected; it marks rumours that went stale.
        static readonly HashSet<string> ReceivedFrom = new HashSet<string>(StringComparer.Ordinal);

        static string Key(int player, long location)
        {
            return player + ":" + location;
        }

        /// <summary>Called from the network thread as items arrive.</summary>
        internal static void NoteReceived(int player, long location)
        {
            lock (ReceivedFrom) ReceivedFrom.Add(Key(player, location));
        }

        /// <summary>
        /// Row 96: how many rumours a completed request reveals, by its difficulty. The game keeps no
        /// difficulty on a request, but its reward says it: Small rewards come from easy requests, Med
        /// from medium, Big from hard (a hard request paying an Archipelago item keeps its Big type).
        /// Seeds from before row 96 send no rate: every request then reveals one, as it did.
        /// </summary>
        internal static void OnRequestCompleted(object quest)
        {
            var reward = GameApi.NameOf(GameApi.Member(GameApi.Member(quest, Symbols.QuestReward), Symbols.RewardType)) ?? "";
            var difficulty = reward.StartsWith("Big", StringComparison.Ordinal) ? 3
                : reward.StartsWith("Med", StringComparison.Ordinal) ? 2 : 1;

            int count;
            switch (ApState.Data.RumourRate)
            {
                case null: count = 1; break;
                case "sparse": count = difficulty == 3 ? 1 : 0; break;
                case "normal": count = difficulty - 1; break;
                case "generous": count = difficulty == 3 ? 2 : 1; break;
                default: count = 0; break; // "off"
            }
            Log.Info("council request done (" + reward + ", difficulty " + difficulty + "): " + count + " rumour(s).");
            for (var i = 0; i < count; i++)
            {
                if (!Reveal("request")) break;
            }
        }

        /// <summary>
        /// Already useless: the item has arrived, or the location is already hinted (by anyone, found or
        /// not). Skipped rather than revealed, so a reveal always tells the player something new.
        /// </summary>
        static bool IsStale(RumourData rumour)
        {
            lock (ReceivedFrom)
            {
                if (ReceivedFrom.Contains(Key(rumour.Player, rumour.Location))) return true;
            }
            foreach (var hint in Hints.All)
            {
                if (hint.FindingPlayer == rumour.Player && hint.LocationId == rumour.Location) return true;
            }
            return false;
        }

        /// <summary>Reveal the next rumour that is still news, if any. <paramref name="source"/> is for the log only.</summary>
        internal static bool Reveal(string source)
        {
            if (!ApRuntime.Authoritative || Plugin.Client == null) return false;
            var list = ApState.Data.Rumours;
            var skipped = 0;
            while (list != null && ApState.Data.RumoursRevealed < list.Count && IsStale(list[ApState.Data.RumoursRevealed]))
            {
                ApState.Data.RumoursRevealed++;
                skipped++;
            }
            if (skipped > 0) Log.Info("rumours: skipped " + skipped + " already found or hinted.");

            if (list == null || ApState.Data.RumoursRevealed >= list.Count)
            {
                ApState.Save();
                if (source == "gift") Ui.Notice("A Rumour arrived, but the Council has nothing left to tell", Theme.InkMuted);
                return false;
            }

            var rumour = list[ApState.Data.RumoursRevealed];
            ApState.Data.RumoursRevealed++;
            ApState.Save();
            Plugin.Client.CreateHint(rumour.Player, rumour.Location);

            var where = rumour.Finder == Plugin.SlotText ? "your " + Ui.FriendlyLocation(rumour.Where) : rumour.Finder + "'s " + rumour.Where;
            Ui.Notice(Speaker() + ": your " + rumour.Item + " is at " + where, Ui.RankUpColor);
            Log.Info("rumour " + ApState.Data.RumoursRevealed + "/" + list.Count + " revealed (" + source + "): " + rumour.Item + " at " + where + ".");
            return true;
        }

        /// <summary>"The Admiral whispers", from a councillor the player has, for flavour.</summary>
        static string Speaker()
        {
            // The Council chain (row 86) names its members; older seeds sent councillors as items.
            var councillors = new List<string>(Grants.CouncilMembers());
            if (ApState.Data.SeededCouncillors != null) councillors.AddRange(ApState.Data.SeededCouncillors);
            foreach (var item in ApState.Data.Received)
            {
                if (item.StartsWith("Councillor.", StringComparison.Ordinal)) councillors.Add(item.Substring("Councillor.".Length));
            }
            if (councillors.Count == 0) return "A Council rumour";
            var who = councillors[UnityEngine.Random.Range(0, councillors.Count)];
            string[] verbs = { "whispers", "heard", "swears", "lets slip" };
            return "The " + who + " " + verbs[UnityEngine.Random.Range(0, verbs.Length)];
        }
    }
}
