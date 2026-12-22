using System;
using System.Collections.Generic;
using Archipelago.MultiClient.Net.Enums;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The AP window's Hints tab (DESIGN 13, row 75): where our items are, and which of our checks
    /// other players are waiting on, pinned items first; found hints collapse at the bottom. Clicking
    /// the pin at the left of one of our hint lines pins or unpins it; the server maps that to its
    /// Priority / Unspecified status and only lets the receiver change it.
    /// </summary>
    internal static partial class Ui
    {
        static Vector2 _hintScroll;
        static bool _showFoundHints;

        internal static string HintPointsLine()
        {
            if (!ApRuntime.Connected) return "Hint points: offline";
            var cost = Hints.Cost;
            var points = Hints.Points;
            return "Hint points: " + Bold(points.ToString()) + "   a hint costs " + cost +
                   (cost > 0 && points >= cost ? "   " + Paint("you can hint", GoodColor, true) : "");
        }

        static void DrawHintsTab()
        {
            GUILayout.Label(HintPointsLine(), _textStyle);
            GUILayout.Label("Ask for hints in the Items tab.", _mutedStyle);

            var mine = new List<HintView>();
            var wanted = new List<HintView>();
            var found = new List<HintView>();
            foreach (var hint in Hints.All)
            {
                if (hint.Found) found.Add(hint);
                else if (hint.Mine) mine.Add(hint);
                else if (hint.InMyWorld) wanted.Add(hint);
            }
            Comparison<HintView> order = (a, b) =>
            {
                var byStatus = Hints.Rank(a.Status).CompareTo(Hints.Rank(b.Status));
                return byStatus != 0 ? byStatus : string.CompareOrdinal(a.Item, b.Item);
            };
            mine.Sort(order);
            wanted.Sort(order);

            var lines = 4 + Math.Max(1, mine.Count * 2) + Math.Max(1, wanted.Count) + (_showFoundHints ? found.Count : 0);
            var height = Mathf.Min(lines * 20f * Theme.Scale + 30f, Screen.height * 0.6f);
            var stockThumb = GUI.skin.verticalScrollbarThumb;
            GUI.skin.verticalScrollbarThumb = _scrollbarThumbStyle;
            try
            {
                _hintScroll = GUILayout.BeginScrollView(_hintScroll, false, false, GUIStyle.none, _scrollbarStyle,
                    GUIStyle.none, GUILayout.Height(height));

                GUILayout.Label("YOUR ITEMS", _headingStyle);
                if (mine.Count == 0) GUILayout.Label("      no hints yet", _mutedStyle);
                // Group copies of the same item, keeping the priority-first order of their first copy.
                var byItem = new List<List<HintView>>();
                var index = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var hint in mine)
                {
                    int at;
                    if (!index.TryGetValue(hint.Item, out at)) { at = byItem.Count; index[hint.Item] = at; byItem.Add(new List<HintView>()); }
                    byItem[at].Add(hint);
                }
                foreach (var copies in byItem) DrawMyItem(copies);

                GUILayout.Space(6f);
                GUILayout.Label("WANTED FROM YOU", _headingStyle);
                if (wanted.Count == 0) GUILayout.Label("      nobody is waiting on your checks", _mutedStyle);
                foreach (var hint in wanted)
                {
                    GUILayout.Space(3f);
                    GUILayout.Label("      " + StatusTag(hint.Status) + Bold(FriendlyLocation(hint.LocationKey)) + "   " +
                                    Paint(hint.Receiver + "'s " + hint.Item, hint.Progression ? ItemColor : Theme.Ink, hint.Progression), _textStyle);
                }

                if (found.Count > 0)
                {
                    if (GUILayout.Button((_showFoundHints ? "- " : "+ ") + Bold("Found") + "   " + found.Count, _groupStyle))
                    {
                        _showFoundHints = !_showFoundHints;
                    }
                    if (_showFoundHints)
                    {
                        foreach (var hint in found)
                        {
                            var who = hint.Mine ? "your " : hint.Receiver + "'s ";
                            GUILayout.Label("      " + who + hint.Item + "  at  " + Hints.Where(hint), _mutedStyle);
                        }
                    }
                }
                GUILayout.EndScrollView();
            }
            finally
            {
                GUI.skin.verticalScrollbarThumb = stockThumb;
            }
        }

        /// <summary>One item's name once, then one line per hinted copy with a clickable pin on the left.</summary>
        static void DrawMyItem(List<HintView> copies)
        {
            GUILayout.Label("      " + Paint(copies[0].Item, ItemColor, true), _textStyle);
            foreach (var hint in copies)
            {
                var pinned = hint.Status == HintStatus.Priority;
                GUILayout.BeginHorizontal();
                GUILayout.Space(30f * Theme.Scale);
                if (PinButton(hint, pinned))
                {
                    var next = pinned ? HintStatus.Unspecified : HintStatus.Priority;
                    hint.Status = next; // immediate feedback; the server's hint update confirms it
                    Plugin.Client.SetHintStatus(hint.FindingPlayer, hint.LocationId, next);
                }
                GUILayout.Space(5f);
                GUILayout.Label(Hints.Where(hint), pinned ? _textStyle : _mutedStyle, GUILayout.ExpandWidth(true));
                GUILayout.EndHorizontal();
            }
            GUILayout.Space(8f);
        }

        /// <summary>
        /// The clickable hint pin at the left of one of our hint lines. Bright gold when pinned, faded
        /// when unpinned; hovering says which click will do.
        /// </summary>
        static bool PinButton(HintView hint, bool pinned)
        {
            var size = 16f * Theme.Scale;
            var rect = GUILayoutUtility.GetRect(size, LineHeight(), GUILayout.Width(size), GUILayout.Height(LineHeight()));
            var canPin = Plugin.Client != null && ApRuntime.Connected;
            var clicked = canPin && GUI.Button(rect, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                var pixel = Mathf.Max(1f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 8f));
                var side = pixel * 8f;
                var colour = GUI.color;
                GUI.color = pinned ? Color.white : new Color(1f, 1f, 1f, rect.Contains(Event.current.mousePosition) ? 0.72f : 0.38f);
                GUI.DrawTexture(new Rect(rect.x + (rect.width - side) / 2f, rect.y + (rect.height - side) / 2f, side, side), Theme.HintIcon);
                GUI.color = colour;
            }
            if (canPin) HoverText(pinned ? "Unpin this hint" : "Pin this hint");
            return clicked;
        }

        /// <summary>The hint pin, at a pixel-art multiple, centred on a text line.</summary>
        internal static void DrawIcon()
        {
            var size = 16f * Theme.Scale;
            var rect = GUILayoutUtility.GetRect(size, LineHeight(), GUILayout.Width(size), GUILayout.Height(LineHeight()));
            if (Event.current.type != EventType.Repaint) return;
            var pixel = Mathf.Max(1f, Mathf.Floor(Mathf.Min(rect.width, rect.height) / 8f));
            var side = pixel * 8f;
            GUI.DrawTexture(new Rect(rect.x + (rect.width - side) / 2f, rect.y + (rect.height - side) / 2f, side, side), Theme.HintIcon);
        }

        /// <summary>One text line, so an inline button does not push the next line down.</summary>
        static float LineHeight()
        {
            return Mathf.Max(24f, _textStyle.CalcHeight(new GUIContent("Ag"), 100f) + 4f);
        }

        static string StatusTag(HintStatus status)
        {
            switch (status)
            {
                case HintStatus.Priority: return Paint("!", RankUpColor, true) + " ";
                case HintStatus.Avoid: return Paint("x", WarnColor, true) + " ";
                default: return "";
            }
        }
    }
}
