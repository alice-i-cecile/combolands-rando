# Combolands Archipelago — Feasibility & Scope Scout

*Written 2026-11-28 by Ambrose, from the installed game build and the existing modding scene.*

**Direction chosen: Model A, the unlock randomizer** (see §3).

---

## TL;DR

**It's feasible, and unusually well-supported compared to most Unity games.**

Combolands already has a real modding scene (BepInEx 5, Harmony), a mature decompiled understanding of
its own save format, and — decisively — a **content-unlock layer that gates the draft pool**. That
layer is exactly the seam an Archipelago randomizer wants: if you can make the game ask "is this
building unlocked?" it is asking *your* question, and you never have to touch the game's asset data.

The awkward part is not code. It is **game structure**: Combolands is a run-based roguelike
citybuilder with meta-progression, and Archipelago's model is a single linear chain of locations. The
core design decision is what one "world" corresponds to, and that decision cascades into almost
everything else.

Rough effort: **3–5 weeks of focused work** for a playable MVP, assuming familiarity with AP worlds
and C# modding. Most of the cost is in the client mod, not the Python world.

---

## 1. What Combolands actually is

Verified from the local install at `~/.steam/steam/steamapps/common/Combolands`:

| | |
|---|---|
| Developer / publisher | Crux Games (Steam appid 4075620) |
| Engine | Unity **6000.0.66f2**, Mono scripting backend |
| Platform | Windows x64 only (`Combolands.exe` + `UnityPlayer.dll`) — runs under Proton |
| Modding | BepInEx 5.x, Harmony; no official mod API, no Workshop |
| Save format | Unity `JsonUtility` JSON — `Unlocks.save` (meta) + a per-run save |

Two mods already exist publicly and are good prior art:

- **[ZeldoKavira/CombolandsTweaks](https://github.com/ZeldoKavira/CombolandsTweaks)** — BepInEx
  plugin, net472, ships *stripped reference assemblies* in `refs/Managed/` so CI can build without the
  game. It also has `decompile.sh`. **Copy this project layout wholesale.**
- **[secbitchris/combolands-combomod](https://github.com/secbitchris/combolands-combomod)** — a
  balance framework with a genuinely excellent
  [`docs/modding-surface.html`](https://github.com/secbitchris/combolands-combomod/blob/main/docs/modding-surface.html)
  audit and a `HANDOFF.md` full of traps each paid for in real time. Read both before writing a line
  of C#.

There is also a data wiki ([ashdawngary/combolands-assets](https://github.com/ashdawngary/combolands-assets))
with normalised JSON for every building, heirloom, councillor, mechanic and rank. **It is a
ready-made item/location taxonomy** and will save days of data entry. Mine it, don't hand-type.

---

## 2. The seam: how content is gated

This is the part that makes the project viable, so here it is precisely.

### Game shape

- A **run** is a seeded-city session: pick a **guild pair** (7 major guilds → 21 pairs), a **rank**
  (12 progression ranks, Explorer → Regent), and a map. You draft buildings, place them on a tile
  grid, score points per week, and push through **10 milestones** (`CitySize`: Start → Dwelling →
  Hamlet → … → Metropolis). After Metropolis there is an **endless** mode.
- Winning a run with a guild pair at a rank records a **victory**. `VictoriesState` tracks these and
  exposes `Get21Pairs`, `HasWonAllCombos`, `HasWonAllCombosRank10`.
- Everything you can draft is drawn from **`BuildingPool`**, filtered by what is **unlocked**.

### The unlock layer (the good news)

`Progression.UnlockStateController` is a scene singleton exposing:

```
IsBuildingUnlocked(GameTag)      IsHeirloomUnlocked(GameTag)
IsMechanicUnlocked(mech)         IsCharacterUnlocked(CouncilCharacter)
IsGuildUnlocked(Guild)           IsGameTagUnlocked(GameTag)

ManuallyUnlockTag(...)           ManuallyUnlockMechanic(...)   ManuallyUnlockCharacter(...)
UnlockAll()  AddXp(...)  AddUnlockValue(...)  ResetUnlockState()
```

and the pool consults it. Confirmed call sites:

- `_BuildingBehaviour.IsUnlocked` → `IsBuildingUnlocked`
- `_BuildingBehaviour.AdvancedBuildingCanAddToPool` → `IsGuildUnlocked`
- `_TempleWing.CanAddToDraftingPool` → `IsBuildingUnlocked`

**So: Harmony-patch those five predicates to consult Archipelago state, and the draft pool follows
automatically.** No asset surgery, no prefab patching, no save corruption risk.

### Mid-run unlocks already exist

`GameController.AddToUnlockedMidRun` → `ManuallyUnlockTag` / `ManuallyUnlockMechanic` /
`ManuallyUnlockCharacter`, and the result persists in `SerializedGameState.UnlockedMidRun`. It is
called from `ShopExterior.RepairShop`, `VictoryScreenSequence.Show` and
`CouncilFavour.RunCharacterVotesBehaviourOnEquip`.

This is important: **the game already knows how to give you content in the middle of a run**, which
means an item received mid-run can be granted immediately rather than sitting in a spool until the
next run.

### Unlock taxonomy (counts verified against the assemblies and the wiki)

| Kind | Count | Notes |
|---|---|---|
| Buildings | **164** | 65 common / 39 uncommon / 30 rare / 11 masterwork / 19 untyped. Draft groups: 19 starter, 108 default, 19 secondary, 18 neutral |
| Heirlooms (items) | **138** | |
| Councillors (characters) | **15** | + `None`. Enum: Admiral, Druid, Farmer, Merchant, Ranger, Wizard, Tycoon, Artist, Politician, Witch, Fool, Sensei, Antiquarian, Inventor, Spymaster |
| Mechanics | **17** | Shop, Heirlooms, Consumables, BuildingSupplies, Potions, Blueprints, Council, Dismisses, Endless, RainbowPaint, GhostPaint, Skip, Gold, GoldPerWeekEarly, ChooseWhenToEndMilestone, Ranks |
| Guilds | **9** | 7 major (Agricultural, Frontier, Martial, Commercial, Marine, Industrial, Civic) + Arcane, Rogues |
| Ranks | **12** | |
| **GameTag total** | **361** | the master enum; also includes crops, spells, paints, favours |

### Things already known to be broken or surprising

- **Legendary rarity rolls at weight 0.00** in both draft and item tables — Legendary buildings can
  *never* appear in vanilla. If AP hands out a Legendary building, you must also patch the draft
  weights or the item is dead on arrival. (Combolands' own "Legendary Unlocked" pack does exactly
  this.)
- **No seed is exposed.** Draft rolls use `UnityEngine.Random`; there is no player-facing seed field
  anywhere in the assemblies. Fine for AP (logic lives on the server), but it rules out
  "everyone plays the same seed" style randomizing.
- **No `RemoveSlot`** — inventory slots are add-only. Matters if you plan to grant slots.
- Modded runs are blocked from Steam achievements by the existing mods (they swap
  `IAchievementPlatform` for a no-op). You'll want the same, but note `Unlocks.save` still records
  victories locally, so achievement-style checks must be read from game state, not Steam.

---

## 3. The central design decision

Archipelago wants a finite, ordered set of checks. Combolands gives you a roguelike with unbounded
runs. Three coherent designs; they differ in what an **item** is, and that is the real fork.

### Model A — "Unlock randomizer" (items = unlocks, checks = per-run achievements)

AP items are guilds, ranks, mechanics, councillors and building/heirloom unlocks. The draft keeps
working exactly as designed; AP decides *what is in your pool*. Checks come from one-shot milestones
across runs: win with each of the 21 pairs, win at each rank, unlock Arcane/Rogues, reach Metropolis,
complete council quests, hit lifetime stat thresholds.

- **Pros:** smallest change to the game's feel; item taxonomy is pre-defined by the game's own
  progression; the existing `StartRun`/`AddVictory`/`AddXp` hooks give you clean check events; the
  game's natural difficulty curve stays intact.
- **Cons:** each check costs a *run*. 21 pair-wins + 12 ranks ≈ 33 runs minimum, at maybe 20–40
  minutes each. That is a long AP seed — though comparable to the big roguelike worlds. And with ~130
  location-worthy events, there are more items than locations, so most building unlocks would end up
  as filler.

### Model B — "Draft deck randomizer" (items = buildings)

AP items are *buildings*. Start with a tiny starter set; every building you can draft is one you were
sent. The draft UI still offers three choices — drawn from what you own.

- **Pros:** 164 buildings is a beautiful item pool with natural rarity tiers; progression feels
  deep and is entirely AP-driven; pairs perfectly with in-run checks.
- **Cons:** you are no longer playing Combolands' economy, you are playing AP wearing its skin. Needs
  a guaranteed-minimum-pool rule at all times or the player brick-walls (draft offers fewer than N
  options and the run dies). Rarity weights have to be re-derived from what you own.

### Model C — "One endless run" (single save, in-run checks)

One world = one continuous endless run. Checks are weeks survived, milestones reached, quests
completed, council votes, score thresholds. Items unlock content mid-run via the existing
`AddToUnlockedMidRun` path.

- **Pros:** by far the best pacing — ~40–60 checks in a single 2–4 hour session, no grind; uses the
  game's own mid-run unlock mechanism; trivially testable.
- **Cons:** a long run makes balance fragile (one bad item order and the score curve is
  unrecoverable with no restart); you must invent a scoring-goal structure the game doesn't have; and
  the "multiworld" feel is thin because the run, not the world, is the unit of progress.

### Decision (2026-11-28): Model A — Unlock Randomizer

Chosen: **items are unlocks, checks are one-shot per-run achievements, spanning many runs.** The
draft keeps working as designed and AP decides what is in the pool. Model B is parked as a possible
later option flag; Model C is rejected.

**Design constraint that rules out C:** Combolands becomes *degenerate in the end-game* — past a
certain point the run stops being a game and starts being a formality. So run length must be treated
as a scarce resource:

- Do **not** lengthen runs to fit more checks in. Add checks by adding *runs*, not weeks.
- Any check requiring Metropolis-or-later is a check whose last 20% is uninteractive. Prefer checks
  that land in the interesting middle of the curve.
- This also pressures the location list toward **early-win and mid-curve conditions** (pair wins at
  low rank, quest completions, stat thresholds reachable in a normal-length run) rather than
  "reach the top of the ladder".
- Corollary for logic: it is fine — good, even — for the goal to be reachable without ever playing a
  degenerate run.

The client-side implementation is ~80% identical across all three models, so this decision does not
block the plumbing work.

#### Item/location budget (the first thing that will bite)

AP wants `len(items) ≈ len(locations)`. Model A's natural taxonomy is lopsided:

| | count |
|---|---|
| Pre-defined meta unlocks (guilds + ranks + mechanics + councillors) | **50** |
| Buildings | 164 |
| Heirlooms | 138 |
| Realistic one-shot locations | **~80–100** |

So don't make all 302 buildings+heirlooms individual items. **Make the item a *grant*, not a
building**: "Agricultural tier 2", "Merchant councillor", "Blueprints mechanic", "Rank: Yeoman". A
grant unlocks the batch of tags that vanilla would have unlocked at that guild level — which is
already how the game thinks (`GuildUnlockConfig.GetUnlocksForLevel`, `UnlockThresholds`,
`StartingBuildings`/`StartingHeirlooms` per guild). That lands the item count near 80–100, matches
the location count, keeps the draft meaningful, and means you never invent a taxonomy — you *read
off* the one the game already uses.

---

## 4. Architecture

Three pieces, same shape as almost every BepInEx-game AP integration.

```
                    ┌─────────────────────────────┐
                    │  Archipelago server          │
                    └──────────┬──────────────────┘
                   items  ▲    │  checks / hints / chat
                          │    ▼
        ┌─────────────────────────────────────────────┐
        │  Combolands.ap  (BepInEx 5 plugin, net472)  │
        │   • WS client (Archipelago.MultiClient.Net) │
        │   • unlock gate patches  → draft pool       │
        │   • event hooks          → location checks  │
        │   • item grants          → mid-run unlocks  │
        │   • sidecar state file (`ap_state.json`)    │
        └─────────────────────────────────────────────┘
                                 │
                    ┌────────────▼─────────────┐
                    │  Combolands (Unity/Mono)  │
                    └──────────────────────────┘

        ┌─────────────────────────────────────────────┐
        │  worlds/combolands/  (Python, AP world)     │
        │   • items/locations generated from game data│
        │   • logic rules, options, goal              │
        │   • emits mapping tables via slot_data      │
        └─────────────────────────────────────────────┘
```

### Client library — verified compatible

`Archipelago.MultiClient.Net` **6.7.1** on NuGet targets `.NETFramework3.5/4.0/4.5`, `netstandard2.0`
and `net6.0`, and has **zero external dependencies** (it vendors its own websocket stack). It drops
into a net472 BepInEx plugin with no transitive-dependency fight. This was the single biggest
unknown and it is settled.

### The world never patches the game

There is no ROM, no seed file, no asset bundle to write. So the AP world's `patch()` does nothing;
instead it must communicate the mapping through **`slot_data`**, and the client must be able to
identify every item and location by a stable string. Practical consequence: **the item and location
ID ↔ game-tag mapping has to be generated once from the game data and pinned**, with a version check
on connect (`Combolands build 2497… / Unity 6000.0.66f2`). Combolands patches its game frequently;
if GameTag numeric values ever shift, IDs must remain string-keyed to survive.

### Hook points (all verified present by metadata/IL scan)

| Purpose | Symbol |
|---|---|
| Gate buildings | `UnlockStateController.IsBuildingUnlocked` / `IsGameTagUnlocked` |
| Gate items | `UnlockStateController.IsHeirloomUnlocked` |
| Gate mechanics | `UnlockStateController.IsMechanicUnlocked` |
| Gate councillors | `UnlockStateController.IsCharacterUnlocked` |
| Gate guilds | `UnlockStateController.IsGuildUnlocked` |
| Grant mid-run | `GameController.AddToUnlockedMidRun` → `ManuallyUnlock*` |
| Draft roll | `BuildingPool.GetRoll` / `RefreshPool` / `DraftingPool.DraftBuilding` |
| Draft UI entry | `SelectingBuilding.OnEnter` |
| Milestone complete | `MilestoneManager.CompleteCurrentMilestone` (also `EndCurrentMilestoneEarly`, `BribeButton.PressButton`, `ScorePanel.PressCompleteMilestoneEarlyButton`) |
| Milestone start | `MilestoneManager.StartCurrentMilestone` / `StartNextMilestone` |
| Week tick | `GameController.StartWeek` / `MilestoneManager` end-of-week path |
| Run start | `GameController.SelectStartingCategories` → `OverallStatsTracker.StartRun` |
| Victory | `VictoryScreenSequence.Show` → `VictoriesState.AddVictory` |
| Council quest | `CouncilQuest.CompleteQuest` / `ProceedQuestByAmount` / `ClaimReward` |
| Stats | `OverallStatsTracker.{CreateBuilding, EarnGold, AddFavour, EquipHeirloom, UseConsumable, WinRun, StartRun}` |
| Achievements | `AchievementsHandler.Achieve` (evaluated in `Update`, from `VictoriesState`) |
| Test helpers | `DebugMenu.<PressUnlockAllGuilds>`, `UnlockStateController.DebugUnlockAllGuilds` / `DebugLevelUpAllGuilds` |

Run state lives in `IO.SerializedGameState` (`MilestoneIndex, EndlessIndex, MoneyCount, RerollCount,
Guilds, NeutralCategories, Rank, UnlockedMidRun, Heirlooms, Consumables, Council, CurrentQuest, …`)
and meta state in `UnlockState` (`_unlockedBuildings`, `_guildUnlockStates`, `_victories`,
`_statsTracker`).

---

## 5. Traps to expect (inherited from the existing mods — each of these cost someone days)

1. The game **rebuilds behaviour dictionaries on every scene load** from three call sites. A one-shot
   write at startup appears to work and then silently stops. Everything must re-apply via Harmony
   postfix, or live in a patched predicate (which is why the predicate approach is *safer* here).
2. Stats are **cached per placed building** behind sentinel values; invalidation goes through
   `BuildingExtensions.ResetCaches()`, coalesced to once per frame.
3. `ChooseBag.RemoveElement` only removes entries with weight `> 0` — setting a weight to exactly 0
   makes it **unremovable**, silently shrinking draft choices. Suppress with a tiny epsilon instead.
4. `GameController.ScoreRequired` and `MilestoneManager.CurrentRequiredScore` are **two different
   numbers**; the HUD only ever shows the second.
5. The HUD caches goal text (`UpdateGoalText` runs only at milestone start and week end) — any change
   needs an explicit refresh.
6. **A Harmony postfix does not run when the original throws**; use `[HarmonyFinalizer]` for cleanup.
   A latched suppression flag once disabled index rebuilds for an entire session.
7. **Patch each group in a guard** — an ambiguous overload (`InstantiateAndBuildBuildingAt` has two)
   threw out of `Awake` and silently disabled every later feature with nothing in the log.
8. `AchievementsHandler` is a **scene singleton**; leaving a menu destroys your neutered instance and
   builds a fresh one with the real Steam platform. Re-arm on scene change.
9. The save format is forgiving in one specific direction: it stores **per-piece deltas only**, so
   base-stat changes never corrupt a save. Adding a **new `GameTag` would** — enums are serialised as
   bare integers. Never extend the enum; reuse vanilla tags.
10. `JsonUtility` cannot round-trip dictionaries. Keep AP state in your own sidecar JSON.

---

## 6. Environment & tooling

Alice's machine currently has **no .NET SDK and no decompiler** — that is the first setup cost.

```bash
# needed once
dotnet-install.sh --channel 8.0            # or distro package
dotnet tool install -g ilspycmd            # decompile for verification
```

Build target: **net472**, referencing the game's `Managed/` assemblies directly for dev, plus
**stripped reference assemblies committed to `refs/Managed/`** copied from CombolandsTweaks so CI
builds without the game. Dev loop: build → copy DLL to `BepInEx/plugins/` (or `BepInEx/scripts` for
hot reload via BepInEx ScriptEngine, as CombolandsTweaks' `dev-deploy.sh` does).

BepInEx 5 runs fine under **Proton**; the game is Windows-only, so the whole dev/test loop lives
inside the prefix. Path: `~/.steam/steam/steamapps/common/Combolands`. Logs land in
`BepInEx/LogOutput.log`.

AP side: clone `ArchipelagoMW/Archipelago`, drop the world in `worlds/combolands/`, test with
`python -m worlds.combolands` + a local server.

---

## 7. Staged plan

Model A only; the scope below assumes it.

| Phase | What | Est. |
|---|---|---|
| **0. Recon** | Decompile, dump the `GuildUnlockConfig` ScriptableObjects (which tags unlock at which guild level — this *is* the item taxonomy), confirm hook points in IL, verify a hello-world plugin loads under Proton | 1–2 d |
| **1. Client skeleton** | BepInEx plugin, AP session + connect UI, sidecar state file, reconnect/reconcile, item/location ID tables from `slot_data` | 2–4 d |
| **2. Gating** | Patch the five unlock predicates; make the draft pool reflect received items; guarantee a minimum draftable pool (no softlocks); mid-run grants | 3–5 d |
| **3. Locations** | Event hooks for milestone / week / quest / victory / stats; dedupe; check sending; goal detection | 3–5 d |
| **4. AP world** | Generator script (game data → `items.json` / `locations.json`), `World` class, options, logic rules, goal | 3–5 d |
| **5. Polish** | Item toasts, in-game hint display, tracker/poptracker pack, DeathLink decision, docs | open-ended |

**MVP ≈ phases 0–4 ≈ 3–5 weeks.**

---

## 8. Risks, honestly ranked

1. **Structure mismatch** (settled). Model A chosen: items are unlocks, checks are one-shot per-run
   achievements. Remaining structural risk is *pacing* — a run per check is slow, and the end-game is
   degenerate, so the location list must favour mid-curve conditions over ladder-top ones.
2. **Softlocks from item placement** (high, mitigated by design). If the draft pool can be emptied,
   or a required guild/rank never arrives, a run is unwinnable. Needs a hard "always ≥ N draftable
   buildings" floor plus logic that places guild/rank unlocks early. Under Model A this is milder
   than under B, but rank unlocks gate the harder victories, so it still matters.
3. **Support burden across game patches** (medium). String-keyed IDs and a build-hash gate make this
   survivable; reference assemblies make CI survivable.
4. **Windows-only / Proton** (low). BepInEx under Proton is well-trodden, but it is extra friction
   for Alice's own testing loop.
5. **Balance** (medium, late). Combolands' difficulty curve is steep and rank-dependent; AP item order
   can trivially make a run impossible or trivial. Playtesting, not code, will find this.
6. **Multiplayer semantics** (low). Combolands has no co-op, so this is pure multiworld — no
   tricky sync, but also no second player to share a run with.

---

## 9. What I'd do first

1. Read ComboMod's `HANDOFF.md` and `docs/modding-surface.html` end to end. It is the accumulated
   wisdom of everyone who has already hit these walls.
2. Dump `GuildUnlockConfig` from the asset bundles. Until you see which tags unlock at which guild
   level, you cannot design the item pool — and that data decides whether Model A is even good.
3. Build the throwaway spike: a plugin that logs `IsBuildingUnlocked` calls in a real run. That
   single experiment proves the whole seam and takes an hour.
