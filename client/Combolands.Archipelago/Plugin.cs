using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Combolands.Archipelago
{
    /// <summary>
    /// Entry point: bind config, load the sidecar, install the patch groups, start the AP session.
    ///
    /// The whole of <see cref="Awake"/> is one guard. An exception escaping Awake is the documented
    /// trap (SCOUTING 5.7) that silently disables every later feature with nothing in the log, so
    /// every group is additionally installed inside its own guard in <see cref="GameApi.PatchGroup"/>.
    /// The worst case here is "AP features are off and the game runs vanilla", never "the game
    /// breaks".
    /// </summary>
    [BepInPlugin(PluginGuid, PluginName, PluginVersion)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string PluginGuid = "ambrose.combolands.archipelago";
        public const string PluginName = "Combolands Archipelago";
        public const string PluginVersion = "0.1.0";

        internal static ApClient Client;

        static ConfigEntry<string> _server;
        static ConfigEntry<string> _slot;
        static ConfigEntry<string> _password;
        // Development aid, off by default: completes the current milestone so the
        // event -> check -> server -> item round trip can be tested without a full run.
        static ConfigEntry<bool> _markProgression;
        static ConfigEntry<KeyCode> _debugMilestoneKey;
        static ConfigEntry<KeyCode> _debugShopKey;
        static ConfigEntry<KeyCode> _debugGoldKey;
        static Harmony _harmony;
        static bool _poolRefreshPending;

        /// <summary>Rebuild the draft pool on the next frame (new content outside the item stream).</summary>
        internal static void RequestPoolRefresh()
        {
            _poolRefreshPending = true;
        }

        internal static string ServerText
        {
            get { return _server == null ? "" : _server.Value; }
        }

        /// <summary>Row 78: mark checks holding progression, a personal spoiler choice (client config, off).</summary>
        internal static bool MarkProgression
        {
            get { return _markProgression != null && _markProgression.Value; }
        }

        internal static string SlotText
        {
            get { return _slot == null ? "" : _slot.Value; }
        }

        internal static string StatePath
        {
            get { return ApState.FilePath; }
        }

        void Awake()
        {
            Log.Init(Logger);

            try
            {
                _server = Config.Bind("connection", "server", "localhost:38281",
                    "Archipelago server: host, host:port, or ws://host:port. The port defaults to 38281.");
                _slot = Config.Bind("connection", "slot", "",
                    "Your player name in the Archipelago room. Leave empty to keep the game fully vanilla.");
                _password = Config.Bind("connection", "password", "",
                    "Room password, if the room has one.");

                _markProgression = Config.Bind("display", "MarkProgressionChecks", false,
                    "Spoiler: mark checks in the AP window that hold someone's progression item (no names). " +
                    "Read when connecting.");

                _debugGoldKey = Config.Bind("diagnostics", "DebugAddGoldKey", KeyCode.None,
                    "Dev only: press to add 100 gold, to test cache purchases.");
                _debugShopKey = Config.Bind("diagnostics", "DebugOpenShopKey", KeyCode.None,
                    "Dev only: press to open the shop, to test the cache offer.");
                _debugMilestoneKey = Config.Bind("diagnostics", "DebugCompleteMilestoneKey", KeyCode.None,
                    "Dev only: press to complete the current milestone, to test the check pipeline.");

                var configuredSlot = _slot.Value == null ? "" : _slot.Value.Trim();

                ApState.Load(configuredSlot);
                Grants.Rebuild();

                if (ApState.ReceivedCount > 0)
                {
                    // A sidecar with items means an AP campaign is in progress: own the predicates
                    // immediately, so the player's unlocks are there whether or not the server is up.
                    ApRuntime.Authoritative = true;
                    ApRuntime.Status = "loaded " + ApState.ReceivedCount + " item(s) from the sidecar";
                }

                _harmony = new Harmony(PluginGuid);
                Profile.Install(_harmony, configuredSlot);
                UnlockGate.Install(_harmony);
                Hooks.Install(_harmony);
                Achievements.Install(_harmony);
                RerollLock.Install(_harmony);
                Slots.Install(_harmony);
                ShopGate.Install(_harmony);
                ShopCacheCard.Install(_harmony);
                QuestGate.Install(_harmony);
                CouncilGifts.Install(_harmony);
                DraftRoles.Install(_harmony);
                BuildingGate.Install(_harmony);
                GuildLevels.Install(_harmony);
                EndScreen.Install(_harmony);
                ExtraChecks.Install(_harmony);
                MapChecks.Install(_harmony);
                HeirloomChallenges.Install(_harmony);
                ShopChallenges.Install(_harmony);
                ProductionChallenges.Install(_harmony);
                RunProgress.Install(_harmony);
                CouncilRewards.Install(_harmony);
                CheckBadges.Install(_harmony);
                Rumours.Install(_harmony);
                PaintGate.Install(_harmony);

                SceneManager.sceneLoaded += OnSceneLoaded;
                Ui.Init();

                if (configuredSlot.Length == 0)
                {
                    Log.Warn("no Archipelago slot configured in BepInEx/config/" + PluginGuid +
                             ".cfg; the game runs vanilla until one is set.");
                    ApRuntime.Status = "no slot configured";
                }
                else
                {
                    Client = new ApClient(_server.Value, configuredSlot, _password.Value);
                    Client.Start();
                }
            }
            catch (Exception e)
            {
                Log.Error("startup failed; the game keeps running as vanilla: " + e);
            }
        }

        void Update()
        {
            MainThread.Drain();
            PanelLayout.Update();
            ShopCacheCard.Update();
            WinHistory.Update();

            // Coalesced: a login can apply dozens of items in one frame, and the pool only has to be
            // rebuilt once before the next draft.
            if (_poolRefreshPending)
            {
                _poolRefreshPending = false;
                try
                {
                    if (ApRuntime.Authoritative) GameApi.RefreshDraftPool();
                }
                catch (Exception e)
                {
                    Log.Once("pool:refresh", "draft pool refresh failed: " + e.Message);
                }
            }

            try
            {
                var goldKey = _debugGoldKey == null ? KeyCode.None : _debugGoldKey.Value;
                if (goldKey != KeyCode.None && Input.GetKeyDown(goldKey) && ApRuntime.Authoritative)
                {
                    GameApi.AddMoney(100);
                }

                var shopKey = _debugShopKey == null ? KeyCode.None : _debugShopKey.Value;
                if (shopKey != KeyCode.None && Input.GetKeyDown(shopKey) && ApRuntime.Authoritative)
                {
                    GameApi.OpenShop();
                }

                var key = _debugMilestoneKey == null ? KeyCode.None : _debugMilestoneKey.Value;
                if (key != KeyCode.None && Input.GetKeyDown(key) && ApRuntime.Authoritative)
                {
                    Log.Info("diagnostics: completing the current milestone on request.");
                    GameApi.CompleteCurrentMilestone();
                }
            }
            catch (Exception e)
            {
                Log.Once("debug:milestone", "debug milestone key failed: " + e.Message);
            }

            try
            {
                Ui.Update();
            }
            catch (Exception e)
            {
                Log.Once("ui:update", "UI update failed: " + e.Message);
            }
        }

        void OnGUI()
        {
            try
            {
                Ui.Draw();
            }
            catch (Exception e)
            {
                Log.Once("ui:draw", "UI drawing failed: " + e.Message);
            }
        }

        void OnDestroy()
        {
            try
            {
                SceneManager.sceneLoaded -= OnSceneLoaded;
                if (Client != null) Client.Stop();

                // Patches are held by the Type they were applied to and every patch method is static,
                // so there is no instance state to tear down. Unpatching by id keeps a script-engine
                // reload clean; it is a no-op on a normal shutdown.
                if (_harmony != null) _harmony.UnpatchSelf();
            }
            catch (Exception e)
            {
                Log.Warn("shutdown cleanup failed: " + e.Message);
            }
            finally
            {
                Client = null;
                _harmony = null;
            }
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                // The game rebuilds its behaviour dictionaries and its scene singletons on every
                // scene load (SCOUTING trap 1), so drop anything cached per scene.
                GameApi.InvalidateSceneCache();
                Grants.InvalidateTagCache();
                Hooks.OnSceneChanged();
                Achievements.OnSceneChanged();

                if (ApRuntime.Authoritative)
                {
                    Grants.Rebuild();
                    GameApi.RefreshDraftPool();
                }

                Log.Debug("scene loaded: " + scene.name + " (" + mode + ").");
            }
            catch (Exception e)
            {
                Log.Error("scene change handling failed: " + e);
            }
        }

        // ---- called on the Unity main thread from the AP worker ----

        internal static void OnConnected(SlotData slotData)
        {
            try
            {
                ApRuntime.Authoritative = true;
                ApState.StreamPosition = 0;

                if (slotData != null && slotData.SeededGuilds != null && slotData.SeededGuilds.Count > 0)
                {
                    Grants.SetSeededGuilds(slotData.SeededGuilds);
                }

                if (slotData != null)
                {
                    ApState.Data.BuildingTierSeed = slotData.BuildingTierSeed;
                    ApState.Data.Rumours = slotData.Rumours ?? new List<RumourData>();
                    ApState.Data.CouncilOrder = slotData.CouncilOrder ?? new List<string>();
                    ApState.Data.CouncilPackSteps = slotData.CouncilPackSteps ?? new List<int>();
                    ApState.Data.CouncilChainCopies = Math.Max(0, slotData.CouncilChainCopies);
                    ApState.Data.PaintUnlockCopies = Math.Max(0, slotData.PaintUnlockCopies);
                    ApState.Data.ShopCacheCount = Math.Max(0, slotData.ShopCacheCount);
                    ApState.Data.CouncilRewardCount = Math.Max(0, slotData.CouncilRewardCount);
                    ApState.Data.BankRechargeWins = Math.Max(0, slotData.BankRechargeWins);
                    ApState.Data.RumourRate = slotData.RumourRate;
                    ApState.Save();
                }

                if (slotData != null && slotData.GuildSteps != null)
                {
                    List<string> steps;
                    if (slotData.GuildSteps.TryGetValue("major", out steps) && steps != null) ApState.Data.GuildSteps = steps;
                    if (slotData.GuildSteps.TryGetValue("neutral", out steps) && steps != null) ApState.Data.NeutralSteps = steps;
                    ApState.Save();
                }

                if (slotData != null && slotData.FreeMechanics != null)
                {
                    Grants.SetFreeMechanics(slotData.FreeMechanics);
                }

                if (slotData != null && slotData.SeededCouncillors != null)
                {
                    Grants.SetSeededCouncillors(slotData.SeededCouncillors);
                }

                Goal.Configure(slotData);

                Grants.InvalidateTagCache();
                Grants.Rebuild();
                GameApi.RefreshDraftPool();

                Hooks.ReconcileWinMilestones();
                WinHistory.OnConnected();
                GuildLevels.SyncAll();

                // Re-send everything already recorded: the server de-duplicates, so this is both the
                // "unacknowledged tail" retry and a cheap reconciliation (DESIGN 16.3). Ids this seed does
                // not have are skipped here too, so a stale sidecar cannot replay them forever (row 97).
                var client = Client;
                if (client != null)
                {
                    var checkedLocations = ApState.Data.Checked;
                    for (var i = 0; i < checkedLocations.Count; i++)
                    {
                        var location = checkedLocations[i];
                        if (ApState.CatalogueKnown && !ApState.InSeed(location)) continue;
                        client.QueueCheck(location);
                    }
                }

                Goal.Evaluate();
            }
            catch (Exception e)
            {
                Log.Error("post-connect reconciliation failed: " + e);
            }
        }

        internal static void OnDisconnected()
        {
            ApRuntime.Status = "disconnected - reconnecting in the background";
            Log.Info("disconnected from Archipelago; items already received still apply and queued checks " +
                     "are re-sent on reconnect.");
        }

        /// <summary>
        /// One item from the server item stream, in order. <see cref="ApState.AppendServerItem"/>
        /// drops items already applied on an earlier connection, so reconnecting is idempotent.
        /// </summary>
        internal static void OnServerItem(string item, string source = null, bool trap = false)
        {
            try
            {
                if (!ApState.AppendServerItem(item)) return;

                var contentChanged = Grants.Rebuild();
                Log.Info("item: " + item);

                var isRankUp = string.Equals(item, Grants.RankUp, StringComparison.Ordinal);
                Ui.Toast((trap ? "Trap: " : "") + Grants.Describe(item), trap ? Ui.TrapColor : isRankUp ? Ui.RankUpColor : Ui.ItemColor, source);

                // The pool must see new content on the next draft (DESIGN 16.2); Update() does the
                // rebuild once per frame so a replay of forty items is one refresh, not forty.
                if (contentChanged) _poolRefreshPending = true;

                Slots.OnSlotItem(item);
                RerollLock.OnItem(item);
                if (string.Equals(item, Rumours.Item, StringComparison.Ordinal)) Rumours.OnGift();
                GuildLevels.SyncAll();
            }
            catch (Exception e)
            {
                Log.Error("could not apply item '" + item + "': " + e);
            }
        }
    }

    /// <summary>
    /// BepInEx logger plus a once-per-key variant: several of these messages are on paths that run
    /// per-predicate-call, and an unthrottled warning there would fill the log in seconds.
    /// </summary>
    internal static class Log
    {
        static readonly HashSet<string> OnceKeys = new HashSet<string>(StringComparer.Ordinal);
        static readonly object OnceLock = new object();
        static ManualLogSource _source;

        internal static void Init(ManualLogSource source)
        {
            _source = source;
        }

        internal static void Info(string message)
        {
            if (_source != null) _source.LogInfo(message);
        }

        internal static void Debug(string message)
        {
            if (_source != null) _source.LogDebug(message);
        }

        internal static void Warn(string message)
        {
            if (_source != null) _source.LogWarning(message);
        }

        internal static void Error(string message)
        {
            if (_source != null) _source.LogError(message);
        }

        /// <summary>Something is wrong: warn, once per key.</summary>
        internal static void Once(string key, string message)
        {
            if (First(key)) Warn(message);
        }

        /// <summary>Routine, but worth one line: what the client read or decided.</summary>
        internal static void InfoOnce(string key, string message)
        {
            if (First(key)) Info(message);
        }

        static bool First(string key)
        {
            lock (OnceLock) return OnceKeys.Add(key);
        }
    }

    /// <summary>
    /// The only bridge from the AP worker thread to Unity. Nothing on the worker touches game state
    /// directly; it posts here and the main thread applies it in <c>Update</c>, which is what keeps
    /// the main thread unblocked and the game-object access legal.
    /// </summary>
    internal static class MainThread
    {
        static readonly ConcurrentQueue<Action> Queue = new ConcurrentQueue<Action>();

        internal static void Post(Action action)
        {
            if (action != null) Queue.Enqueue(action);
        }

        internal static void Drain()
        {
            Action action;
            while (Queue.TryDequeue(out action))
            {
                try
                {
                    action();
                }
                catch (Exception e)
                {
                    Log.Error("queued AP action failed: " + e);
                }
            }
        }
    }
}
