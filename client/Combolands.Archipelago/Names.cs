using System;
using System.Collections.Generic;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Readable item and location names (DESIGN 13, row 88). The world shows Archipelago and the other
    /// players "Heirloom Slot" and "Win with Civic + Maritime"; the client keeps internal names like
    /// "Slot.Heirloom" everywhere and translates at the network edge with the table from slot_data.
    /// </summary>
    internal static class Names
    {
        static volatile Dictionary<string, string> _itemToInternal = new Dictionary<string, string>(StringComparer.Ordinal);
        static volatile Dictionary<string, string> _itemToDisplay = new Dictionary<string, string>(StringComparer.Ordinal);
        static volatile Dictionary<string, string> _locationToInternal = new Dictionary<string, string>(StringComparer.Ordinal);
        static volatile Dictionary<string, string> _locationToDisplay = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Load slot_data's <c>display_names</c> ({"items": {internal: shown}, "locations": {...}}).</summary>
        internal static void Load(Dictionary<string, Dictionary<string, string>> table)
        {
            var itemsIn = new Dictionary<string, string>(StringComparer.Ordinal);
            var itemsOut = new Dictionary<string, string>(StringComparer.Ordinal);
            var locationsIn = new Dictionary<string, string>(StringComparer.Ordinal);
            var locationsOut = new Dictionary<string, string>(StringComparer.Ordinal);
            Dictionary<string, string> part;
            if (table != null && table.TryGetValue("items", out part) && part != null)
            {
                foreach (var pair in part) { itemsOut[pair.Key] = pair.Value; itemsIn[pair.Value] = pair.Key; }
            }
            if (table != null && table.TryGetValue("locations", out part) && part != null)
            {
                foreach (var pair in part) { locationsOut[pair.Key] = pair.Value; locationsIn[pair.Value] = pair.Key; }
            }
            _itemToInternal = itemsIn;
            _itemToDisplay = itemsOut;
            _locationToInternal = locationsIn;
            _locationToDisplay = locationsOut;
            if (itemsOut.Count + locationsOut.Count > 0)
            {
                Log.Info("readable names: " + itemsOut.Count + " item(s), " + locationsOut.Count + " location(s) translated.");
            }
        }

        /// <summary>
        /// The game's internal names that differ from the words its UI shows (Alice, 2026-12-18).
        /// The guild is <c>Marine</c> in code and Maritime to players; two council characters are
        /// <c>Farmer</c> (Cultivator) and <c>Sensei</c> (Warrior) in code and named differently in
        /// the game's localization. Ids keep the code names, so only text shown to a player passes
        /// through here.
        /// </summary>
        internal static string Shown(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            text = text.Replace("Progressive Rewind", "Progressive Extra Weeks")
                       .Replace("Progressive Heirloom Pack", "Progressive Heirloom Chest")
                       .Replace("Progressive Supplies", "Progressive Building Upgrades");

            // Location ids such as Activations.500 are internal. The Checks tab normally converts a
            // complete catalogue id through its prefix formatter before drawing it.
            return System.Text.RegularExpressions.Regex.Replace(text, @"\b(Marine|Farmer|Sensei|Bans)\b", delegate(System.Text.RegularExpressions.Match match)
            {
                switch (match.Value)
                {
                    case "Marine": return "Maritime";
                    case "Farmer": return "Cultivator";
                    case "Sensei": return "Warrior";
                    case "Bans": return "Dismisses";
                    default: return match.Value;
                }
            });
        }

        internal static string InternalItem(string shown)
        {
            string name;
            return shown != null && _itemToInternal.TryGetValue(shown, out name) ? name : shown;
        }

        internal static string DisplayItem(string internalName)
        {
            string name;
            return internalName != null && _itemToDisplay.TryGetValue(internalName, out name) ? name : internalName;
        }

        internal static string InternalLocation(string shown)
        {
            string name;
            return shown != null && _locationToInternal.TryGetValue(shown, out name) ? name : shown;
        }

        internal static string DisplayLocation(string internalName)
        {
            string name;
            return internalName != null && _locationToDisplay.TryGetValue(internalName, out name) ? name : internalName;
        }
    }
}
