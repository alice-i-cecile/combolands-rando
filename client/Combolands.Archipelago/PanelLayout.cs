using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Resizes the heirloom and consumables panels when an item adds a slot or a button mid-run.
    ///
    /// Both panels are size fitters inside size fitters (slots, then their group, then the frame), and a
    /// layout pass reads a child's size before that child has been resized, so each pass only fixes one
    /// level. Vanilla asks for a pass or two after a short delay, and asks for none at all while the panel
    /// is inactive. Here every level is rebuilt innermost first, twice: now and again shortly after, once
    /// the new slot or button has settled, and a hidden panel is done when it next appears.
    /// </summary>
    internal static class PanelLayout
    {
        const float SettleSeconds = 0.6f;

        sealed class Pending
        {
            internal bool First = true;
            internal float SettleAt;
        }

        static readonly Dictionary<string, Pending> Waiting = new Dictionary<string, Pending>(StringComparer.Ordinal);

        internal static void Refresh(string panelType)
        {
            Waiting[panelType] = new Pending { SettleAt = Time.unscaledTime + SettleSeconds };
        }

        /// <summary>Called every frame; does nothing unless a panel is waiting.</summary>
        internal static void Update()
        {
            if (Waiting.Count == 0) return;
            foreach (var panelType in new List<string>(Waiting.Keys))
            {
                try
                {
                    var panel = GameApi.FindSingleton(panelType) as Component;
                    if (panel == null)
                    {
                        // Left the run: the next one builds its panel at the right size.
                        Waiting.Remove(panelType);
                        continue;
                    }
                    if (!panel.gameObject.activeInHierarchy) continue;

                    var pending = Waiting[panelType];
                    if (!pending.First && Time.unscaledTime < pending.SettleAt) continue;

                    var root = panel.transform as RectTransform;
                    var before = root == null ? 0f : root.rect.height;
                    Rebuild(panel);
                    if (root != null && !Mathf.Approximately(before, root.rect.height))
                    {
                        Log.Info("layout: " + panelType + " height " + before.ToString("0") + " -> " + root.rect.height.ToString("0") + ".");
                    }

                    if (pending.First) pending.First = false;
                    else Waiting.Remove(panelType);
                }
                catch (Exception e)
                {
                    Waiting.Remove(panelType);
                    Log.Once("layout:" + panelType, "could not resize " + panelType + ": " + e.Message);
                }
            }
        }

        static void Rebuild(Component panel)
        {
            var groups = new List<RectTransform>();
            foreach (var group in panel.GetComponentsInChildren<LayoutGroup>(false))
            {
                var rect = group.transform as RectTransform;
                if (rect != null) groups.Add(rect);
            }
            groups.Sort((a, b) => Depth(b).CompareTo(Depth(a)));
            for (var i = 0; i < groups.Count; i++) LayoutRebuilder.ForceRebuildLayoutImmediate(groups[i]);
        }

        static int Depth(Transform transform)
        {
            var depth = 0;
            for (var at = transform; at != null; at = at.parent) depth++;
            return depth;
        }
    }
}
