using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using Archipelago.MultiClient.Net;
using Archipelago.MultiClient.Net.Enums;
using Archipelago.MultiClient.Net.MessageLog.Messages;
using Archipelago.MultiClient.Net.Models;
using Newtonsoft.Json;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The subset of <c>slot_data</c> this client uses (DESIGN 11.5). Every field is optional: a
    /// missing or older slot_data means "fall back to the design defaults", never "refuse to play".
    /// </summary>
    internal sealed class SlotData
    {
        [JsonProperty("protocol")] public int Protocol { get; set; }

        [JsonProperty("game_build")] public string GameBuild { get; set; }

        [JsonProperty("goal")] public string GoalKind { get; set; }

        [JsonProperty("required_pairs")] public List<string> RequiredPairs { get; set; }

        [JsonProperty("seeded_guilds")] public List<string> SeededGuilds { get; set; }

        [JsonProperty("rank_ups_required")] public int RankUpsRequired { get; set; }

        /// <summary>Mechanics no item in this seed grants; available from the start.</summary>
        [JsonProperty("free_mechanics")] public List<string> FreeMechanics { get; set; }

        /// <summary>Councillors unlocked from the start of this seed.</summary>
        [JsonProperty("seeded_councillors")] public List<string> SeededCouncillors { get; set; }

        /// <summary>Every item this slot can receive, with counts (for the item tracker).</summary>
        [JsonProperty("item_pool")] public Dictionary<string, int> ItemPool { get; set; }

        /// <summary>Seed for the building-tier shuffle; 0 (or absent) means vanilla tiers.</summary>
        [JsonProperty("building_tier_seed")] public uint BuildingTierSeed { get; set; }

        /// <summary>Council rumours in reveal order (DESIGN 13, row 77); absent from older worlds.</summary>
        [JsonProperty("rumours")] public List<RumourData> Rumours { get; set; }

        /// <summary>The order councillors join through the Progressive Council (row 86); absent before it.</summary>
        [JsonProperty("council_order")] public List<string> CouncilOrder { get; set; }

        /// <summary>Which copies of that chain are favour packs: Small, then Big (row 109).</summary>
        [JsonProperty("council_pack_steps")] public List<int> CouncilPackSteps { get; set; }

        /// <summary>Unlock copies of Progressive Council; later copies bank Council Votes (row 148). 0: older seed.</summary>
        [JsonProperty("council_chain_copies")] public int CouncilChainCopies { get; set; }

        /// <summary>Unlock copies of Progressive Paints; later copies bank Free Paint gifts (row 149). 0: older seed.</summary>
        [JsonProperty("paint_unlock_copies")] public int PaintUnlockCopies { get; set; }

        /// <summary>Active Shop Cache checks (row 152); 0 in old seeds: 10.</summary>
        [JsonProperty("shop_cache_count")] public int ShopCacheCount { get; set; }

        /// <summary>Active Council Reward checks (row 152); 0 in old seeds: 20.</summary>
        [JsonProperty("council_reward_count")] public int CouncilRewardCount { get; set; }

        /// <summary>Internal -> readable item and location names (row 88); absent before it.</summary>
        [JsonProperty("display_names")] public Dictionary<string, Dictionary<string, string>> DisplayNames { get; set; }

        /// <summary>Claimed bank gifts come back every this many wins (row 89); 0 or absent: never.</summary>
        [JsonProperty("bank_recharge_wins")] public int BankRechargeWins { get; set; }

        /// <summary>Row 96: "off", "sparse", "normal" or "generous"; absent in older seeds.</summary>
        [JsonProperty("rumour_rate")] public string RumourRate { get; set; }

        /// <summary>Step order of the progressive guild items: "major" and "neutral".</summary>
        [JsonProperty("guild_steps")] public Dictionary<string, List<string>> GuildSteps { get; set; }
    }

    /// <summary>
    /// Goal progress. The client only *displays* this and tells the server when it is done; the
    /// authoritative completion condition lives on the world's side (DESIGN 11.7).
    /// </summary>
    internal static class Goal
    {
        internal const string MaxRankLocation = "Rank.10";
        const int ExpectedProtocol = 1;

        internal static string Kind = "pairs";
        internal static int RankUpsRequired = 10;

        static readonly List<string> RequiredPairs = new List<string>();
        static bool _reported;

        internal static void Configure(SlotData data)
        {
            _reported = false;
            RequiredPairs.Clear();
            Kind = "pairs";
            RankUpsRequired = 10;

            if (data == null)
            {
                Log.Warn("no slot_data from the server; assuming the design defaults (goal=pairs, all 21 pairs, 9 Rank Ups).");
                return;
            }

            if (data.Protocol != 0 && data.Protocol != ExpectedProtocol)
            {
                Log.Warn("slot_data protocol is " + data.Protocol + ", this client speaks " + ExpectedProtocol +
                         "; progress may not line up. Update the client and the world together.");
            }

            if (!string.IsNullOrEmpty(data.GameBuild))
            {
                try
                {
                    var unityVersion = UnityEngine.Application.unityVersion;
                    if (!string.IsNullOrEmpty(unityVersion) &&
                        data.GameBuild.IndexOf(unityVersion, StringComparison.Ordinal) < 0)
                    {
                        Log.Warn("seed was generated for Combolands build '" + data.GameBuild + "' but this game is Unity '" +
                                 unityVersion + "'. Item and location ids are string-keyed, so this is a warning, not a failure.");
                    }
                }
                catch (Exception)
                {
                    // Application is unavailable during shutdown; nothing to report.
                }
            }

            if (!string.IsNullOrEmpty(data.GoalKind)) Kind = data.GoalKind;
            if (data.RankUpsRequired > 0) RankUpsRequired = data.RankUpsRequired;

            if (data.RequiredPairs != null)
            {
                foreach (var pair in data.RequiredPairs)
                {
                    if (!string.IsNullOrEmpty(pair)) RequiredPairs.Add(pair);
                }
            }

            Log.Info("goal: " + Kind + ", " + RequiredPairList().Count + " required pair(s), " + RankUpsRequired + " Rank Up(s).");
            Evaluate();
        }

        internal static List<string> RequiredPairList()
        {
            // A rank10 seed legitimately sends an empty list: no pairs are required. Falling back to
            // "all 21" there was a real bug — the window read "pairs 0/21" on a rank10 goal, and
            // IsComplete() would have demanded all 21 pairs before reporting the goal.
            if (string.Equals(Kind, "rank10", StringComparison.Ordinal)) return new List<string>();
            return RequiredPairs.Count > 0 ? RequiredPairs : Ids.AllPairs();
        }

        internal static bool IsComplete()
        {
            if (!ApState.IsChecked(MaxRankLocation)) return false;
            if (string.Equals(Kind, "rank10", StringComparison.Ordinal)) return true;

            var pairs = RequiredPairList();
            for (var i = 0; i < pairs.Count; i++)
            {
                if (!ApState.IsChecked(pairs[i])) return false;
            }
            return true;
        }

        internal static string ProgressText()
        {
            var pairs = RequiredPairList();
            var done = 0;
            for (var i = 0; i < pairs.Count; i++)
            {
                if (ApState.IsChecked(pairs[i])) done++;
            }

            return Kind + " · rank 10 " + (ApState.IsChecked(MaxRankLocation) ? "done" : "—") +
                   " · pairs " + done + "/" + pairs.Count;
        }

        /// <summary>Called after every check; reports completion to the server once.</summary>
        internal static void Evaluate()
        {
            if (_reported || !IsComplete()) return;

            _reported = true;
            Log.Info("goal complete (" + ProgressText() + ").");
            Ui.Toast("Goal complete — " + ProgressText(), Ui.GoalColor);

            var client = Plugin.Client;
            if (client != null) client.ReportGoal();
        }
    }

    /// <summary>
    /// Archipelago session, owned by a background thread.
    ///
    /// Rules this class exists to enforce (DESIGN 16.1):
    ///   * the Unity main thread never blocks on the network: connecting, polling and sending all
    ///     happen on a worker thread, and every game-side effect is posted back through
    ///     <see cref="MainThread"/>;
    ///   * no exception escapes into Unity or into a Harmony patch;
    ///   * an unreachable server looks like "offline", never like an error dialog.
    /// </summary>
    internal sealed class ApClient
    {
        readonly string _host;
        readonly string _slot;
        readonly string _password;

        readonly ConcurrentQueue<string> _outbox = new ConcurrentQueue<string>();
        readonly ConcurrentQueue<Action<ArchipelagoSession>> _commands = new ConcurrentQueue<Action<ArchipelagoSession>>();
        Thread _worker;
        volatile bool _stopping;
        volatile bool _reportGoal;
        bool _goalSent;
        DateTime _firstUnresolved;

        internal ApClient(string host, string slot, string password)
        {
            _host = host;
            _slot = slot;
            _password = password;
        }

        internal void Start()
        {
            if (_worker != null) return;

            try
            {
                // Unity's Mono can predate TLS 1.2 in its default protocol list; archipelago.gg is https-only.
                ServicePointManager.SecurityProtocol = ServicePointManager.SecurityProtocol | SecurityProtocolType.Tls12;
            }
            catch (Exception)
            {
                // Best effort only; plain ws:// hosts do not care.
            }

            _stopping = false;
            _worker = new Thread(Loop);
            _worker.IsBackground = true;
            _worker.Name = "Combolands.Archipelago";
            _worker.Start();
        }

        internal void Stop()
        {
            _stopping = true;
        }

        /// <summary>Queue a check for sending. Safe to call when disconnected: it stays in the sidecar.</summary>
        internal void QueueCheck(string locationName)
        {
            if (!string.IsNullOrEmpty(locationName)) _outbox.Enqueue(locationName);
        }

        /// <summary>
        /// Ask the server for a hint, exactly as typing <c>!hint item</c> would (DESIGN 13, row 76). The
        /// server reveals every copy for one cost and re-hints are free.
        /// </summary>
        internal void RequestHint(string itemName)
        {
            if (string.IsNullOrEmpty(itemName)) return;
            _commands.Enqueue(session =>
            {
                session.Say("!hint " + Names.DisplayItem(itemName));
                Log.Info("hint requested: " + itemName);
            });
        }

        /// <summary>Re-mark a hint on one of this slot's own items (row 75). The server enforces ownership.</summary>
        internal void SetHintStatus(int findingPlayer, long locationId, HintStatus status)
        {
            _commands.Enqueue(session => session.Hints.UpdateHintStatus(findingPlayer, locationId, status));
        }

        /// <summary>Record a rumour as a real server hint (free; the server skips one it already has).</summary>
        internal void CreateHint(int findingPlayer, long locationId)
        {
            _commands.Enqueue(session => session.Hints.CreateHints(findingPlayer, HintStatus.Unspecified, locationId));
        }

        /// <summary>Record what one of our own locations holds as a server hint, once the player has been shown it (row 139).</summary>
        internal void CreateOwnHint(long locationId)
        {
            _commands.Enqueue(session => session.Hints.CreateHints(session.ConnectionInfo.Slot, HintStatus.Unspecified, locationId));
        }

        internal void ReportGoal()
        {
            _reportGoal = true;
        }

        void Loop()
        {
            var attempt = 0;

            while (!_stopping)
            {
                ArchipelagoSession session = null;
                var loggedIn = false;

                try
                {
                    ApRuntime.Status = "connecting to " + _host;
                    session = ArchipelagoSessionFactory.CreateSession(_host);

                    var result = session.TryConnectAndLogin(
                        GameApi.GameName,
                        _slot,
                        ItemsHandlingFlags.AllItems,
                        version: null,
                        tags: null, // no optional server behaviours advertised; DeathLink is out of v1 scope
                        uuid: null,
                        password: string.IsNullOrEmpty(_password) ? null : _password);

                    var success = result as LoginSuccessful;
                    if (success == null)
                    {
                        var failure = result as LoginFailure;
                        var reason = failure != null && failure.Errors != null && failure.Errors.Length > 0
                            ? string.Join("; ", failure.Errors)
                            : "login refused";
                        ApRuntime.LastError = reason;
                        ApRuntime.Status = "not connected: " + reason;
                        Log.Warn("Archipelago login failed: " + reason);
                    }
                    else
                    {
                        loggedIn = true;
                        attempt = 0;
                        ApRuntime.LastError = null;
                        OnLoggedIn(session, success);
                        Serve(session);
                    }
                }
                catch (Exception e)
                {
                    ApRuntime.LastError = e.Message;
                    ApRuntime.Status = "connection error: " + e.Message;
                    Log.Warn("Archipelago connection error (" + e.GetType().Name + "): " + e.Message);
                }
                finally
                {
                    ApRuntime.Connected = false;
                    try
                    {
                        if (session != null) session.Socket.DisconnectAsync();
                    }
                    catch (Exception)
                    {
                        // Already gone.
                    }

                    if (loggedIn) MainThread.Post(Plugin.OnDisconnected);
                }

                if (_stopping) break;

                attempt = Math.Min(attempt + 1, 6);
                var delay = BackoffSeconds(attempt);
                // archipelago.gg rooms sleep when idle and the first login often times out while one
                // wakes (row 74); say so, and keep the reason on a second line (Ui).
                var waking = ApRuntime.LastError != null &&
                             ApRuntime.LastError.IndexOf("timed out", StringComparison.OrdinalIgnoreCase) >= 0;
                ApRuntime.Status = (waking ? "room may be waking up; retrying in " : "reconnecting in ") + delay + "s";
                Sleep(delay * 1000);
            }
        }

        static int BackoffSeconds(int attempt)
        {
            if (attempt <= 0) return 1;
            return Math.Min(1 << Math.Min(attempt, 6), 60);
        }

        void OnLoggedIn(ArchipelagoSession session, LoginSuccessful login)
        {
            ApRuntime.Connected = true;
            ApRuntime.Status = "connected as " + _slot;
            _goalSent = false;
            _reportGoal = false;
            Log.Info("connected to " + _host + " as '" + _slot + "' (team " + login.Team + ", slot " + login.Slot + ").");

            SlotData slotData = null;
            try
            {
                if (login.SlotData != null && login.SlotData.Count > 0)
                {
                    slotData = JsonConvert.DeserializeObject<SlotData>(JsonConvert.SerializeObject(login.SlotData));
                }
            }
            catch (Exception e)
            {
                Log.Warn("could not parse slot_data (" + e.Message + "); using design defaults.");
            }

            // Readable names first: everything below resolves through them (row 88).
            Names.Load(slotData == null ? null : slotData.DisplayNames);

            // The room's seed, which binds the sidecar to this campaign (row 97). It arrives in the room
            // info packet just after the login reply, so wait briefly instead of binding to nothing.
            string seedName = null;
            for (var waited = 0; waited < 5000; waited += 100)
            {
                try
                {
                    seedName = session.RoomState.Seed;
                }
                catch (Exception e)
                {
                    Log.Once("seedname", "could not read the room seed (" + e.Message + "); this session cannot " +
                                          "tell a resumed seed from a new one.");
                    break;
                }

                if (!string.IsNullOrEmpty(seedName)) break;
                Sleep(100);
            }

            if (string.IsNullOrEmpty(seedName))
            {
                Log.Once("seedname:empty", "the server did not send a room seed; the sidecar cannot be bound to " +
                                            "this campaign, so a later seed on the same slot name is adopted as-is.");
            }
            else
            {
                Log.Info("room seed: " + seedName);
            }

            // The location catalogue, for the check tracker. Names resolve on this thread (the session
            // owns the data package); the sidecar is written on the main thread.
            List<string> allLocations = null;
            List<string> serverChecked = null;
            try
            {
                allLocations = new List<string>();
                foreach (var id in session.Locations.AllLocations)
                {
                    var name = Names.InternalLocation(session.Locations.GetLocationNameFromId(id, GameApi.GameName));
                    if (!string.IsNullOrEmpty(name)) allLocations.Add(name);
                }
                serverChecked = new List<string>();
                foreach (var id in session.Locations.AllLocationsChecked)
                {
                    var name = Names.InternalLocation(session.Locations.GetLocationNameFromId(id, GameApi.GameName));
                    if (!string.IsNullOrEmpty(name)) serverChecked.Add(name);
                }
            }
            catch (Exception e)
            {
                Log.Warn("could not read the location list for the tracker: " + e.Message);
            }

            TrackHints(session, login.Slot);
            WatchOwnChecks(session);
            ScoutOurLocations(session);

            var captured = slotData;
            MainThread.Post(() =>
            {
                // Order matters: bind (or park) the sidecar and take the seed's location list before
                // anything is applied or re-sent (row 97).
                ApState.AdoptSeed(seedName);
                ApState.SetLocationCatalogue(allLocations, serverChecked);
                Plugin.OnConnected(captured);
                if (captured != null)
                {
                    ApState.SetItemPool(captured.ItemPool);
                    Grants.InvalidateTagCache(); // the baseline depends on which unlocks are items
                }
            });
        }

        void Serve(ArchipelagoSession session)
        {
            while (!_stopping && session.Socket.Connected)
            {
                try
                {
                    DrainItems(session);
                    FlushOutbox(session);
                    RunCommands(session);
                    Hints.Points = session.RoomState.HintPoints;
                    Hints.Cost = session.RoomState.HintCost;

                    if (_reportGoal && !_goalSent)
                    {
                        session.SetGoalAchieved();
                        _goalSent = true;
                        Log.Info("reported goal completion to the server.");
                    }
                }
                catch (Exception e)
                {
                    Log.Warn("Archipelago session error (" + e.GetType().Name + "): " + e.Message);
                }

                Sleep(50);
            }

            Log.Info("Archipelago connection closed; retrying in the background.");
        }

        /// <summary>
        /// Move items from the session to the main thread in server order. Order matters: it is how
        /// <see cref="ApState.AppendServerItem"/> knows which items were already applied before a
        /// reconnect. The head of the queue blocks the rest if its name cannot be resolved yet (the
        /// data package may still be arriving), for up to ten seconds.
        /// </summary>
        void DrainItems(ArchipelagoSession session)
        {
            while (session.Items.Any())
            {
                ItemInfo item;
                try
                {
                    item = session.Items.PeekItem();
                }
                catch (Exception)
                {
                    return;
                }
                if (item == null) return;

                var name = Names.InternalItem(ResolveItemName(item));
                if (string.IsNullOrEmpty(name))
                {
                    if (_firstUnresolved == default(DateTime)) _firstUnresolved = DateTime.UtcNow;
                    if ((DateTime.UtcNow - _firstUnresolved).TotalSeconds < 10) return;

                    name = "<unresolved:" + item.ItemId + ">";
                    Log.Once("unresolved:" + item.ItemId, "item id " + item.ItemId + " is missing from the server's " +
                                                          "data package; recording a placeholder so the item stream stays aligned.");
                }
                else
                {
                    _firstUnresolved = default(DateTime);
                }

                try
                {
                    session.Items.DequeueItem();
                }
                catch (Exception)
                {
                    return;
                }

                var captured = name;
                var source = ItemSource(session, item);
                if (item.Player != null && item.LocationId >= 0) Rumours.NoteReceived(item.Player.Slot, item.LocationId);
                var trap = (item.Flags & ItemFlags.Trap) != 0;
                MainThread.Post(() => Plugin.OnServerItem(captured, source, trap));
            }
        }

        /// <summary>
        /// Where a received item came from, for Recent items: "Bob's Lighthouse", "your Win 3 runs",
        /// or "the server" (starting inventory, /send). Resolved here, where the data package lives.
        /// </summary>
        string ItemSource(ArchipelagoSession session, ItemInfo item)
        {
            try
            {
                if (item.LocationId < 0 || item.Player == null || item.Player.Slot == 0) return "the server";
                var location = item.LocationName ?? ("location " + item.LocationId);
                var sender = item.Player.Alias ?? item.Player.Name;
                return sender == _slot ? "your " + Names.InternalLocation(location) : sender + "'s " + location;
            }
            catch (Exception)
            {
                return null;
            }
        }

        static string ResolveItemName(ItemInfo item)
        {
            try
            {
                return item.ItemName;
            }
            catch (Exception)
            {
                return null;
            }
        }

        void RunCommands(ArchipelagoSession session)
        {
            Action<ArchipelagoSession> command;
            while (_commands.TryDequeue(out command))
            {
                try
                {
                    command(session);
                }
                catch (Exception e)
                {
                    Log.Warn("Archipelago command failed (" + e.GetType().Name + "): " + e.Message);
                }
            }
        }

        /// <summary>
        /// Every hint involving this slot, kept current by the server (DESIGN 13, rows 75-76). Names are
        /// resolved here, on the session thread, where the data package lives; the main thread only
        /// ever sees finished <see cref="HintView"/>s.
        /// </summary>
        void TrackHints(ArchipelagoSession session, int mySlot)
        {
            try
            {
                session.Hints.TrackHints(hints =>
                {
                    var views = new List<HintView>();
                    if (hints != null)
                    {
                        foreach (var hint in hints)
                        {
                            try
                            {
                                views.Add(new HintView
                                {
                                    FindingPlayer = hint.FindingPlayer,
                                    LocationId = hint.LocationId,
                                    Finder = PlayerName(session, hint.FindingPlayer),
                                    Receiver = PlayerName(session, hint.ReceivingPlayer),
                                    Item = session.Items.GetItemName(hint.ItemId, GameOf(session, hint.ReceivingPlayer)) ?? ("item " + hint.ItemId),
                                    Location = session.Locations.GetLocationNameFromId(hint.LocationId, GameOf(session, hint.FindingPlayer)) ?? ("location " + hint.LocationId),
                                    Entrance = hint.Entrance,
                                    Found = hint.Found,
                                    Status = hint.Status,
                                    Progression = (hint.ItemFlags & ItemFlags.Advancement) != 0,
                                    Mine = hint.ReceivingPlayer == mySlot,
                                    InMyWorld = hint.FindingPlayer == mySlot,
                                });
                                var view = views[views.Count - 1];
                                view.ItemKey = view.Mine ? Names.InternalItem(view.Item) : view.Item;
                                view.LocationKey = view.InMyWorld ? Names.InternalLocation(view.Location) : view.Location;
                            }
                            catch (Exception e)
                            {
                                Log.Once("hint:resolve:" + hint.LocationId, "could not resolve a hint: " + e.Message);
                            }
                        }
                    }
                    MainThread.Post(() => Hints.Set(views));
                });
            }
            catch (Exception e)
            {
                Log.Warn("could not track hints: " + e.Message);
            }
        }

        /// <summary>
        /// Look up, without creating hints, what our shop caches and council rewards hold (row 138) and, if
        /// opted in, which unchecked locations hold anyone's progression item (row 78). One request for both:
        /// the library keeps a single pending lookup, so a second would replace the first.
        /// </summary>
        static void ScoutOurLocations(ArchipelagoSession session)
        {
            try
            {
                var wanted = new Dictionary<long, string>();
                foreach (var id in session.Locations.AllMissingLocations)
                {
                    var name = Names.InternalLocation(session.Locations.GetLocationNameFromId(id, GameApi.GameName));
                    if (!string.IsNullOrEmpty(name) && (Plugin.MarkProgression || Previews.Wants(name))) wanted[id] = name;
                }
                if (wanted.Count == 0) return;
                var mark = Plugin.MarkProgression;
                session.Locations.ScoutLocationsAsync(HintCreationPolicy.None, new List<long>(wanted.Keys).ToArray()).ContinueWith(task =>
                {
                    if (task.IsFaulted || task.IsCanceled || task.Result == null)
                    {
                        Log.Warn("could not look up our locations; offers will not name their item.");
                        return;
                    }
                    try
                    {
                        var progression = new HashSet<string>(StringComparer.Ordinal);
                        var previews = new Dictionary<string, Preview>(StringComparer.Ordinal);
                        foreach (var pair in task.Result)
                        {
                            string name;
                            if (!wanted.TryGetValue(pair.Key, out name)) continue;
                            var item = pair.Value;
                            if ((item.Flags & ItemFlags.Advancement) != 0) progression.Add(name);
                            if (!Previews.Wants(name)) continue;
                            var mine = item.Player == null || item.Player.Slot == session.ConnectionInfo.Slot;
                            var shown = item.ItemName ?? ("item " + item.ItemId);
                            previews[name] = new Preview
                            {
                                LocationId = pair.Key,
                                Item = Previews.Plain(mine ? Names.Shown(shown) : shown),
                                Receiver = mine ? null : Previews.Plain(item.Player.Alias ?? item.Player.Name),
                            };
                        }
                        MainThread.Post(() =>
                        {
                            Previews.Set(previews);
                            if (mark) Hints.SetProgressionChecks(progression);
                        });
                    }
                    catch (Exception e)
                    {
                        Log.Warn("could not read what our locations hold: " + e.Message);
                    }
                });
            }
            catch (Exception e)
            {
                Log.Warn("could not look up our locations: " + e.Message);
            }
        }

        /// <summary>
        /// The server announces every item a check sends. Keep the ones from our world (not hints, not
        /// admin cheats) for the Summary tab's Recent checks.
        /// </summary>
        static void WatchOwnChecks(ArchipelagoSession session)
        {
            try
            {
                session.MessageLog.OnMessageReceived += message =>
                {
                    try
                    {
                        var send = message as ItemSendLogMessage;
                        if (send == null || send is HintItemSendLogMessage || send is ItemCheatLogMessage) return;
                        if (!send.IsSenderTheActivePlayer || send.Item == null) return;
                        var location = Names.InternalLocation(send.Item.LocationName ?? ("location " + send.Item.LocationId));
                        var item = send.Item.ItemName ?? ("item " + send.Item.ItemId);
                        var receiver = send.Receiver == null ? "someone" : (send.Receiver.Alias ?? send.Receiver.Name);
                        var toUs = send.IsReceiverTheActivePlayer;
                        var progression = (send.Item.Flags & ItemFlags.Advancement) != 0;
                        var trap = (send.Item.Flags & ItemFlags.Trap) != 0;
                        MainThread.Post(() => Ui.RecordCheck(location, item, receiver, toUs, progression, trap));
                    }
                    catch (Exception e)
                    {
                        Log.Once("checks:announce", "could not read an item announcement: " + e.Message);
                    }
                };
            }
            catch (Exception e)
            {
                Log.Warn("could not watch item announcements: " + e.Message);
            }
        }

        static string GameOf(ArchipelagoSession session, int slot)
        {
            var info = session.Players.GetPlayerInfo(slot);
            return info == null ? null : info.Game;
        }

        static string PlayerName(ArchipelagoSession session, int slot)
        {
            var alias = session.Players.GetPlayerAlias(slot);
            return string.IsNullOrEmpty(alias) ? "player " + slot : alias;
        }

        void FlushOutbox(ArchipelagoSession session)
        {
            string location;
            while (_outbox.TryDequeue(out location))
            {
                long id;
                try
                {
                    id = session.Locations.GetLocationIdFromName(GameApi.GameName, Names.DisplayLocation(location));
                }
                catch (Exception e)
                {
                    Log.Once("loc:" + location, "could not look up location '" + location + "': " + e.Message);
                    continue;
                }

                if (id <= 0)
                {
                    Log.Once("loc:" + location,
                        "location '" + location + "' is not in the server's data package for " + GameApi.GameName +
                        "; it stays recorded locally. Check the world version.");
                    continue;
                }

                try
                {
                    session.Locations.CompleteLocationChecks(id);
                    Log.Debug("check sent: " + location);
                }
                catch (Exception e)
                {
                    Log.Warn("could not send check '" + location + "': " + e.Message);
                }
            }
        }

        void Sleep(int milliseconds)
        {
            // Fully qualified: Combolands declares a global `Environment` namespace (Environment.MapController etc.),
            // which shadows System.Environment and makes a bare `Environment.TickCount` fail to compile.
            var deadline = System.Environment.TickCount + milliseconds;
            while (!_stopping && System.Environment.TickCount < deadline) Thread.Sleep(100);
        }
    }
}
