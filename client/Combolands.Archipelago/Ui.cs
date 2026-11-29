using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// IMGUI overlay: connection state, goal progress and item toasts.
    ///
    /// Deliverable rule from DESIGN 16.2: <b>every</b> item toasts. Silence is how players fail to
    /// notice they received something, and a Rank Up in particular must say that it applies from the
    /// next run, because the current run's difficulty is already fixed.
    ///
    /// IMGUI rather than a uGUI patch on purpose: it needs no prefab, no asset, and no knowledge of
    /// the game's UI hierarchy, so it cannot break the game's own menus.
    /// </summary>
    internal static class Ui
    {
        internal static readonly Color ItemColor = new Color(0.72f, 0.88f, 1f);
        internal static readonly Color RankUpColor = new Color(1f, 0.85f, 0.4f);
        internal static readonly Color GoalColor = new Color(0.55f, 1f, 0.6f);

        const int WindowId = 0x434f4d42;
        const int MaxToasts = 6;
        const int MaxRecent = 8;
        const float ToastSeconds = 7f;
        const float ToastHeight = 24f;
        const KeyCode ToggleKey = KeyCode.F8;

        struct ToastEntry
        {
            internal string Text;
            internal float Expires;
            internal Color Color;
        }

        static readonly List<ToastEntry> Toasts = new List<ToastEntry>();
        static readonly List<string> RecentItems = new List<string>();

        static Rect _window = new Rect(24f, 24f, 460f, 300f);
        static Rect _shopOffer = new Rect(24f, 360f, 300f, 130f);
        const int ShopOfferWindowId = 0x0C0B;
        static bool _visible = true;
        static bool _stylesReady;
        static bool _inputUnavailable;
        static GUIStyle _toastStyle;
        static Texture2D _toastBackground;

        internal static void Init()
        {
            Toasts.Clear();
            RecentItems.Clear();
            _visible = true;
        }

        /// <summary>Announce an item. Every received item must go through here (DESIGN 16.2).</summary>
        internal static void Toast(string text, Color color)
        {
            if (string.IsNullOrEmpty(text)) return;

            try
            {
                Toasts.Add(new ToastEntry { Text = text, Expires = Time.unscaledTime + ToastSeconds, Color = color });
                while (Toasts.Count > MaxToasts) Toasts.RemoveAt(0);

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
                    if (Input.GetKeyDown(ToggleKey)) _visible = !_visible;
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
            DrawShopOffer();

            if (_visible)
            {
                _window = GUILayout.Window(WindowId, _window, DrawWindow, "Combolands Archipelago");
            }
        }

        static void EnsureStyles()
        {
            if (_stylesReady) return;

            _toastBackground = new Texture2D(1, 1);
            _toastBackground.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.72f));
            _toastBackground.Apply();

            _toastStyle = new GUIStyle(GUI.skin.label);
            _toastStyle.normal.textColor = Color.white;
            _toastStyle.fontSize = 14;
            _toastStyle.alignment = TextAnchor.MiddleLeft;
            _toastStyle.padding = new RectOffset(8, 8, 2, 2);

            _stylesReady = true;
        }

        /// <summary>
        /// The shop cache offer. Drawn over the shop rather than injected as a native shop card:
        /// a ShopSingle is bound to a real GameTag and would advertise an item the player does not
        /// receive, which would be a lie on the card. See the README's deviations section.
        /// </summary>
        static void DrawShopOffer()
        {
            try
            {
                if (string.IsNullOrEmpty(Hooks.OfferedCache)) return;
                if (!GameApi.ShopIsShown()) return;

                int gold;
                var hasGold = GameApi.TryGetMoney(out gold);

                _shopOffer = GUILayout.Window(ShopOfferWindowId, _shopOffer, DrawShopOfferWindow,
                    "Archipelago Cache");
            }
            catch (Exception e)
            {
                Hooks.ClearShopOffer();
                Log.Once("ui:shopoffer", "could not draw the cache offer: " + e.Message);
            }
        }

        static void DrawShopOfferWindow(int id)
        {
            GUILayout.Label("A cache from the multiworld.");
            int gold;
            GameApi.TryGetMoney(out gold);
            GUILayout.Label("Price " + Hooks.OfferedCachePrice + " gold   (you have " + gold + ")");
            if (GUILayout.Button("Buy cache"))
            {
                Hooks.BuyOfferedCache();
            }
            GUILayout.Label("Or walk away — it may be offered again.");
            GUI.DragWindow();
        }

        static void DrawToasts()
        {
            if (Toasts.Count == 0) return;

            var y = Screen.height - (24f + Toasts.Count * ToastHeight);
            for (var i = 0; i < Toasts.Count; i++)
            {
                var toast = Toasts[i];
                var remaining = toast.Expires - Time.unscaledTime;
                var alpha = remaining < 1f ? Mathf.Clamp01(remaining) : 1f;

                var rect = new Rect(24f, y, 560f, ToastHeight);
                GUI.color = new Color(toast.Color.r, toast.Color.g, toast.Color.b, alpha);
                GUI.DrawTexture(rect, _toastBackground);

                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(rect, toast.Text, _toastStyle);

                y += ToastHeight;
            }

            GUI.color = Color.white;
        }

        static void DrawWindow(int id)
        {
            GUILayout.Label("Server: " + Plugin.ServerText + "    Slot: " + Plugin.SlotText);
            GUILayout.Label("Status: " + ApRuntime.Status + (ApRuntime.Connected ? " (connected)" : " (offline)"));

            if (ApRuntime.Authoritative)
            {
                GUILayout.Label("Goal: " + Goal.ProgressText());
                GUILayout.Label("Items " + ApState.ReceivedCount +
                                "   Checks " + ApState.CheckedCount +
                                "   Rank Ups " + Grants.RankUps + "/" + Goal.RankUpsRequired);
                GUILayout.Label("Content: " + Grants.BuildingTagCount + " building tags, " +
                                Grants.HeirloomTagCount + " heirloom tags");
                GUILayout.Label(Grants.CounterSummary());
            }
            else
            {
                GUILayout.Label("Not authoritative yet: the game is running vanilla.");
            }

            GUILayout.Label("State file: " + Plugin.StatePath);

            if (RecentItems.Count > 0)
            {
                GUILayout.Space(4f);
                GUILayout.Label("Recent items:");
                for (var i = 0; i < RecentItems.Count; i++) GUILayout.Label("  " + RecentItems[i]);
            }

            GUILayout.Space(4f);
            if (GUILayout.Button("Hide (" + ToggleKey + ")")) _visible = false;

            GUI.DragWindow();
        }
    }
}
