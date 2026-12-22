using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// IMGUI overlay: connection state, goal progress and item toasts.
    ///
    /// Deliverable rule from DESIGN 16.2: <b>every</b> item toasts. Silence is how players fail to
    /// notice they received something. A Rank Up names the rank it makes selectable.
    ///
    /// IMGUI rather than a uGUI patch on purpose: it needs no prefab, no asset, and no knowledge of
    /// the game's UI hierarchy, so it cannot break the game's own menus.
    /// </summary>
    internal static partial class Ui
    {
        internal static readonly Color ItemColor = Theme.Blue;
        internal static readonly Color RankUpColor = Theme.Gold;
        internal static readonly Color GoalColor = Theme.Green;
        internal static readonly Color TrapColor = Theme.Red;

        const int WindowId = 0x434f4d42;
        const int MaxToasts = 6;
        const int MaxRecent = 8;
        const float ToastSeconds = 7f;
        const float AnnounceSeconds = 15f;
        static float ToastHeight { get { return 28f * Theme.Scale; } }
        const KeyCode ToggleKey = KeyCode.F8;

        struct ToastEntry
        {
            internal string Text;
            internal float Expires;
            internal Color Color;

            /// <summary>Measured size at the current scale, or 0 until the first draw measures it.</summary>
            internal float Width;
            internal float Height;

            /// <summary>Stays its full time: newer toasts push out others first (row 111).</summary>
            internal bool Kept;
        }

        static readonly List<ToastEntry> Toasts = new List<ToastEntry>();

        struct Floater
        {
            internal string Text;
            internal Vector2 Origin;
            internal float Born;
        }

        static readonly List<Floater> Floaters = new List<Floater>();
        const float FloaterSeconds = 1.6f;
        const float FloaterRise = 70f;
        static readonly Color LockedColor = Theme.Red;
        static readonly List<string> RecentItems = new List<string>();
        static readonly List<string> RecentChecks = new List<string>();
        const int MaxRecentChecks = 6;

        /// <summary>
        /// One of our checks and what it sent, from the server's item announcement (ApClient). Newest
        /// first; kept for this session only. Also a bottom-left toast, so a check is visible without
        /// opening the window (Alice, 2026-12-12).
        /// </summary>
        internal static void RecordCheck(string location, string item, string receiver, bool toUs, bool progression, bool trap)
        {
            var place = FriendlyLocation(location);
            var what = toUs ? "your " + item : receiver + "'s " + item;
            var outcome = Paint(trap ? "Trap: " + what : what, trap ? TrapColor : progression ? ItemColor : Theme.Ink, progression || trap);
            RecentChecks.Insert(0, place + "   " + outcome);
            while (RecentChecks.Count > MaxRecentChecks) RecentChecks.RemoveAt(RecentChecks.Count - 1);

            // The same line as the Summary tab, not an item, so it stays out of Recent items.
            Toast(place + "   " + outcome, Theme.Ink, false);
        }

        // Height 0: GUILayout.Window grows a window to fit its content but never shrinks it, so the
        // height is reset every frame (see Draw) and the window always hugs what it shows.
        static Rect _window = new Rect(24f, 24f, WindowWidth, 0f);
        static float WindowWidth { get { return 340f * Theme.Scale; } }
        static float TabWidth { get { return 440f * Theme.Scale; } }
        static float CollapsedWidth { get { return 300f * Theme.Scale; } }
        static bool _collapsed;
        static int _tab;
        static readonly string[] Tabs = { "Summary", "Checks", "Items", "Bank", "Hints" };
        static GUIStyle _groupStyle;
        static GUIStyle _smallButtonStyle;
        static GUIStyle _buttonTextStyle;
        static GUIStyle _scrollbarStyle;
        static GUIStyle _scrollbarThumbStyle;

        static Color Hex2(Color c)
        {
            return Color.Lerp(c, Color.black, 0.3f);
        }

        static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
        static bool _stylesReady;
        static bool _inputUnavailable;
        static GUIStyle _toastStyle;
        static Texture2D _toastBackground;
        static GUIStyle _windowStyle;
        static GUIStyle _floaterStyle;
        static GUIStyle _textStyle;
        static GUIStyle _headingStyle;
        static GUIStyle _mutedStyle;
        static GUIStyle _smallTagStyle;
        static GUIStyle _searchStyle;
        static GUIStyle _searchPlaceholderStyle;
        static Texture2D _windowBackground;
        static Texture2D _searchBackground;
        static Texture2D _searchFocusBackground;

        static readonly Color GoodColor = Theme.Green;
        static readonly Color WarnColor = Theme.Red;
        static readonly Color MutedColor = Theme.InkMuted;

        internal static void Init()
        {
            Toasts.Clear();
            RecentItems.Clear();
            _collapsed = false;
        }

        /// <summary>Announce an item. Every received item must go through here (DESIGN 16.2).</summary>
        internal static void Toast(string text, Color color)
        {
            Toast(text, color, true);
        }

        /// <summary>An item toast; Recent items also says where it came from (Alice, row 87).</summary>
        internal static void Toast(string text, Color color, string source)
        {
            Toast(text, color, true);
            if (string.IsNullOrEmpty(source) || RecentItems.Count == 0) return;
            if (source.StartsWith("your ", StringComparison.Ordinal)) source = "your " + FriendlyLocation(source.Substring(5));
            RecentItems[0] = RecentItems[0] + "   " + Paint("from " + source, MutedColor, false);
        }

        /// <summary>A toast that is not an item, so it stays out of the Recent items list.</summary>
        internal static void Notice(string text, Color color)
        {
            Toast(text, color, false);
        }

        /// <summary>A longer message, such as a rumour: stays up for its full time, however many toasts follow.</summary>
        internal static void Announce(string text, Color color)
        {
            Toast(text, color, false, true);
        }

        static void Toast(string text, Color color, bool recordAsItem, bool kept = false)
        {
            if (string.IsNullOrEmpty(text)) return;

            try
            {
                Toasts.Add(new ToastEntry { Text = text, Expires = Time.unscaledTime + (kept ? AnnounceSeconds : ToastSeconds), Color = color, Kept = kept });
                while (Toasts.Count > MaxToasts)
                {
                    var oldest = Toasts.FindIndex(toast => !toast.Kept);
                    Toasts.RemoveAt(Math.Max(0, oldest));
                }

                if (!recordAsItem) return;
                RecentItems.Insert(0, text);
                while (RecentItems.Count > MaxRecent) RecentItems.RemoveAt(RecentItems.Count - 1);
            }
            catch (Exception e)
            {
                Log.Once("toast:" + e.GetType().Name, "could not queue a toast: " + e.Message);
            }
        }

        internal static void Update()
        {
            if (!_inputUnavailable)
            {
                try
                {
                    if (Input.GetKeyDown(ToggleKey)) _collapsed = !_collapsed;
                }
                catch (Exception)
                {
                    // The project can be configured for the new Input System only, in which case the
                    // legacy Input class throws. The window simply stays open.
                    _inputUnavailable = true;
                    Log.Warn("legacy input is unavailable in this build; the " + ToggleKey +
                             " toggle is disabled and the AP window stays visible.");
                }
            }

            try
            {
                var now = Time.unscaledTime;
                for (var i = Toasts.Count - 1; i >= 0; i--)
                {
                    if (Toasts[i].Expires <= now) Toasts.RemoveAt(i);
                }
            }
            catch (Exception e)
            {
                Log.Once("toast:expire", "could not expire toasts: " + e.Message);
            }
        }

        internal static void Draw()
        {
            EnsureStyles();
            DrawToasts();
            DrawFloaters();

            {
                _window.height = 0f;
                _window = ClampToScreen(GUILayout.Window(WindowId, _window, DrawWindow,
                    "Archipelago", _windowStyle, GUILayout.Width(_collapsed ? CollapsedWidth : (_tab == 0 ? WindowWidth : TabWidth))));
            }
        }

        static string _tooltip;
        static string _hoverText;
        static Vector2 _hoverAt;

        /// <summary>
        /// Show <paramref name="text"/> when the mouse is over the last layout rect. IMGUI's own tooltip
        /// did not come through the window's scroll view, so rows report their hover here.
        /// </summary>
        static void HoverText(string text)
        {
            if (string.IsNullOrEmpty(text) || Event.current.type != EventType.Repaint) return;
            if (!GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition)) return;
            _hoverText = text;
            _hoverAt = GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
        }

        /// <summary>
        /// Hover text (where a hinted item is), drawn last inside the window beside the mouse. Windows
        /// always cover the main GUI pass, so a tooltip drawn outside would hide behind this one.
        /// </summary>
        static void DrawTooltip()
        {
            if (string.IsNullOrEmpty(_tooltip)) return;
            var content = new GUIContent(_tooltip);
            // Cap the tooltip at the window width so long hint lines wrap, then measure the height at
            // that width (CalcSize alone underestimates wrapped/multi-line height).
            var maxWidth = Mathf.Max(96f, _window.width - 12f);
            var desired = _toastStyle.CalcSize(content).x;
            var lines = _tooltip.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = _toastStyle.CalcSize(new GUIContent(lines[i])).x;
                if (line > desired) desired = line;
            }
            var width = Mathf.Min(desired + 2f, maxWidth);
            var height = _toastStyle.CalcHeight(content, width);
            var mouse = GUIUtility.ScreenToGUIPoint(_hoverAt);
            var rect = new Rect(mouse.x + 18f, mouse.y + 10f, width, height);
            if (rect.xMax > _window.width - 6f) rect.x = Mathf.Max(6f, _window.width - 6f - rect.width);
            if (rect.yMax > _window.height - 6f) rect.y = Mathf.Max(6f, mouse.y - 10f - rect.height);
            GUI.Label(rect, content, _toastStyle);
        }

        /// <summary>
        /// Keep a draggable window grabbable. GUI.DragWindow has no bounds, so a window dragged past
        /// the screen edge stays there and F8 toggles something invisible. At least <c>Grip</c> pixels
        /// of the title bar always stay on screen.
        /// </summary>
        static Rect ClampToScreen(Rect rect)
        {
            const float Grip = 48f;
            rect.x = Mathf.Clamp(rect.x, Grip - rect.width, Screen.width - Grip);
            rect.y = Mathf.Clamp(rect.y, 0f, Screen.height - Grip);
            return rect;
        }

        static void EnsureStyles()
        {
            if (_stylesReady) return;

            // The game's design language (DESIGN 13, row 64): parchment in wood-brown frames.
            var font = Theme.GameFont;
            var TitleBand = (int)(24 * Theme.Scale);

            _toastBackground = Theme.Framed(Theme.Parchment, Theme.Wood, 2);
            _toastStyle = new GUIStyle(GUI.skin.label);
            _toastStyle.normal.background = _toastBackground;
            _toastStyle.border = Theme.Border(2);
            _toastStyle.normal.textColor = Theme.Text(Theme.Ink);
            _toastStyle.fontSize = 14;
            _toastStyle.fontStyle = FontStyle.Bold;
            _toastStyle.richText = true;
            _toastStyle.wordWrap = true;
            _toastStyle.alignment = TextAnchor.MiddleLeft;
            _toastStyle.padding = new RectOffset(10, 10, 2, 2);

            _windowBackground = Theme.Framed(Theme.Parchment, Theme.Wood, 3, TitleBand);
            _windowStyle = new GUIStyle(GUI.skin.window);
            _windowStyle.normal.background = _windowBackground;
            _windowStyle.onNormal.background = _windowBackground;
            _windowStyle.border = Theme.Border(3, TitleBand);
            _windowStyle.normal.textColor = Theme.Text(Theme.Parchment);
            _windowStyle.onNormal.textColor = Theme.Text(Theme.Parchment);
            _windowStyle.fontSize = 15;
            _windowStyle.fontStyle = FontStyle.Bold;
            _windowStyle.alignment = TextAnchor.UpperCenter;
            _windowStyle.padding = new RectOffset(12, 12, TitleBand + 8, 10);
            _windowStyle.contentOffset = new Vector2(0f, -(TitleBand + 3));

            _textStyle = new GUIStyle(GUI.skin.label);
            _textStyle.normal.textColor = Theme.Text(Theme.Ink);
            _textStyle.fontSize = 15;
            _textStyle.richText = true;
            _textStyle.wordWrap = true;
            _textStyle.margin = new RectOffset(0, 0, 2, 2);
            _textStyle.padding = new RectOffset(0, 0, 0, 0);

            _headingStyle = new GUIStyle(_textStyle);
            _headingStyle.fontStyle = FontStyle.Bold;
            _headingStyle.normal.textColor = Theme.Text(Theme.Wood);
            _headingStyle.fontSize = 12;
            _headingStyle.margin = new RectOffset(0, 0, 10, 2);

            _floaterStyle = new GUIStyle(GUI.skin.label);
            _floaterStyle.normal.textColor = Theme.Text(Theme.Red);
            _floaterStyle.fontSize = 16;
            _floaterStyle.fontStyle = FontStyle.Bold;
            _floaterStyle.alignment = TextAnchor.MiddleCenter;

            _groupStyle = new GUIStyle(_textStyle);
            _groupStyle.hover.textColor = Theme.Text(Theme.Green);
            _groupStyle.active.textColor = Theme.Text(Theme.Green);
            _groupStyle.margin = new RectOffset(0, 0, 4, 2);

            // Buttons and tabs as the game draws them (rim, highlight, face, drop shadow): wood when idle,
            // green when chosen. Text and its shadow are drawn by GameButton, not by the style.
            var idle = Theme.GameButton(Theme.Wood, Theme.WoodLight, Theme.WoodDark);
            var hover = Theme.GameButton(Theme.WoodLight, Color.Lerp(Theme.WoodLight, Color.white, 0.2f), Theme.WoodDark);
            var on = Theme.GameButton(Theme.Green, Theme.GreenLight, Theme.WoodDark);
            var onHover = Theme.GameButton(Theme.GreenLight, Color.Lerp(Theme.GreenLight, Color.white, 0.25f), Theme.WoodDark);

            _smallButtonStyle = new GUIStyle(GUI.skin.label);
            _smallButtonStyle.fontStyle = FontStyle.Normal;
            _smallButtonStyle.alignment = TextAnchor.MiddleCenter;
            // Text sits on the face: the bottom padding covers rim and shadow.
            _smallButtonStyle.padding = new RectOffset(10, 10, 4 + Theme.Unit, 4 + (Theme.ShadowArt + 1) * Theme.Unit);
            _smallButtonStyle.margin = new RectOffset(0, 0, 4, 4);
            _smallButtonStyle.border = Theme.ButtonBorder;
            _smallButtonStyle.normal.background = idle;
            _smallButtonStyle.hover.background = hover;
            _smallButtonStyle.active.background = on;
            _smallButtonStyle.onNormal.background = on;
            _smallButtonStyle.onHover.background = onHover;
            _smallButtonStyle.onActive.background = on;
            foreach (var state in new[] { _smallButtonStyle.normal, _smallButtonStyle.hover, _smallButtonStyle.active,
                                          _smallButtonStyle.onNormal, _smallButtonStyle.onHover, _smallButtonStyle.onActive })
            {
                state.textColor = Color.clear;
            }

            // A plain label style for button text: copying the button style also copied its hover and
            // active states (background drawn over the face, text cleared), so a hovered tab lost its label.
            _buttonTextStyle = new GUIStyle(GUI.skin.label);
            _buttonTextStyle.alignment = TextAnchor.MiddleCenter;
            _buttonTextStyle.padding = _smallButtonStyle.padding;
            _buttonTextStyle.normal.textColor = Color.white;

            _scrollbarStyle = new GUIStyle(GUI.skin.verticalScrollbar);
            _scrollbarStyle.name = GUI.skin.verticalScrollbar.name;
            _scrollbarStyle.normal.background = Solid(Theme.ParchmentDark);
            _scrollbarStyle.fixedWidth = 8f;
            _scrollbarStyle.border = new RectOffset(0, 0, 0, 0);
            _scrollbarStyle.margin = new RectOffset(4, 0, 0, 0);
            _scrollbarThumbStyle = new GUIStyle(GUI.skin.verticalScrollbarThumb);
            _scrollbarThumbStyle.normal.background = Solid(Theme.Wood);
            _scrollbarThumbStyle.fixedWidth = 8f;
            _scrollbarThumbStyle.border = new RectOffset(0, 0, 0, 0);

            _mutedStyle = new GUIStyle(_textStyle);
            _mutedStyle.normal.textColor = Theme.Text(MutedColor);
            _mutedStyle.fontSize = 13;

            // Check tags get their own dedicated line and a smaller, quieter size. They remain coloured
            // by tag type but never share a line with the check name itself.
            _smallTagStyle = new GUIStyle(_textStyle);
            _smallTagStyle.normal.textColor = Theme.Text(MutedColor);
            _smallTagStyle.fontSize = 11;
            _smallTagStyle.margin = new RectOffset(0, 0, 0, 0);
            _smallTagStyle.padding = new RectOffset(0, 0, 0, 0);

            // The search field is an inset box: light parchment face with a wood rim, and a green rim
            // while focused, matching the game's buttons and selected tabs.
            var searchFill = Color.Lerp(Theme.Parchment, Color.white, 0.38f);
            _searchBackground = Theme.Framed(searchFill, Theme.Wood, 2);
            _searchFocusBackground = Theme.Framed(searchFill, Theme.Green, 2);
            _searchStyle = new GUIStyle(GUI.skin.textField);
            foreach (var state in new[] { _searchStyle.normal, _searchStyle.hover, _searchStyle.active, _searchStyle.focused })
            {
                state.background = _searchBackground;
                state.textColor = Theme.Text(Theme.Ink);
            }
            _searchStyle.focused.background = _searchFocusBackground;
            _searchStyle.active.background = _searchFocusBackground;
            _searchStyle.fontSize = Theme.FontSize;
            _searchStyle.fontStyle = FontStyle.Bold;
            _searchStyle.alignment = TextAnchor.MiddleLeft;
            _searchStyle.clipping = TextClipping.Clip;
            _searchStyle.wordWrap = false;
            _searchStyle.margin = new RectOffset(0, 0, 0, 0);
            _searchStyle.padding = new RectOffset(12, 12, 4, 4);
            _searchStyle.border = Theme.Border(2);

            _searchPlaceholderStyle = new GUIStyle(_textStyle);
            _searchPlaceholderStyle.normal.textColor = Theme.Text(MutedColor);
            _searchPlaceholderStyle.fontStyle = FontStyle.Normal;
            _searchPlaceholderStyle.alignment = TextAnchor.MiddleLeft;
            _searchPlaceholderStyle.clipping = TextClipping.Clip;
            _searchPlaceholderStyle.wordWrap = false;
            _searchPlaceholderStyle.margin = new RectOffset(0, 0, 0, 0);
            _searchPlaceholderStyle.padding = new RectOffset(12, 12, 4, 4);

            if (font != null)
            {
                // The pixel font only stays crisp at its native size, so every style uses it.
                foreach (var style in new[] { _toastStyle, _windowStyle, _textStyle, _headingStyle, _floaterStyle, _groupStyle, _smallButtonStyle, _buttonTextStyle, _mutedStyle, _smallTagStyle, _searchStyle, _searchPlaceholderStyle })
                {
                    style.font = font;
                    if (style != _smallTagStyle) style.fontSize = Theme.FontSize;
                }
            }

            _stylesReady = true;
        }

        /// <summary>
        /// A dropped reroll/remove gain: a red marker that rises and fades from where the gain came
        /// from (the building or heirloom), or from the cursor when it has no source (milestone
        /// rewards are clicked through, so the cursor is where the player is looking).
        /// </summary>
        internal static void LockedGain(string text, Component source)
        {
            try
            {
                Vector2 origin;
                var camera = Camera.main;
                if (source != null && camera != null)
                {
                    var screen = camera.WorldToScreenPoint(source.transform.position);
                    origin = new Vector2(screen.x, Screen.height - screen.y);
                }
                else
                {
                    var mouse = Input.mousePosition;
                    origin = new Vector2(mouse.x, Screen.height - mouse.y);
                }

                Floaters.Add(new Floater { Text = text, Origin = origin, Born = Time.unscaledTime });
                while (Floaters.Count > 12) Floaters.RemoveAt(0);
            }
            catch (Exception e)
            {
                Log.Once("ui:floater", "could not show the locked-gain marker: " + e.Message);
            }
        }

        static void DrawFloaters()
        {
            if (Floaters.Count == 0) return;

            var now = Time.unscaledTime;
            for (var i = Floaters.Count - 1; i >= 0; i--)
            {
                var floater = Floaters[i];
                var age = (now - floater.Born) / FloaterSeconds;
                if (age >= 1f)
                {
                    Floaters.RemoveAt(i);
                    continue;
                }

                var alpha = age < 0.6f ? 1f : 1f - (age - 0.6f) / 0.4f;
                var rect = new Rect(floater.Origin.x - 90f * Theme.Scale, floater.Origin.y - 20f - age * FloaterRise, 180f * Theme.Scale, ToastHeight);

                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Box(rect, GUIContent.none, _toastStyle);
                GUI.Label(rect, floater.Text, _floaterStyle);
            }
            GUI.color = Color.white;
        }

        static void DrawToasts()
        {
            if (Toasts.Count == 0) return;

            // Parchment slips, nine-sliced by the style, sized to their text: one line if it fits, wrapped
            // and taller if not. The plain text is measured, since colour tags would count as characters.
            var stack = 0f;
            for (var i = 0; i < Toasts.Count; i++)
            {
                var toast = Toasts[i];
                if (toast.Width <= 0f)
                {
                    var plain = new GUIContent(StripTags(toast.Text));
                    var widest = Mathf.Min(760f * Theme.Scale, Screen.width - 48f);
                    toast.Width = Mathf.Clamp(_toastStyle.CalcSize(plain).x + 8f, Mathf.Min(320f * Theme.Scale, widest), widest);
                    toast.Height = Mathf.Max(ToastHeight - 3f, _toastStyle.CalcHeight(plain, toast.Width));
                    Toasts[i] = toast;
                }
                stack += toast.Height + 3f;
            }

            var y = Screen.height - 24f - stack;
            for (var i = 0; i < Toasts.Count; i++)
            {
                var toast = Toasts[i];
                var remaining = toast.Expires - Time.unscaledTime;
                var alpha = remaining < 1f ? Mathf.Clamp01(remaining) : 1f;

                GUI.color = new Color(1f, 1f, 1f, alpha);
                _toastStyle.normal.textColor = Theme.Text(toast.Color);
                GUI.Label(new Rect(24f, y, toast.Width, toast.Height), toast.Text, _toastStyle);
                y += toast.Height + 3f;
            }

            GUI.color = Color.white;
        }

        static string StripTags(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('<') < 0) return text;

            var builder = new StringBuilder(text.Length);
            var inTag = false;
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                if (c == '<') { inTag = true; continue; }
                if (c == '>' && inTag) { inTag = false; continue; }
                if (!inTag) builder.Append(c);
            }
            return builder.ToString();
        }

        static void DrawWindow(int id)
        {
            // Collapse toggle in the title bar's right end, like a window control (F8 does the same).
            var band = (int)(24 * Theme.Scale);
            // Fits inside the title bar, drop shadow included.
            var size = band - 6f;
            if (GameButton(new Rect(_window.width - size - 8f, 2f, size, size), _collapsed ? "+" : "-", false)) _collapsed = !_collapsed;

            var status = ApRuntime.Connected
                ? Paint("Connected", GoodColor, true) + " as " + Bold(Plugin.SlotText)
                : Paint("Offline", WarnColor, true) + "  " + Plugin.ServerText;
            GUILayout.Label(status, _textStyle);

            if (!ApRuntime.Authoritative)
            {
                if (!_collapsed) GUILayout.Label("Not active yet: the game is running vanilla.", _mutedStyle);
                GUI.DragWindow();
                return;
            }

            if (_collapsed)
            {
                GUILayout.Label(GoalLine(), _textStyle);
                if (Filler.TotalBanked > 0) GUILayout.Label("Bank: " + Filler.TotalBanked + " gift(s) to claim", _mutedStyle);
                GUI.DragWindow();
                return;
            }

            if (!ApRuntime.Connected)
            {
                GUILayout.Label(ApRuntime.Status, _textStyle);
                if (!string.IsNullOrEmpty(ApRuntime.LastError) && ApRuntime.Status.IndexOf(ApRuntime.LastError, StringComparison.Ordinal) < 0)
                {
                    GUILayout.Label("last error: " + ApRuntime.LastError, _mutedStyle);
                }
            }

            var banked = Filler.TotalBanked;
            Tabs[3] = banked > 0 ? "Bank (" + banked + ")" : "Bank";
            GUILayout.Space(2f);
            GUILayout.BeginHorizontal();
            for (var t = 0; t < Tabs.Length; t++)
            {
                if (t > 0) GUILayout.Space(6f);
                if (GameButton(Tabs[t], _tab == t, GUILayout.ExpandWidth(true)))
                {
                    _tab = t;
                    _checksScroll = Vector2.zero;
                    _itemsScroll = Vector2.zero;
                }
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(6f);
            if (_tab == 1 || _tab == 2)
            {
                DrawTrackerSearchBar(ref _checksSearch, ref _itemsSearch);
                GUILayout.Space(4f);
            }
            switch (_tab)
            {
                case 1:
                    DrawChecksTab();
                    break;
                case 2:
                    DrawItemsTab();
                    break;
                case 3:
                    DrawBankTab();
                    break;
                case 4:
                    DrawHintsTab();
                    break;
                default:
                    DrawSummaryTab();
                    break;
            }

            if (Event.current.type == EventType.Repaint)
            {
                _tooltip = _hoverText;
                _hoverText = null;
                DrawTooltip();
            }
            GUI.DragWindow();
        }

        static string GoalLine()
        {
            var pairs = Goal.RequiredPairList();
            var pairsDone = 0;
            for (var i = 0; i < pairs.Count; i++)
            {
                if (ApState.IsChecked(pairs[i])) pairsDone++;
            }
            var rankDone = ApState.IsChecked(Goal.MaxRankLocation);
            var line = pairs.Count > 0 ? Progress("Pairs", pairsDone, pairs.Count) + "     " : "";
            return line + "Highest win  " + (rankDone ? Paint(HighestWin(), GoodColor, true) : Bold(HighestWin()));
        }

        /// <summary>"Chancellor (8/10)": how close this seed is to the rank 10 win the goal needs.</summary>
        static string HighestWin()
        {
            var rank = Ids.TopRank;
            while (rank > 0 && !ApState.IsChecked(Ids.Rank(rank))) rank--;
            // Explorer has no check of its own; any pair won says that much.
            if (rank == 0 && !Ids.AllPairs().Exists(ApState.IsChecked)) return "none yet";
            return (Progression.ProgressionRank)rank + " (" + rank + "/10)";
        }

        static void DrawSummaryTab()
        {
            GUILayout.Label("GOAL", _headingStyle);
            GUILayout.Label(GoalLine(), _textStyle);

            GUILayout.Label("PROGRESS", _headingStyle);
            GUILayout.Label(CountProgress("Checks", ApState.CheckedCount, ApState.TotalLocations) +
                            "     " + CountProgress("Items", ApState.ReceivedCount, ApState.TotalItems), _textStyle);

            if (RecentChecks.Count > 0)
            {
                GUILayout.Label("RECENT CHECKS", _headingStyle);
                for (var i = 0; i < RecentChecks.Count; i++) GUILayout.Label(RecentChecks[i], _textStyle);
            }

            if (RecentItems.Count > 0)
            {
                GUILayout.Label("RECENT ITEMS", _headingStyle);
                for (var i = 0; i < RecentItems.Count; i++)
                {
                    GUILayout.Label(Paint(RecentItems[i], ItemColor, false), _textStyle);
                }
            }
        }

        /// <summary>The bank (DESIGN 13, row 63): banked gifts and a Claim button for each kind.</summary>
        static void DrawBankTab()
        {
            var recharge = Filler.RechargeLine();
            if (Filler.TotalBanked == 0)
            {
                GUILayout.Label("No gifts banked.", _mutedStyle);
                GUILayout.Label(recharge, _mutedStyle);
                return;
            }

            GUILayout.Label(recharge, _textStyle);
            var kinds = Filler.AllKinds;
            for (var i = 0; i < kinds.Count; i++)
            {
                var kind = kinds[i];
                var count = Filler.Banked(kind);
                if (count == 0) continue;

                var waiting = Filler.WaitingFor(kind);
                var effect = Filler.Effect(kind);
                var title = Filler.Title(kind) + "  x" + count;
                GUILayout.BeginHorizontal();
                GUILayout.Label((waiting == null ? Bold(title) : Paint(title, MutedColor, true)) +
                                (effect == "" ? "" : "\n" + Paint(effect, MutedColor, false)), _textStyle);
                GUILayout.FlexibleSpace();
                GUI.enabled = waiting == null;
                if (GameButton(waiting == null ? "Claim" : "Waiting", false, GUILayout.Width(84f * Theme.Scale))) Filler.Claim(kind);
                GUI.enabled = true;
                GUILayout.EndHorizontal();
            }
        }

        /// <summary>
        /// A button drawn the game's way: the styled face from <see cref="_smallButtonStyle"/>, then the
        /// label with a one-pixel-art dark drop shadow, then the label in white.
        /// </summary>
        static bool GameButton(string text, bool on, params GUILayoutOption[] options)
        {
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), _smallButtonStyle, options);
            return GameButton(rect, text, on);
        }

        static bool GameButton(Rect rect, string text, bool on)
        {
            var clicked = GUI.Toggle(rect, on, GUIContent.none, _smallButtonStyle) != on;
            // Small buttons (the collapse toggle) are too short for the text padding: centre on the face.
            var small = rect.height < 40f;
            _buttonTextStyle.padding = small
                ? new RectOffset(0, 0, 0, (Theme.ShadowArt + 1) * Theme.Unit)
                : _smallButtonStyle.padding;
            var face = new Rect(rect.x, rect.y, rect.width, rect.height);
            var shadow = new Rect(face.x + Theme.Unit, face.y + Theme.Unit, face.width, face.height);
            var colour = GUI.enabled ? Color.white : new Color(1f, 1f, 1f, 0.45f);
            _buttonTextStyle.normal.textColor = new Color(0.08f, 0.06f, 0.05f, colour.a);
            GUI.Label(shadow, text, _buttonTextStyle);
            _buttonTextStyle.normal.textColor = colour;
            GUI.Label(face, text, _buttonTextStyle);
            return clicked;
        }

        static string Progress(string label, int done, int total)
        {
            var value = done + "/" + total;
            return label + "  " + (total > 0 && done >= total ? Paint(value, GoodColor, true) : Bold(value));
        }

        static string CountProgress(string label, int done, int total)
        {
            return total > 0 ? Progress(label, done, total) : label + "  " + Bold(done.ToString());
        }

        static string Bold(string text)
        {
            return "<b>" + text + "</b>";
        }

        static string Paint(string text, Color color, bool bold)
        {
            var painted = "<color=#" + ColorUtility.ToHtmlStringRGB(Theme.Text(color)) + ">" + text + "</color>";
            return bold ? Bold(painted) : painted;
        }
    }
}
