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
    /// Council rumours (DESIGN 13, row 77): the world bakes an ordered list of hints into slot_data,
    /// progression first and earliest sphere first; each completed council request and each Rumour
    /// gift reveals the next one. A revealed rumour becomes a real server hint (CreateHints), so it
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

        /// <summary>Reveal the next rumour, if any. <paramref name="source"/> is for the log only.</summary>
        internal static bool Reveal(string source)
        {
            if (!ApRuntime.Authoritative || Plugin.Client == null) return false;
            var list = ApState.Data.Rumours;
            if (list == null || ApState.Data.RumoursRevealed >= list.Count)
            {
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
            var councillors = new List<string>();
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
