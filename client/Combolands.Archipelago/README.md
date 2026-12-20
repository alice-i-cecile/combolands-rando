# Combolands.Archipelago — BepInEx client

The game-side half of the Combolands Archipelago randomizer: a BepInEx 5 plugin (net472, Mono,
Windows-only) that connects to an Archipelago server, owns the game's unlock predicates so the draft
pool reflects what the multiworld sent, turns one-shot run events into location checks, and shows
item toasts.

`DESIGN.md` in the repository root is the specification. Where this README and DESIGN disagree, the
README is describing what the code actually does and the difference is listed under
[Deviations](#deviations-from-design) — read that section before assuming a design detail is
implemented.

---

## Building

### What you need

1. **.NET SDK 8** (or any SDK that can build `net472`; the reference assemblies come from the
   `Microsoft.NETFramework.ReferenceAssemblies` pack, which the SDK resolves automatically).
2. **A Combolands install with BepInEx 5 (x64) unpacked into it.** BepInEx 5 is not optional: it
   supplies `BepInEx.dll`, `0Harmony.dll` and the plugin loader.
3. **`0Harmony.dll` reachable from your reference folder.** BepInEx keeps it in `BepInEx/core/`, not
   in `Managed/`, so point `COMBOLANDS_MANAGED` at a folder that has both (see below).

### Where `COMBOLANDS_MANAGED` points

The game assemblies are **not** in this repository and never will be — Combolands is a paid game and
anything derived from its binaries is gitignored. The build takes a single property,
`CombolandsManaged`, which falls back to the `COMBOLANDS_MANAGED` environment variable:

```bash
# Windows
set COMBOLANDS_MANAGED=C:\Program Files (x86)\Steam\steamapps\common\Combolands\Combolands_Data\Managed

# Linux / Proton
export COMBOLANDS_MANAGED="$HOME/.steam/steam/steamapps/common/Combolands/Combolands_Data/Managed"
```

That folder must contain, at minimum: `Assembly-CSharp.dll`, the `UnityEngine*.dll` modules,
`BepInEx.dll` and `0Harmony.dll`. If BepInEx lives in `BepInEx/core`, either copy `0Harmony.dll` and
`BepInEx.dll` next to the managed assemblies or override the property directly:

```bash
dotnet build -c Release -p:CombolandsManaged=/somewhere/with/all/the/dlls
```

The build fails early with an actionable message if the property is unset or `Assembly-CSharp.dll` /
`0Harmony.dll` are missing, rather than with a wall of `CS0246`s.

> If your install does not ship `Unity.InputSystem.dll` or `Unity.TextMeshPro.dll`, delete those two
> `<Reference>` items from the `.csproj`: the client does not use either, they are only there so a
> future patch can reference them without touching the project file.

### Build

```bash
cd client/Combolands.Archipelago
dotnet build -c Release
```

Output (`bin/Release/`):

| File | Why |
|---|---|
| `Combolands.Archipelago.dll` | the plugin |
| `Archipelago.MultiClient.Net.dll` | AP session/websocket client (NuGet 6.7.1, targets net45 — no transitive dependencies) |
| `Newtonsoft.Json.dll` | bundled inside that package; used for `slot_data` and the sidecar |

Nothing is copied from `$(CombolandsManaged)`: every game reference is `Private=false`.

### Dev loop

1. Build (above).
2. Copy those three DLLs into `Combolands/BepInEx/plugins/Combolands.Archipelago/` — or set the
   optional deploy property and let MSBuild do it:

   ```bash
   dotnet build -c Release -p:BepInExPlugins="$(dirname "$COMBOLANDS_MANAGED")/../BepInEx/plugins/Combolands.Archipelago"
   ```

3. Launch the game (under Proton on Linux), then read `BepInEx/LogOutput.log`. Every patch group
   logs either `patched: <group>` or a one-line failure; `Log.Debug` lines (scene loads, check
   sends) need `Logging.LogLevels` in `BepInEx/config/BepInEx.cfg` raised to `Debug`.
4. `F8` toggles the AP window. Toasts appear bottom-left: **every item**, and a `Rank Up` toast says
   explicitly that it applies from the next run. **Every check you send also toasts** — the Summary
   tab's line, both halves: what earned it (`Win with Marine + Martial`) and what it sent
   (`Rats' Progressive Greek Fire`), the outcome painted blue when it is progression (row 99).

There is no hot reload: BepInEx 5 loads plugins at startup only, so a code change means rebuild →
relaunch.

---

## Configuration

`BepInEx/config/ambrose.combolands.archipelago.cfg`, section `[connection]`:

| Key | Default | Meaning |
|---|---|---|
| `server` | `localhost:38281` | `host`, `host:port`, or `ws://host:port`. Port defaults to 38281. `wss://` is supported; TLS 1.2 is force-enabled for Unity's Mono. |
| `slot` | *(empty)* | Your player name in the room. **Empty disables AP entirely**: no connection, no patches doing anything, the game is vanilla. |
| `password` | *(empty)* | Room password, if any. |
| `MarkProgressionChecks` | `false` | `[display]`. Opt-in spoiler: mark checks holding anyone's progression item. |

Changes take effect on the next launch.

## Runtime behaviour

- **Offline is a supported state.** If the server is unreachable the client retries in the background
  with exponential backoff (2s → 60s) and never shows a dialog or blocks the main thread. All network
  work happens on a worker thread; every game-side effect is posted to the Unity main thread.
- **`Authoritative` switch.** The unlock patches are inert until either (a) a successful login happens
  or (b) the sidecar already holds received items. Until then the game is byte-for-byte vanilla, so a
  player who never sets up a room is unaffected.
- **Sidecar, never the save.** AP state lives in `ap_state.json`, in the same directory as
  `Unlocks.save` (found by searching `Application.persistentDataPath`, two levels deep). `Unlocks.save`
  is never written by this plugin, and vanilla progression is suppressed while AP is authoritative
  (DESIGN 11.4), so an AP playthrough does not advance the vanilla profile.
- **`Received` is the only truth.** Every grant is recomputed from that list on load. Deleting the
  file resets the campaign; pointing the client at a different slot moves the old file aside to
  `ap_state.<old-slot>.json` instead of inheriting its unlocks.
- **A sidecar belongs to one slot *and one seed*.** The room's seed (from the server's room state) is
  stored as `Seed` when the file is first bound. A different seed parks the sidecar as
  `ap_state.<slot>.<old-seed>.json` and starts clean, before any item or check is applied — slot names
  are reused across campaigns, so they cannot carry this information alone (DESIGN 13, row 97). Seed
  identity is bound at connect, so a sidecar written before row 97 has an empty `Seed` and is adopted
  as-is; delete it if you are unsure which seed it came from.
- **Checks persist before they are sent**, and the whole `Checked` list is re-sent on every reconnect.
  The server de-duplicates, so this is both the "unacknowledged tail" retry and free reconciliation.
  Ids the room's data package does not know — retired ones such as `Wins.N` (row 90), or a location
  from another seed — are pruned from `Checked` when the catalogue arrives, so they are never replayed
  and never show as phantom ticks in the Checks tab.
- **Items apply immediately except `Rank Up`**, which can only take effect at the next run because the
  current run's difficulty is fixed. Content grants (`Guild.*`, `Buildings.*`, `Heirlooms.*`,
  `Councillor.*`, `Mechanic.*`) trigger `BuildingPool.RefreshPool()` so the draft pool sees them at the
  next draft.
- **Goal** progress comes from `slot_data` (`goal`, `required_pairs`) and is displayed; the
  authoritative completion condition is the world's (DESIGN 11.7). The client only calls
  `SetGoalAchieved` when `Rank.10` plus every required pair is checked.

## Files

| File | Role |
|---|---|
| `Plugin.cs` | `BaseUnityPlugin`, config, startup guards, scene handling, main-thread pump, `Log`, `MainThread` |
| `GameApi.cs` | **the symbol table**: every game type/method/member this client touches, plus runtime resolution, guild-track lookup and pool refresh |
| `ApClient.cs` | AP session on a worker thread, backoff, item stream, check outbox, `slot_data`, goal reporting |
| `ApState.cs` | sidecar JSON (`Received`/`Checked`/`SeededGuilds`), `ApRuntime` flags |
| `Grants.cs` | item id → effect, and every derived unlock set recomputed from `Received` |
| `UnlockGate.cs` | the six unlock predicates + the five suppressed vanilla progression mutators + the rank ladder |
| `Hooks.cs` | location ids, per-run state, event → check patches |
| `Achievements.cs` | neuters `AchievementsHandler` |
| `Ui.cs` | IMGUI window (collapsible, Summary/Checks/Items/Bank/Hints tabs), toasts and notices, locked-gain markers |
| `Theme.cs` | the game's palette, framed textures and font lookup for the AP window |
| `UiTracker.cs` | the Checks and Items tabs: what remains, grouped |
| `Profile.cs` | per-slot fresh game profile (`archipelago/<slot>/`), tutorial skipped, runs started at 5 |
| `RerollLock.cs` | rerolls, removes and shop Refresh locked until found; offers hidden or swapped for gold |
| `ShopGate.cs` | pack gate (mechanics + progressive blueprint/heirloom tiers), shop size from shop-slot items, empty-bag safety net |
| `Slots.cs` | heirloom and consumable slots start at 1 and grow with Slot items |
| `TierShuffle.cs` | the deterministic deal behind `shuffle_building_tiers` |
| `PaintGate.cs` | one Paint unlock: paints stripped from the supply pool while locked; Red/Green also need Removes/Rerolls |
| `ExtraChecks.cs` | Endless depth, Temple, collections, gold hoards, Arcane/Rogues, councillor top tiers |
| `Filler.cs` | filler items and the bank: gifts wait until claimed, counted so none is lost or doubled |
| `QuestGate.cs` | council requests only offer types whose mechanic is held |
| `CouncilGifts.cs` | councillor heirloom rewards become 10 gold while Heirlooms is locked |
| `DraftRoles.cs` | tier shuffle: Starter/Secondary draft roles follow the dealt starting set |
| `GuildLevels.cs` | guild levels and unlocked flags follow AP progress (milestone ban bonuses, screens) |
| `EndScreen.cs` | end-of-run guild screens: "Find X in the multiworld", next step instead of XP |
| `Hints.cs` | every hint involving this slot, resolved names, priority notices, opt-in progression markers |
| `UiHints.cs` | the Hints tab: your items, wanted from you, found; status re-marking |
| `Previews.cs` | the items behind shop caches and council rewards, and their hints once seen |
| `CouncilRewards.cs` | hard requests that pay an Archipelago item on top of the vote |
| `ShopCacheCard.cs` | shop caches as a shop card |
| `CheckBadges.cs` | the icon on guilds, requests and councillors whose check is still to be had |
| `WinHistory.cs` | saves the game's record of wins and matches it to the seed |
| `PanelLayout.cs` | resizes the heirloom and consumables panels when a slot or button appears |
| `Rumours.cs` | Council rumours from `slot_data`, revealed by council requests and Rumour gifts |

`GameApi.cs` exists so that porting to a game update is one diff against one file: no other file
names a game symbol by string. The single compile-time game type in the whole plugin is
`Progression.ProgressionRank`, in `UnlockGate`, because a `[HarmonyPostfix]` that replaces an enum
return needs that enum as a `ref` parameter.

---

## Verified API vs. still-unverified

The client resolves game symbols by name at runtime, so a renamed symbol costs one feature and one log
line, never a build failure. The table below says what has been checked against a decompile and what
has not. **Anything in the "unverified" column is a candidate for the first in-game test.**

### Verified against the assembly

| Symbol | Shape |
|---|---|
| `Progression.UnlockStateController` | `bool IsBuildingUnlocked(GameTag)`, `IsHeirloomUnlocked(GameTag)`, `IsCharacterUnlocked(CouncilCharacter)`, `IsMechanicUnlocked(GameMechanicUnlock)`, `IsGuildUnlocked(GamePieceCategory)`, `IsGameTagUnlocked(GameTag)`; plus `AddXp(GamePieceCategory,int)`, `AddUnlockValue(GamePieceCategory,int)`, `AddAccumulatedUnlockProgress(GamePieceCategory)`, `GetUnlockConfigForGuild(GamePieceCategory)` |
| `Entities.GamePieceCategory` | the guild type — there is no `Guild` enum. `ToString()` gives `"Agricultural"`, `"Civic"`, …, `"Arcane"`, `"Rogues"`, `"Neutral"`. Ids are sparse (`Agricultural=3`), which is why nothing here keys on them. |
| `Progression.VictoriesState.AddVictory` | `void AddVictory(GamePieceCategory guildA, GamePieceCategory guildB, ProgressionRank rank)`, guilds in **play** order, so `Ids.Pair` sorts them. |
| `Progression.VictoriesState.get_HighestAccessibleRank` | returns `Progression.ProgressionRank` (`None=-1`, `Explorer=0`, `Villager=1`, …, `Regent=10`), not `int`. |
| `GameState.MilestoneManager` | `void CompleteCurrentMilestone()` (parameterless), `Milestone get_CurrentMilestone()`, `Milestone.get_CitySize()`, `bool get_IsEndlessMode()`. `CitySize`: `None=0, Start=1, Dwelling=2, … Metropolis=10`. |
| `Quests.CouncilQuest` | `void CompleteQuest()` (parameterless), `CouncilQuestType get_Type()`. Members include `EarnPointsOfCategory`, `RerollTimes`, `RemoveBuildings`, `DismissBuildings`, `IncreaseBuildingMult`, `EarnGold`, `FinishEarly`, `BuildBlueprints`, `UseBuildingSupplies`, `UseSpells`, `CreateBuildings`, `TransformBuildings`. |
| `Progression.GuildUnlockConfig` | `List<GuildUnlock> GetUnlocksForLevel(int)`; `GuildUnlock.TagUnlocks` is `List<GameTag>`; `GuildUnlockConfig.MaxLevel`. |
| `External.AchievementsHandler` | `void EvaluateAchievements()`, `void Achieve(Achievement)`. |
| `UI.Shop.ShopSingle` | `void Purchase()` (parameterless), `void TryPurchase()`, `bool CanPurchase()`, fields `_tag`, `_type`, `_price`, `_alreadyBought`, `_onClickCallback`. |
| `GameState.BuildingPool` | `RefreshPool()` (parameterless), `InitializePool(bool, GamePieceCategory[])`, `GetRoll`, `DismissTag`. |
| GameTag id ranges | buildings and the low-id nature/crop tags are `id < 500`; heirlooms are `id >= 500`. Measured from a real save: buildings 1–268, heirlooms 500–639, zero overlap. |

### Not verified — expect to adjust these first

| # | Assumption | Where | If it is wrong |
|---|---|---|---|
| 1 | `UnlockStateController` / `VictoriesState` / `MilestoneManager` / `BuildingPool` / `AchievementsHandler` / `CouncilQuest` / `ShopSingle` / `GameController` are reachable as **scene singletons** (a component found by `FindObjectOfType`, or a static `Instance`/`instance`/`_instance`/`Current`) | `GameApi.FindSingleton` | That patch group logs "no live instance" once and stays inert. Fix: use the real accessor in `GameApi.FindSingleton`. |
| 2 | The `GuildUnlockConfig` **level base** (0- vs 1-based) | `GameApi.GetGuildTrack` | Probed at runtime: it asks for `MaxLevel`, and if that yields nothing, for `MaxLevel-1`. Both give a track of `MaxLevel` levels, so tier splits are unaffected; a wrong probe only shifts which level a tier starts at by one. |
| 3 | `StartingSelectionPanel._currentlySelectedRank` is readable | `RunContext.OnRankSelection` | Milestone-at-rank checks stop firing (they are the only consumer). Rank checks from `AddVictory` are unaffected. |
| 4 | `HighestAccessibleRank` means "highest selectable rank **index**" | `UnlockGate.OnHighestAccessibleRank` | If the meaning is different the rank ladder gates wrong; the patch is a single line. |
| 5 | `BuildingPool.RefreshPool()` is safe to call outside a pool build | `GameApi.RefreshDraftPool` | Worst case a grant appears at the next natural pool build instead of instantly. |
| 6 | Neutering achievements by no-oping `EvaluateAchievements`/`Achieve` (see Deviations) | `Achievements.cs` | `UnlockState._achievedBuildings` may stay empty; nothing in the unlock path reads it. |
| 7 | Milestone events are read from `Milestones[index - 1]` after `StartCurrentMilestone` | `Hooks.Patch_StartCurrentMilestone` | If the list is not 0-based, off-by-one on which milestone is credited. Verified working on CitySizes Dwelling and Hamlet. |
| 8 | `ShopPanel.Populate` deals every card through `CreateShopSingle`, and `ShopItem` runs `_onBuy` after taking the gold | `ShopCacheCard` | The cache card is missing, logged as an error; the shop itself is unaffected. |

---

## Shop caches

A cache is an ordinary shop card (DESIGN 13, row 110; `ShopCacheCard`). Each time the shop is stocked
(`ShopPanel.Populate`; a paid refresh stocks it again) there is a 60% chance that the last card dealt
becomes an "Archipelago Cache" for 25 gold. The game has no card type for it, so the dealt card is
restyled: its name, text, icon, price and purchase action are replaced, and the game still handles the
click, the gold and the hover panel. The card names the item it unlocks and for whom, and once the player has
seen it that becomes a server hint (rows 138-139). An unbought cache can be offered again, so caches may hold
progression, though not difficulties or the Council (row 139).

Every patch class needs `[HarmonyPatch]`. `CreateClassProcessor` silently patches nothing for a class
without it, which kept the first version of the caches hidden; `PatchGroup` now reports that as an error.

`Patch_CompleteCurrentMilestone` had the same missing attribute. It now runs as the secondary
milestone path: the primary one (`Patch_StartCurrentMilestone`) credits a milestone only when the
next one starts, so a run ended at the victory screen never credited Capital City or Endless 15.

## Deviations from DESIGN

Each of these is deliberate; the reason is that the design's mechanism needed a symbol shape that
cannot be written without a decompile, or that a stronger equivalent exists.

1. **Achievements are neutered at the method level, not by swapping `IAchievementPlatform`
   (DESIGN 15).** Patching `AchievementsHandler.EvaluateAchievements` and `Achieve` gives the same
   observable result — no achievements computed, no platform/Steam call, no achievement state
   written — and it is *better* on the one point the design cares about: the patch is on the type, so
   the scene-singleton that would drop a swapped platform cannot drop this. A no-op
   `IAchievementPlatform` would additionally require knowing all four of the interface's members,
   which cannot be verified from metadata alone.
2. **`BuildingPool.RefreshPool()`, not `BuildingPool.InitializePool()` (DESIGN 16.2).**
   `InitializePool` takes `(bool, GamePieceCategory[])` — run arguments a content grant has no
   business inventing. `RefreshPool()` is the parameterless equivalent.
3. **Shop caches restyle a dealt card** rather than adding a card type of their own (see "Shop caches" above).
4. **Slots, shop slots, packs, rerolls, removes, Refresh and Paint are all enforced** (DESIGN 13,
   rows 21-29, 42-43). The old `Utility.*`, `PackKind.*` and `PotionKind.*` items are gone.
5. **Always available under AP:** `Shop` and `Ranks` (structural: withholding either can only
   softlock), `Gold` (the run economy) and `Consumables` (so the one starting consumable slot exists).
   None of them is an item.
6. **Failure and abandonment need no hook.** Nothing is sent on a lost run, so there is nothing to
   detect: per-run state is memory-only and is reset at the next `SelectStartingCategories`
   (DESIGN 16.4/16.5).

## Known gaps and residual risks

- **Draft-pool floor.** AP is authoritative for buildings, so a seed that grants no building tags at
  all would produce an unplayable draft. That is the world's job to prevent (DESIGN 8 risk 2); the
  client deliberately does not invent a starter set, because that would be a second source of
  unlocks (DESIGN 11.4).
- **Low-id nature/crop tags.** `IsGameTagUnlocked` gates everything below id 500 by the AP tag sets,
  including the nature/crop tags (Trees, Flowers, Herbs, …). If those are not reachable through the
  guild unlock tracks the world reads, basic recipes stop being placeable. First thing to check in a
  test run.
- **Collection checks** (`Collection.*`, `Unlock.Arcane`, `Council.Wizard`) are in logic on a rule that
  the placement data has not yet confirmed (DESIGN 13, row 45); the `piece:` log settles it.
- **Profiles are keyed by slot name, not seed.** Reusing a slot name inherits the old profile's run in progress
  and statistics. Its wins are matched to the new seed's checks (row 142), but a fresh slot name is cleaner.
- **`RequiredPairs` fallback.** With no `slot_data`, the client assumes "all 21 pairs", which is right
  for the design defaults but wrong for a `pairs_required: 5` seed generated without `slot_data`.
- **Newtonsoft.Json is shipped in the plugin folder.** Two plugins carrying different
  `Newtonsoft.Json` versions is a classic BepInEx breakage; BepInEx resolves by load order. If AP
  login or `slot_data` parsing fails with a `MissingMethodException`/`TypeLoadException`, look for a
  version clash in `LogOutput.log` first.
- **Proton.** BepInEx 5 under Proton is well-trodden but untested from this checkout; `wss://` needs
  the TLS 1.2 nudge the client sets at startup.

---

## Milestone checks: fixed

Milestone checks fired for the first time in the third live run. Two things were wrong, and only one of
them was what I first guessed.

**Wrong: calling `CompleteCurrentMilestone()` to test it.** That method only queues
`CompleteCurrentMilestoneRoutine`; the real completion is driven by `EndOfTriggersRoutine` once the score
requirement is met, so a bare call silently does nothing and `_currentMilestoneIndex` never moves. My
"CONFIRMED BROKEN" label was really "my trigger is inert".

**Also wrong, and worth fixing regardless: the hook direction.** Capturing the outgoing milestone in a
prefix on `CompleteCurrentMilestone` is fragile — it depends on the index not having advanced yet. The
hook now lives on `MilestoneManager.StartCurrentMilestone`, which every real advance calls, and reads the
index *after* the move:

```csharp
var index = GameApi.CurrentMilestoneIndex();   // index AFTER the advance
if (index < 1) return;                          // still on the starting milestone
GameApi.TryMilestoneAt(index - 1, ...);         // the one just completed
```

`TryMilestoneAt` reads `MilestoneManager.Milestones[index - 1]` and takes its `CitySize`, rather than
assuming `CitySize == index + 1` — the list ordering is the game's business, not ours. The old postfix is
kept as a harmless fallback; `Emit` de-duplicates by location id, so at worst it is a no-op.

Verified:

```
diagnostics: milestone index 0 -> 1.   check: Milestone.Dwelling
diagnostics: milestone index 1 -> 2.   check: Milestone.Hamlet
```

and the server answered with items (see `Received` in `ap_state.json`), which is the first end-to-end
proof of check -> server -> item.

**Reaching the debug path.** Set `DebugCompleteMilestoneKey` in `[diagnostics]` (default `None`) to a key that is
not `F7` (the game's feedback form), `F8` or `F9` (the client's own). It runs the game's own completion, so
milestone screens, shops, council requests and the victory screen all follow. `tools/playtest.py` sets it to F10.
