using System;
using System.Collections.Generic;

namespace Combolands.Archipelago
{
    /// <summary>What one of our locations holds, as the player should read it.</summary>
    internal sealed class Preview
    {
        internal long LocationId;
        internal string Item;
        /// <summary>The receiver's name, or null when the item is ours.</summary>
        internal string Receiver;

        internal string For
        {
            get { return Receiver == null ? "for you" : "for " + Receiver; }
        }
    }

    /// <summary>
    /// The items behind shop caches and council rewards, so an offer can name what it unlocks (DESIGN 13,
    /// row 138). Looked up once per connection without creating hints (ApClient.ScoutOurLocations), kept in
    /// memory only, and never logged. Once the player has been shown one it becomes a real hint (row 139).
    /// Main thread only.
    /// </summary>
    internal static class Previews
    {
        static Dictionary<string, Preview> _all = new Dictionary<string, Preview>(StringComparer.Ordinal);

        internal static bool Wants(string location)
        {
            return location.StartsWith("Cache.", StringComparison.Ordinal) || location.StartsWith("Reward.", StringComparison.Ordinal);
        }

        internal static void Set(Dictionary<string, Preview> previews)
        {
            _all = previews ?? new Dictionary<string, Preview>(StringComparer.Ordinal);
            Revealed.Clear();
            Log.Info("previews: " + _all.Count + " shop cache(s) and council reward(s) can show their item.");
        }

        /// <summary>The item at a location, or null if it is not known (offline, or not looked up yet).</summary>
        internal static Preview At(string location)
        {
            Preview preview;
            return location != null && _all.TryGetValue(location, out preview) ? preview : null;
        }

        static readonly HashSet<long> Revealed = new HashSet<long>();

        /// <summary>The player can see this offer: record its item as a server hint (free), once.</summary>
        internal static void Reveal(string location)
        {
            var preview = At(location);
            if (preview == null || Plugin.Client == null || !Revealed.Add(preview.LocationId)) return;
            if (Hints.AtMyLocation(location) == null) Plugin.Client.CreateOwnHint(preview.LocationId);
        }

        /// <summary>Other games' names are free text; the game's text processor and TextMeshPro read these characters as markup.</summary>
        internal static string Plain(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var plain = new System.Text.StringBuilder(text.Length);
            foreach (var c in text)
            {
                if (c == '[' || c == '{') plain.Append('(');
                else if (c == ']' || c == '}') plain.Append(')');
                else if (c != '<' && c != '>' && c != '@') plain.Append(c);
            }
            return plain.ToString();
        }
    }
}
