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
   dotnet build -c Release -p:BepInExPlugins="$(dirname "$COMBOLANDS_MANAGED")/../../BepInEx/plugins/Combolands.Archipelago"
   ```

3. Launch the game (under Proton on Linux), then read `BepInEx/LogOutput.log`. Every patch group
   logs either `patched: <group>` or a one-line failure; `Log.Debug` lines (scene loads, check
   sends) need `Logging.LogLevels` in `BepInEx/config/BepInEx.cfg` raised to `Debug`.
4. `F8` toggles the AP window. Item toasts appear bottom-left; every item toasts, and a `Rank Up`
   toast says explicitly that it applies from the next run.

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
- **Checks persist before they are sent**, and the whole `Checked` list is re-sent on every reconnect.
  The server de-duplicates, so this is both the "unacknowledged tail" retry and free reconciliation.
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
| `Ui.cs` | IMGUI window, toasts, goal progress |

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
| 7 | **CONFIRMED BROKEN** — milestone checks never fire (see below) | `Hooks.Patch_CompleteCurrentMilestone` | Milestone locations are unreachable until fixed. |
| 8 | Shop-cache identity is carried in `ShopSingle._tag`'s name and contains `[AP Cache]` | `Hooks.OnShopPurchased`, `ShopCache` | No cache check is ever sent (the safe direction). See Deviations. |

---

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
3. **Shop caches are detection-only (DESIGN 11.6 / 18.2).** The purchase hook and the sentinel
   (`[AP Cache]` in the card's identity) are implemented; **nothing injects a cache card into the
   shop yet**, because `ShopPanel`/`PackManager` injection is still unproven. Until injection lands
   the hook never fires, so no false checks are possible. Verified injection points for that work:
   `UI.ShopPanel.Populate`, `CreateShopSingle`, `InstantiatePack`,
   `GameState.ShopManager.PopulateShop`, `GameState.Packs.PackManager.GetRandomShopPack`, `AddPack`.
4. **Slot / shop-slot / utility grants are recognised but not enforced.** `Slot.Heirloom`,
   `Slot.Consumable`, `ShopSlot.*` and `Utility.*` are counted and toasted, and shown in the AP window,
   but no verified hook exists yet for the base slot counts, `ShopConfig.numIndividuals`/`numPacks` or
   the base reroll/remove/dismiss counts. They are not silently dropped: they are visible in the
   window's counter line.
5. **`Mechanic.Shop` and `Mechanic.Ranks` are always available.** Both are structural: without them
   the shop and the rank selector do not exist, so withholding one can only softlock a seed. Items
   granting them are accepted and logged as redundant. This is the "hard floor" that SCOUTING risk 2
   asks for.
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
- **Shop caches**: 10 of the 83 locations are unreachable until injection exists (Deviation 3).
- **`RequiredPairs` fallback.** With no `slot_data`, the client assumes "all 21 pairs", which is right
  for the design defaults but wrong for a `pairs_required: 5` seed generated without `slot_data`.
- **Newtonsoft.Json is shipped in the plugin folder.** Two plugins carrying different
  `Newtonsoft.Json` versions is a classic BepInEx breakage; BepInEx resolves by load order. If AP
  login or `slot_data` parsing fails with a `MissingMethodException`/`TypeLoadException`, look for a
  version clash in `LogOutput.log` first.
- **Proton.** BepInEx 5 under Proton is well-trodden but untested from this checkout; `wss://` needs
  the TLS 1.2 nudge the client sets at startup.

---

## Open issue: milestone checks attach, but cannot be triggered on demand

**First live run said "no check". Second pass says why, and it is not what I first wrote.**

Probing the prefix and postfix directly (logging the manager instance, its `CurrentMilestoneIndex`,
the captured city size, and `Authoritative`) gives:

```
milestone prefix:  instance=39782:MilestoneManager index=0 captured=1('Start')
milestone postfix: captured=1('Start') authoritative=True
```

repeated identically for every attempt. So:

- **The Harmony patch attaches and both halves run.** The earlier suspicion that the target was wrong
  is dead. `authoritative=True`, so the gate is not the problem either.
- **`MilestoneManager.CompleteCurrentMilestone()` is a no-op when called directly**, even after
  `ScoreController.ChangeScore(100000)`. `_currentMilestoneIndex` never leaves 0, so the capture
  correctly reads `Start` (CitySize 1) and `OnMilestoneCompleted()` correctly declines to emit —
  `Start` is deliberately not a location.

Consequence: the milestone → check path is **unproven, not broken.** It has never been given a real
completion to react to. The debug key is a bad trigger, not evidence of a bad hook.

**What would settle it.** One of:

1. Play to an actual milestone (score the target and let the week end). This is the real path and the
   only one that proves it.
2. Find how the game itself invokes completion — `CompleteCurrentMilestoneRoutine` is a coroutine and
   `ScorePanel`/`BribeButton` drive it through UI paths — and trigger that instead.
3. Hook `RunStartOfMilestoneSequence`/`ContinueStartOfMilestoneSequence` instead, which fire on the
   *new* milestone and therefore carry the size after the advance, sidestepping the whole question.

Option 3 is probably the right fix regardless: reading the milestone *after* the sequence starts is
more robust than capturing the outgoing one in a prefix.

Until then, milestone and milestone-at-rank locations (18 of 83) are unverified.
**Reaching the debug path.** Set `DebugCompleteMilestoneKey` in `[diagnostics]` (default `None`) to a key
that is not `F7` (the game reserves it), `F8` or `F9` (the client's own). Note the run starts on
`Start`, which is deliberately not a location, so the first press is expected to do nothing.
