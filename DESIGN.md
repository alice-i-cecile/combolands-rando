# Combolands Archipelago — Design Notes

*Design complete, 2026-11-28. Decisions log in §13. One unverified technical task remains — see §18.*

---

## 1. Shape

**Model A: the Unlock Randomizer.** AP items are *grants* that unlock content. Checks are one-shot
milestones across a campaign of runs. The draft keeps working exactly as vanilla; AP decides what is
in your pool and how hard the game gets.

**Victory (two selectable goals):**
- `goal: rank10` — reach rank 10 and win a run at it. Short seed; length set by item placement.
- `goal: pairs` — win with `pairs_required` distinct faction pairs (default 21, slider 5/10/21).

**Death:** a failed or abandoned run.

---

## 2. Ground truth (verified against the installed build)

| Fact | Value | Source |
|---|---|---|
| Run length | **~30 minutes** | Steam store page: "satisfying 30 minute bursts" |
| Guild pairs | **21** = C(7,2) | 7 major guilds; `VictoriesState.Get21Pairs` |
| Difficulties | **10** (Villager…Regent) + Explorer as the base/no-difficulty state | Store: "10 increasingly challenging ranks"; `ProgressionRank` |
| City sizes | 10 (Start → Metropolis), then endless | `CitySize`, `MilestoneManager.IsEndlessMode` |
| Buildings | 164 (65 common / 39 uncommon / 30 rare / 11 masterwork / 19 untyped) | wiki + `GameTag` |
| Heirlooms ("relics") | 138 | wiki |
| Councillors | 15 | `CouncilCharacter` |
| Mechanics | 17 (`Shop, Heirlooms, Consumables, BuildingSupplies, Potions, Blueprints, Council, Dismisses, Endless, RainbowPaint, GhostPaint, Skip, Gold, GoldPerWeekEarly, ChooseWhenToEndMilestone, Ranks`) | `GameMechanicUnlock` |
| Shop packs | 16 kinds | `AvailablePacks` |
| Achievement flags | **21** — 7 `Win<Guild>`, 2 `Unlock<Arcane,Rogues>`, 10 `Win<Rank>`, `WinAll21Combos`, `WinAll21CombosRank10` | `External.Achievement` |

**The game's own achievement set is almost exactly your check list.** That is a good sign: the
design is not fighting the game, it is *exposing* progression the game already tracks. `AchievementsHandler.Achieve`
is a hookable event, and `VictoriesState.AddVictory` fires on every win.

**Rank selection is already gated.** `StartingSelectionPanel.PressRightRankArrow` / `PressLeftRankArrow`
clamp `_currentlySelectedRank` to `Victories.get_HighestAccessibleRank`, in turn gated by the `Ranks`
mechanic. So "next difficulty unlocked at a time" is the *vanilla* behaviour; we only need to take
ownership of the gate. `_currentRankAppliesAllPrevious` confirms ranks are cumulative.

**You do not pick a pair — you pick two categories.** `GameController.SelectStartingCategories` splits
a chosen list by `IsGuildCategory` into `_guildCategories` and `_neutralCategories`, then
`InitializePool`. A guild pick also auto-adds a neutral category (`AddGuildToSelectedGuilds` adds
`GamePieceCategory.Infrastructure`). So there is **no vanilla starting pair to inherit** — the opening
loadout is ours to define.

**There are 10 guild configs, not 9.** Guild ids are `GamePieceCategory` values, which are *sparse*:
`Agricultural=3, Industrial=4, Martial=5, Commercial=6, Civic=7, Arcane=9, Marine=12, Frontier=13,
Rogues=14` — all nine confirmed present in a real save's `GuildUnlockStates`, which carries **10**
entries, the tenth being **Neutral**. Consequence: **never key on these integers**; the sparseness and
the extra `Neutral` category are exactly the kind of thing that silently corrupts a mapping.

**Real save evidence** (`Unlocks.save`, gzip+base64 JSON, 74 runs / 52 won): 139 of 164 buildings
unlocked, 130 of 138 heirlooms, 15/15 councillors, **15 of 17 mechanics**, 9 guilds at level 10.
Even a maxed account has not seen everything — so the item pool genuinely has headroom.

The 10 guild configs, in save order, with their unlock-track depth:

| Category | id | Levels |
|---|---|---|
| Agricultural | 3 | 10 |
| Civic | 7 | 10 |
| Commercial | 6 | 10 |
| Frontier | 13 | 10 |
| Industrial | 4 | 10 |
| Marine | 12 | 10 |
| Martial | 5 | 10 |
| **Neutral** | 18 | **14** |
| Arcane | 9 | 0 |
| Rogues | 14 | 0 |

**Neutral is not a selectable faction — it is a content track with the deepest progression in the game
(14 levels) and 18 buildings.** `IsGuildCategory` accepts only `{3,4,5,6,7,9,12,13,14}`, so Neutral is a
*minor* category pool that activates at Hamlet+ once any minor neutral category is selected. So it is
gated like everything else, but it is not one of the two starting picks.

**Arcane and Rogues sit at level 0** — their content is not level-gated at all; they are unlocked
wholesale by the `UnlockArcane` / `UnlockRogues` achievements. That makes them unusually clean AP items:
one item, one whole faction.

**Empirical win rate: 70%** (52 wins / 74 starts), across ranks 0–10. That is the number that should
drive the run budget.

**And the rank histogram is the most useful line in the save:** exactly 1 win at each of ranks 0–9,
then 42 wins at rank 10. Players climb once and then settle at max rank. This validates the orthogonal
design directly — a real player's ladder was 10 climbing runs followed by rank-10 farming, so in AP the
difficulty ladder ticks during the climb and pair checks accumulate afterwards.

---

## 3. Terminology map (let's not muddle these)

Your words on the left, the game's symbol on the right. We should use the game's names in code and
IDs, or the client and the world will drift apart.

| You said | Game says | Where |
|---|---|---|
| relic / relic slots | **heirloom** / `HeirloomSlotCount` | `IsHeirloomUnlocked`, `SerializedGameState` |
| faction | **guild** — really a `GamePieceCategory`: `Agricultural, Frontier, Martial, Commercial, Marine, Industrial, Civic` + `Arcane`, `Rogues` | `GamePieceCategory` (no `Guild` type exists) |
| potion | **spell** / potion (wiki says potions, enum says `Potions`, data says `SpellsUnlockData`) | `GameMechanicUnlock.Potions` |
| difficulty | **rank** (`ProgressionRank`), 1–10 | `HighestAccessibleRank` |
| deletions / bans | **removes** / **dismisses** | `RemoveCount`, `DismissCount` |
| store slots | **shop** slots | `ShopConfig.numIndividuals`, `numPacks` |
| council member | **councillor** | `CouncilCharacter` |
| AP item on map, like ruins | **`Ruin`** behaviour + `LevelMapData.SpecialCoords` | `Ruin.Activate` |

---

## 4. The run budget problem

This is the one number that decides whether the design is a game or a punishment.

A cross-product reading of "complete runs, by difficulty **and** by guild" would be:

```
10 difficulties × 21 pairs = 210 checks × 30 min = ~105 hours   ← rejected
```

**Decision: the two ladders are orthogonal, not crossed.**

- *Difficulty ladder*: win at rank ≥ *n*. Pair-agnostic. 10 checks.
- *Pair ladder*: win with pair *(A,B)*. Rank-agnostic. 21 checks.

So a run ticks its pair plus every difficulty at or below the rank it was played at. Nothing requires
a specific pair *at* a specific difficulty, and **no per-pair difficulty authoring exists at all** —
which also removes the skill-gate problem from §12, because no check can ever demand "rank 8 *and*
this awkward pair".

Budget with cascade:

| Goal | Successful runs | Wall clock | At the observed 70% win rate |
|---|---|---|---|
| Quick (rank 10 win) | 1 (length is set by `Rank Up` item placement, not run count) | ~2–4 h | — |
| `pairs_required = 5` | ~5 | ~2.5 h | ~4 h |
| `pairs_required = 10` | ~10 | ~5 h | ~7 h |
| `pairs_required = 21` | 21 (one of them played at rank 10, covering all 10 difficulty checks) | ~10.5 h | **~15 h** |

Both goals are **compound**: `pairs` = win N pairs *and* win at rank 10; `rank10` = reach rank 10 and
win there. Both ladders are progression in both modes, so neither goes dead. The orthogonality still
pays: you climb ranks *across* your pair runs and tick difficulty checks as you go, so the rank-10
requirement adds roughly zero runs.

**Honest recommendation:** default `pairs_required` to 21 for the flagship campaign and let people
pick 5 or 10. The full seed is **~15 hours at the observed 70% win rate** — a long AP seed, in line with
the biggest roguelike worlds, but
it should be a deliberate choice rather than an accident.

Note the pleasant side effect of orthogonality: because pair checks are rank-agnostic, an optimal
player does most pairs early and cheaply, and the difficulty ladder fills in as `Rank Up` items
arrive. The two ladders interleave without either one becoming a wall.

---

## 5. World spine

```
Rank 1  →  Rank 2  →  …  →  Rank 10        chain of 10 "Rank Up" items — the progression spine
      ↘
        guild unlocks (7 major + Arcane + Rogues) widen the pair ladder
              ↘
                ┌── pair ladder:   21 checks, rank-agnostic
                └── difficulty ladder: 10 checks, pair-agnostic
                      ↘
                        specials: caches, arcane/rogues, endless, quest types
```

`Rank Up` items are the classic AP key-item chain: strictly ordered, each gated by the last.
Everything else floats. Logic is therefore cheap and honest:

Proposed refinement: make `Rank Up` a **fungible counter, not a labelled chain** — each one raises
the accessible rank by one, in any order. Nine of them reach rank 10. This avoids an arbitrary linear
key chain (which AP handles badly in a 10-item run) and needs no ordering logic:

```python
def rank(n):   return lambda s: s.has_rank_items(n - 1)   # count, not identity
```

```python
def rank(n):   return lambda s: s.has(f"Rank {n}")
def guild(g):  return lambda s: s.has(f"Guild {g}")
def pair(a, b): return lambda s: s.has(f"Guild {a}") and s.has(f"Guild {b}")
```

The entire world logic is: **can you play the pairing, at the rank, with the content you've been
sent.** Nothing about tile economy, scoring or draft luck enters AP logic — and it shouldn't, because
AP cannot reason about a 30-minute skill run.

### Starting state — decided

Vanilla hands you a *choice of categories*, not a pair (see §2), so there is nothing to inherit.

**Decision: 3 of the 7 major guilds are selected at random per seed.** Not curated, not "the forgiving
ones" — because **skill dominates unlocks**: every pair is winnable with no unlocks at all, so there
is no such thing as a trap opener. Randomising gives seed variety for free and removes an authoring
task.

The remaining 4 major guilds + Arcane + Rogues = **6 guild items** in the pool, unchanged. For the
`pairs` goal all 7 majors are required progression, so those 4 guild items sit on the critical path;
Arcane and Rogues are optional content.

The gate is `UnlockStateController.IsGuildUnlocked` returning true for the seeded trio and AP state for
the rest — a one-line policy, cheap to change late.

**Corollary the implementation forced (contradiction in §11.1):** pair and faction rules say "has both
`Guild.<G>` items", but seeded guilds have no such item — so a literal rule makes **every seed
unwinnable**. Rules must treat seeded guilds as always available:

```python
required = [guild_item_name(g) for g in needed_guilds if g not in seeded_guilds]
```

Obvious in hindsight; the kind of thing that only shows up when you try to generate.

---

## 6. Checks

Semantics matter more than names. **All win-checks are "at least":** winning at rank *R* with pair
*(A,B)* satisfies rank checks ≤ *R*, both faction checks, and the pair check.

| Group | Count | Condition | Notes |
|---|---|---|---|
| **Pair ladder** | 21 | Win with pair *(A,B)*, any rank | The meat of the seed. Rank-agnostic. |
| **Difficulty ladder** | 10 | Win at rank ≥ *n*, any pair | `WinVillager`…`WinRegent`. Pair-agnostic. Cascade-friendly. |
| **Faction** | 7 | Win a run including guild *G* | The 7 majors; Arcane and Rogues dropped in row 106. Implied by pair checks; ticks free. Arcane/Rogues folded in here — see §11.1 note |
| ~~Faction unlock~~ | — | *removed* | An "unlock Arcane" check fires when the item arrives — a free check caused by an item, not by play. Folded into Faction (§11.1 note) |
| **Milestone** | 9 | Reach Dwelling / Hamlet / … / Metropolis | `MilestoneManager.CompleteCurrentMilestone`. **Discrete**, so it is a legitimate check; gives ~5–6 free checks spread across a run and partial credit on a loss |
| **Milestone at rank** | 9 | Reach milestone *i* at rank ≥ *i+1* | One per rank of the climb — see below |
| **Quest type** | 10 | Complete each council quest the game can offer (row 107) | One-shot per type. Several (`UseSpells`, `BuildBlueprints` and others) **require a mechanic item**, giving mechanics real logic weight |
| **Endless** | 1 | Reach endless | Deliberately one check: depth checks would pay for time in the degenerate endgame |
| **Shop caches** | 20 | Buy an AP item from a shop | Missable, `EXCLUDED` from progression — §8 |
| **Ruins caches** | *(v2)* | Activate a ruins-style AP item on the map | §8. Deferred: needs map-data surgery, and vanilla already gets it wrong |
| **Full clear** | 2 | Win all 21 pairs; win all 21 at rank 10 | `WinAll21Combos`, `WinAll21CombosRank10` |

Total: **83 locations**. Every one is a real, observable game event with a named symbol in §2. No
padding. Ruins would add 10 in v2 and nothing else in the design changes.

**Why milestones are the best addition:** a run passes through 5–7 city sizes, so checks arrive
*spread through* the 30 minutes instead of all landing at the win screen. A failed run at Hamlet still
pays out — which matters, because at the observed 70% win rate a player will eat roughly 10 failures
over a full seed, and "30 minutes, nothing" is how a randomizer loses its audience.

### Milestone-at-rank must escalate, not sit at a flat threshold

A flat "rank ≥ 5" would be a pacing bug: the first winning run at rank 5 passes through Hamlet *and*
Village *and* … *and* Metropolis, so **all 9 checks would fire in the same 30 minutes** — a burst, which
is precisely the problem milestone checks were added to solve. So the required rank escalates with the
milestone:

```
Dwelling ≥2  Hamlet ≥3  Village ≥4  SmallTown ≥5  LargeTown ≥6
SmallCity ≥7  BigCity ≥8  CapitalCity ≥9  Metropolis ≥10
```

One check per rank of the climb. Matches the real rank histogram (1 win at each rank on the way up),
so the ladder pays out steadily instead of in one lump.
Deliberately **not** checks: building placed, score reached, weeks survived. Those are continuous
variables, and making them checks turns a strategy game into a checklist treadmill.

---

## 7. Items

Your list, mapped to game symbols, with a count budget. **The item is a *grant*, not an individual
building** — this is what keeps `len(items) ≈ len(locations)`.

| Item family | Mechanism | Suggested count |
|---|---|---|
| `Rank Up` | `ProgressionRank` / `HighestAccessibleRank` / `Ranks` mechanic | 10 |
| `Guild: <name>` | `UnlockStateController.IsGuildUnlocked` | 9 (7 major + Arcane + Rogues) |
| `Building grant: <guild><tier>` | `IsBuildingUnlocked` batch from `GuildUnlockConfig.GetUnlocksForLevel` | ~30–40 |
| `Heirloom grant: <pack>` | `IsHeirloomUnlocked` batch | ~15–25 |
| `Councillor: <name>` | `IsCharacterUnlocked` | 15 |
| `Mechanic: <name>` | `IsMechanicUnlocked` (Shop, Potions, Blueprints, Council, Dismisses, Endless, paints, Skip, Ranks) | ~14 |
| `Heirloom slot` | `HeirloomSlotCount` | 2–3 |
| `Consumable slot` | `ConsumableSlotCount` | 2–3 |
| `Shop slots` | `ShopConfig.numIndividuals` / `numPacks` | 2–4 |
| `Pack kind: <kind>` | gate which of the 16 `AvailablePacks` may roll | 4–6 |
| `Reroll / Remove / Dismiss` | `ScoreController.ChangeRerolls` etc. + base counts | 3 |
| `Potion/blueprint kind` | mechanics + rarity gating on blueprint packs | 3–5 |
| ~~Boons / curses~~ | **deferred out of v1** (§9) | — |

**Take the unlock taxonomy from `GuildUnlockConfig`, not from your own imagination.** It already
defines `StartingBuildings`, `StartingHeirlooms`, `StartingCharacters`, `StartingMechanics`,
`UnlockThresholds` and `GetUnlocksForLevel` per guild. The item list *is* those levels. Days saved,
and the result will feel like the game rather than like a mod bolted onto it.

**Item budget check:** this is arithmetic, not taste — **items cannot outnumber locations.**

```
locations                      83   (21 pairs + 10 difficulty + 7 faction + 2 faction-unlock
                                    + 9 milestones + 9 milestone-at-rank + 12 quest types
                                    + 10 caches + 1 endless + 2 full-clear)
unavoidable progression items  15   (9 Rank Up + 6 guild unlocks)
                             ----
left for everything else      ~68
```

And the *maximum* possible building grants, if taken per guild level, is:

```
7 major guilds × 10 levels + Neutral × 14 levels = 84 grants
```

**84 grants for 68 slots — per-level is still impossible, but four bundles per guild now fits**
(roughly levels 2 / 4 / 7 / 9), up from three when the location list was 74. Each check we added buys
finer unlock granularity.

The split itself is a **weighted allocation over one fixed location list** — not three worlds. One
location list, three item-pool presets, gated on an `item_bias` yaml option:

```python
ITEM_BIAS = {                       # each preset sums to 68
    "content":  {"buildings": 34, "heirlooms": 14, "councillors": 3,  "mechanics": 6,
                 "slots": 4,  "shop": 2, "packs": 2, "potions": 3},
    "balanced": {"buildings": 24, "heirlooms": 10, "councillors": 8,  "mechanics": 10,
                 "slots": 6,  "shop": 3, "packs": 4, "potions": 3},
    "systemic": {"buildings": 10, "heirlooms": 6,  "councillors": 15, "mechanics": 14,
                 "slots": 8,  "shop": 6, "packs": 6, "potions": 3},
}
# invariant, unit-tested: 15 (rank+guild) + sum(ITEM_BIAS[bias]) == len(locations) == 83
```

Fixed + guild = 15 in every bias, so each preset's non-fixed buckets must sum to
`len(locations) - 15`. Any shortfall is padded with trailing content unlocks; any overflow is trimmed
from the largest bucket. **Because the location list does not change, logic is identical across
biases** — only the item pool varies. That is what keeps the option cheap.

Test matrix worth pinning in CI: 3 biases × 2 goals × `{5, 10, 21}` = 18 generations, asserting
`len(itempool) == len(locations)` and full generation success.

---

## 8. Shop and ruins caches

Both are **one-shot locations that hold an AP item** — the player spends in-game resources to
*receive* a check, and gets whatever the multiworld put there (often someone else's item). This is
the classic shop-location pattern, and it is the strongest part of your idea: it turns currency,
which otherwise has no cross-run meaning, into AP progress.

- **Shop caches: 20 per seed, on the normal shop roll, genuinely missable.** No scheduling, no
  guarantee, no rate limiting. Each appears as an ordinary shop option; buying it consumes it forever.
- *(Superseded by row 139: an unbought cache returns, so none can be lost, and they may now hold
  progression other than difficulties and the Council.)* **Safety guard (required):** a missable location must never hold a **progression** item, or the
  multiworld can softlock on a shop roll. Cache locations are marked
  `LocationProgressType.EXCLUDED`, so the filler algorithm will never place a goal-critical item there.
  Content unlocks (building and heirloom grants) *are* excluded-safe — nothing in the goal needs them,
  since the goal is guilds + ranks + wins — so the world biases those into caches. Desirable, never
  critical. This is what makes "missable" a design choice rather than a bug.
- **Unpurchased caches re-enter the bag.** A cache offered and not bought returns on a later visit;
  only a purchase consumes it. Otherwise "missable" degrades into "lost because you were 3 gold short",
  which is a worse feeling than never seeing it.
- **Ruins caches:** deferred to v2.

**Risk, flagged honestly:** ruins require touching the procedurally-generated map data, which
ComboMod's own notes describe as the fiddliest part of the codebase (`MapFixPatches`, plateau
coordinate loss, 106-vs-2 discrepancies). Shop caches are *much* lower risk (`ShopManager.Populate`
+ `PackManager` pack injection) and deliver 90% of the value. **Decision: shop caches in v1, ruins in
v2.** If ruins prove painful later, the idea can be re-expressed as a rare extra pack that always
contains an AP item — no map surgery.

---

## 9. Boons and curses — deferred to v2

Agreed out of v1: filler is plain unlocks for now, revisit once the core loop is proven. The sketch is
kept here so the idea isn't lost.

Your instinct — "base of just unlocks, with an optional boon/curse system" — is right, and it is
filler with teeth: something that is neither dead weight nor a progression requirement.

Design sketch: a boon/curse is a **modifier on a `GameTag`** applied through the same stat-tuning
path ComboMod already exposes (`ComboModApi.Tune`-shaped: `Cooldown`, `Multiplier`, `Range`,
`Money`, `Rarity`, `RollChanceMultiplier`). Examples:

```ini
guild.agricultural.Multiplier  +15%      # boon
building.Apiary.Cooldown       +1        # curse
draft.rare                     -5%       # curse
shop.heirloom                  +3        # boon
```

- Boons and curses **come in matched pairs from a shared pool**, so neither side is a strict win.
- Must be **declarative and reversible** — same discipline as ComboMod's packs, so a bad balance
  decision never corrupts a save.
- Keep the effect surface to Tier-1 stats only (never touch `GameTag` identity — new enum values
  break saves for unmodded clients).

**Caution:** curses that reduce your available draft pool are the one thing that can soft-lock a run.
Any curse that touches `RollChanceMultiplier` must respect the vanilla trap — a weight of exactly
`0` is *unremovable*, so suppress with an epsilon and keep a floor on pool size.

---

## 10. Death, failure and abandonment

- **Failed run** (missed milestone score, or out of weeks): no check, no penalty, run restarts. The
  client must detect the failure transition (ending screen without a victory) and reset per-run state
  cleanly — do *not* send anything.
- **Abandoned run** (restart from menu): same. Distinguish these two only for logging and stats, not
  for AP semantics.
- **Victory**: `VictoryScreenSequence.Show` → `VictoriesState.AddVictory` is the single hook that
  means "this run counted". Everything in §6 hangs off that plus `AchievementsHandler.Achieve`.
- **DeathLink**: possible but harsh — a 30-minute run is a big thing to lose to someone else's
  mistake. Default **off**, and if enabled, only send on *failure* (not on abandonment), and never
  receive while mid-run at a late milestone. I'd leave it out of v1.

---

## 11. Data contracts

IDs are **string-keyed and pinned**. Combolands patches frequently and `GameTag`/`GamePieceCategory`
integers are both unstable in meaning and *sparse* (§2), so nothing numeric crosses the boundary except
behind a generated, hash-checked table.

### 11.1 Location IDs

Deterministic, human-readable, and canonicalised — the pair key is always the two guild names
**alphabetically ordered**, because `VictoriesState` stores `GuildA`/`GuildB` in play order, not sorted,
and `VictoryInfo.AreGuildsEqual` exists precisely because that ordering is not guaranteed.

```
Pair.<A>.<B>              21   Pair.Agricultural.Martial      rule: Guild A ∧ Guild B
Rank.<n>                  10   Rank.7                         rule: 6 rank items ("win at rank ≥ 7")
Milestone.<M>              9   Milestone.Hamlet               rule: True
MilestoneAtRank.<M>        9   MilestoneAtRank.Hamlet         rule: (rank(M) - 1) rank items
Quest.<Type>              12   Quest.UseSpells                rule: True ∧ Mechanic.Potions
Faction.<G>                9   Faction.Arcane                 rule: Guild GCache.Shop.<01..20>       20   Cache.Shop.03                  rule: True (01-10 original ids; 11-20 appended, row 152)
Endless.Reach              1   Endless.Reach                  rule: Mechanic.Endless
Clear.AllPairs             1   Clear.AllPairs                 rule: all 21 Pair locations
Clear.AllPairsRank10       1   Clear.AllPairsRank10           rule: all 21 Pair ∧ Rank.10
                       ----
                          83
```

### 11.1 note — Arcane and Rogues

`Unlock.Arcane` / `Unlock.Rogues` were on the original check list. Under AP-authoritative gating they
have a problem: `IsGuildUnlocked(Arcane)` only becomes true when the player *receives* `Guild.Arcane`, so
the check is completed by an **item**, not by play. That is legal AP (an event location gated behind its
own item) and it won't deadlock as long as the guild item isn't placed at its own event — the rule
handles that for free. But it is a check that costs nothing, i.e. near-filler.

So the list above folds them into `Faction.<G>` — "win a run with Arcane" — which is a real check. The
count is unchanged at 83 either way (9 faction checks vs 7 + 2 free ones).

### 11.2 Item IDs

```
Rank Up                    9   fungible; raises max accessible rank by 1; any order
Guild.<Name>               6   the 4 non-seeded majors + Arcane + Rogues
Buildings.<G>.<tier>      ~28  see §11.3 — the granularity fork
Heirlooms.<G>.<tier>      ~12
Councillor.<Name>        ≤15   IsCharacterUnlocked
Mechanic.<Name>          ≤17   IsMechanicUnlocked
Slot.Heirloom / .Consumable    +1 each
ShopSlot.Individual / .Pack    +1 each
PackKind.<Kind>            ≤6   which AvailablePacks may roll
PotionKind.<Family>        ≤5   paint / spell / blueprint families
Utility.Reroll / .Remove / .Dismiss   +1 each
```

### 11.3 Grant kinds and their mechanisms

| `grants.kind` | Client effect | Harmony target |
|---|---|---|
| `rank` | max accessible rank +1 | `VictoriesState.HighestAccessibleRank` |
| `guild` | guild selectable | `UnlockStateController.IsGuildUnlocked` |
| `tag_batch` | named tags become draftable | `IsBuildingUnlocked` / `IsHeirloomUnlocked` |
| `councillor` | councillor available | `IsCharacterUnlocked` |
| `mechanic` | mechanic enabled | `IsMechanicUnlocked` |
| `slot` | base slot count +1 | `HeirloomSlotCount` / `ConsumableSlotCount` base |
| `shop_slot` | shop offers +1 | `ShopConfig.numIndividuals` / `numPacks` |
| `pack_kind` | pack allowed to roll | pack roll filter (`PackManager`) |
| `utility` | base reroll/remove/dismiss +1 | `ScoreController` base counts |

**The `item_bias` option forces a fork here — decided: `tag_batch`, resolved at runtime.**

`GuildUnlockConfig.GetUnlocksForLevel` returns buildings *and* heirlooms together per guild level. The
original plan was to extract that table and ship it in `slot_data`. **It doesn't need to be shipped:**
the item is `(guild, tier)` and the **game resolves the tag list itself at runtime**. That is strictly
better than a bundled table — no drift across patches, no build-hash fragility, no extraction.

Buildings and heirlooms are separable because their `GameTag` values occupy distinct ranges (buildings
~101–270, heirlooms ~500+, confirmed against a real save's `UnlockedBuildings` / `UnlockedHeirlooms`).
So the client classifies a level's tag list by range when it needs the split.

> This supersedes the earlier framing where extraction was a blocker. Extraction is now **optional
> polish** — nice item names and tooltips, nothing structural.

Bundling: each guild's unlock levels are partitioned into **four contiguous bundles**
(`Buildings.<G>.T1..T4`, roughly levels 1–2 / 3–4 / 5–7 / 8–10), with heirlooms bundled separately.
Canonical ordering is (guild alphabetical, tier ascending) and the world takes the first *N* bundles for
the chosen bias — deterministic, and no per-seed invention of IDs.

### 11.4 Exactly one source of unlocks

**Under AP authority the client must suppress vanilla progression**, or a handful of runs will silently
unlock everything regardless of what the multiworld sent. Specifically: `UnlockStateController.AddXp`,
`AddUnlockValue`, `AddAccumulatedUnlockProgress`, `UnlockState.AddToUnlockTargetValue`, and
`GameController.AddToUnlockedMidRun` all mutate `UnlockState` and must become no-ops.

Side effect worth having: **`Unlocks.save` is then never written by AP play.** The player's profile stays
byte-identical save for its own vanilla use.

### 11.5 `slot_data`

```jsonc
{
  "protocol": 1,
  "game_build": "6000.0.66f2/24951781",   // client refuses to run on a mismatch
  "seeded_guilds": ["Agricultural", "Commercial", "Martial"],
  "required_pairs": ["Pair.Agricultural.Martial", "…"],  // the N the goal needs
  "goal": "pairs",
  "rank_ups_required": 9,
  "tag_table_hash": "sha256:…"            // only if tag_batch is used
}
```

### 11.6 Client state — minimal and derivable

```csharp
sealed class ApState {
    // the only authoritative data
    HashSet<string> Checked;    // location ids already sent
    List<string>    Received;   // item ids, index = AP item index

    // everything else is a pure function of Received — never stored, always recomputed
    int  RankUps            => Received.Count(i => i == "Rank Up");
    var  Guilds             => Received.Where(IsGuild).ToHashSet();
    var  Tags               => Received.SelectMany(TagsFor);
    int  HeirloomSlots      => Base.HeirloomSlots + Received.Count(i => i == "Slot.Heirloom");
    // …
}
```

**Invariant: `Received` is the only source of truth; every grant is recomputed from it on load.**
That makes reconciliation trivial, makes a corrupted sidecar a non-event, and makes it impossible for
drift between "what I think I have" and "what the server sent" to persist.

Reconciliation on connect: re-send `Checked` entries the server hasn't acknowledged, then apply
`Received[server_index..]` in order. Never re-apply an item twice; never trust local state over server
state.

### 11.7 Goal, and a correction

Earlier I proposed a **client-side count goal** for `pairs_required`. That was wrong-headed: if the goal
lives in the client, generation cannot guarantee it is reachable, and AP's completion analysis is blind
to it.

Instead, **the world selects the required pair subset at generation**, puts it in `slot_data`, and sets
`completion_condition` to those locations plus `Rank.10`:

```python
self.multiworld.completion_condition[player] = (
    lambda state: state.can_reach("Rank.10", player)
    and all(state.can_reach(p, player) for p in required_pairs)
)
```

All 21 pair locations still exist as checks; the surplus ones are simply optional. Generation-side
reachability analysis now covers the goal exactly, and the client only *displays* progress.

### 11.8 Logic tree

One region (`Menu`) containing one region (`Run`) with per-location rules — the whole world is flat
because AP cannot model a 30-minute skill run and should not pretend to:

```
Menu  ──►  Run   (all 83 locations live here, each with a rule from §11.1)
```

No progression items are placed behind a location whose rule is unsatisfiable at generation time, which
is exactly what the rule set above encodes.

---

## 12. Risks (current)

| # | Risk | Severity | Mitigation |
|---|---|---|---|
| 1 | **Run budget** — ~15 h for a full seed at the observed 70% win rate | High, accepted | `pairs_required` slider; default 21 but the 5/10 presets exist for a reason |
| 2 | **Rank items arriving late** leaves the player replaying easy pairs — safe but flat | Medium | Progression balancing; ranks are 9 items in an 83-item pool so they can be weighted early |
| 3 | **Shop cache injection** could disturb normal pack rolls | Medium, unverified | §18; fall back to a dedicated pack that always holds a cache |
| 4 | **Build hash drift** after a game patch silently breaks ID mapping | Medium | `game_build` in `slot_data`; client refuses to run on mismatch rather than corrupt progress |
| 5 | **Two-three hours of design guidance lost if `tag_batch` is rejected** | Low | §11.3 — guild-tier bundles are a documented fallback |

Resolved during design: endgame degeneracy (single endless check), pacing bursts (milestones + quest
types + caches), map-ruin fragility (deferred), cross-run state (predicate patches + suppression, §11.4),
skill gates (orthogonal ladders).

---

## 13. Decisions log

| # | Question | Decision |
|---|---|---|
| 1 | Model | **A — Unlock Randomizer** |
| 2 | Check shape | **Two orthogonal ladders** (pair rank-agnostic, difficulty pair-agnostic) |
| 3 | Goals | **Two compound goals**: `rank10`, `pairs` + `pairs_required` slider |
| 4 | Goal mechanism | **World picks the required pair subset at generation** (§11.7), not a client-side count |
| 5 | Opening loadout | **3 guilds, randomised per seed**; skill dominates unlocks |
| 6 | Item budget | **`item_bias`**, three presets over one fixed location list |
| 7 | Existing profile | **AP-authoritative, save untouched, achievements neutered** (§15) |
| 8 | Location count | **83** — 12 quest types + 9 escalating milestone-at-rank checks replaced the invented stubs |
| 9 | `pairs_required` units | **Absolute** (5/10/21) |
| 10 | Endless checks | **1** — reach endless |
| 11 | Caches | **10 shop caches**; ruins deferred to v2 |
| 12 | Boons/curses | **Deferred to v2** |
| 13 | Arcane/Rogues | **Folded into `Faction.<G>`** (win with them) rather than free auto-completing unlock checks |
| 14 | Grant granularity | **`tag_batch`**, resolved by the game at runtime — no shipped tag table |
| 15 | Cache timing | **Normal shop roll, missable**; cache locations `EXCLUDED` from progression (§8) |
| 16 | Faction checks | **Kept** as freebies; they mirror the game's own guild achievements |
| 17 | Gold mechanic | **Not an item; always available** (rehearsal 2026-12-11). Gating it removed gold income, the gold counter and every shop purchase. |
| 18 | Mechanics a seed never sends | **Available from the start**, via `slot_data.free_mechanics`. The pool takes the first N mechanic items per bias, so the rest could never arrive (§19.9 rule 9). |
| 19 | Guild starting mechanics and councillors | **Granted with the guild**, like starting buildings (vanilla `UnlockState` does the same). The shop also has a floor: Heirlooms if no shop card mechanic is available. |
| 20 | Profile | **Each AP slot is a brand-new save**: `StateSaver.PATH` is redirected to `archipelago/<slot>/` while a slot is configured, and the tutorial is marked done on a new slot's profile. The real profile is never read or written under AP. Supersedes the "save untouched" half of row 7. A new profile also starts at 5 runs started, for the full landmark pool and unscripted skip rewards. |
| 21 | Rerolls and removes | **Locked until found.** Two single unlock items, `Mechanic.Rerolls` and `Mechanic.Removes`. They replace the dud `Mechanic.Shop` and take the slot Gold freed. Both sit in the first six mechanics so every bias ships them, and the `RerollTimes` / `RemoveBuildings` quest checks require them. Client-only `Utility.*` handlers go. **While locked, every gain is dropped** at `ScoreController.ChangeRerolls` / `ChangeRemoves` (positive deltas only), with a visible and audible cue: the game's own `StatDown` sound, plus a floating "locked" marker at the source where one exists (building/heirloom), else near the counter. **Offers you pay for or choose are hidden while locked**: shop reroll/remove buttons (as vanilla does for Dismisses), `SmallRerolls`/`SmallRemoves` filtered from skip-shop and quest reward draws, and the skip-a-building button hidden when its reward type is locked. Passive gains (milestone rows, building/heirloom effects) are dropped with the cue. The map screen's reroll/remove buttons are hidden while locked (as vanilla does for Dismisses) and appear as soon as the item arrives. *(Implemented 2026-12-11; seen in game.)* |
| 22 | Councillors and quests | **3 councillors seeded per slot**, like guilds (`slot_data.seeded_councillors`), and removed from the item pool. Vanilla starts with none, and quests need `Council` plus at least 3 unlocked councillors (`ConsumablesPool` favour roll, `GenerateQuests` indexes 3 votes). **All 12 quest checks require `Mechanic.Council`.** No client guard: seeding makes the under-3 case unreachable. *(Implemented 2026-12-11; awaiting a live test.)* |
| 23 | Mechanics in every seed | **All 14 mechanic items ship in every seed, whatever the bias**; `item_bias` only shifts the non-mechanic categories. Supersedes row 18 for mechanics (`free_mechanics` stays as a safety net, normally empty). The pool grows to make room: 8 new locations (row 24), so every bias spends 62 non-mechanic items. *(Implemented 2026-12-11; awaiting a live test.)* |
| 24 | The win ladder | **A win-count ladder, `Wins.1` … `Wins.8`**: the Nth victory in this slot, any pair, any rank, always in logic. Derived from itself on the client (the next unchecked rung is this win's number). 83 → 91 locations and items. *(Implemented 2026-12-11; retired by row 90.)* |
| 25 | Shop Refresh | **An ordinary unlock, non-progression**: `Mechanic.ShopRefresh`, shipped in every seed like the other mechanics. The client hides the button and refuses the press while locked. The win ladder grows to `Wins.9` to keep items equal to locations. *(Implemented 2026-12-11; awaiting a live test.)* |
| 26 | Heirloom and consumable slots | **Runs start with 1 of each**, not vanilla's 6 and 3. Every seed ships 5 `Slot.Heirloom` + 2 `Slot.Consumable` (non-progression), so finding them all restores vanilla. The client sets each panel's starting count, and adds a slot immediately when one arrives mid-run; a continued run keeps its saved count. `Consumables` is always on under AP, so the consumable panel and its one slot exist from the first run (vanilla derives it from Blueprints/BuildingSupplies/Potions, which hid the slot). The `slots` bias bucket is gone (redistributed), and the win ladder grows to `Wins.16` to keep items equal to locations. *(Implemented 2026-12-11; seen in game.)* |
| 27 | Potion kinds | **Dropped.** `PotionKind.Paint/Spell/Blueprint` duplicated `Mechanic.BuildingSupplies/Potions/Blueprints`, which every seed now ships; the game has no finer family split to gate. Their slots go back to the bias buckets. *(Implemented 2026-12-11; awaiting a live test.)* |
| 28 | Pack kinds | **4 × `Progressive Blueprint Pack`** (Common → Uncommon → Rare → Masterwork), on top of `Mechanic.Blueprints`. `PackKind.Heirloom` and `PackKind.Councillor` dropped (duplicated their mechanics). Quest-reward packs filtered through the same gates (vanilla ignores unlocks there). A shop visit where no pack can roll shows no pack slots, instead of crashing on an empty bag. *(Implemented 2026-12-11; awaiting a live test.)* |
| 29 | Shop slots | **Vanilla minus what you're missing.** Every seed ships 2 `ShopSlot.Individual` + 2 `ShopSlot.Pack`. Each visit shows vanilla's `ShopConfig` count for that visit minus the shop-slot items not yet found: at least 1 single card; packs may reach 0. *(Implemented 2026-12-11; seen in game.)* |
| 30 | `item_bias` | **Retired.** Once mechanics, slots, shop slots and packs were fixed, it only split buildings/heirlooms/councillors, barely differed between presets, and anything a preset left out stayed locked for the whole seed. Every seed now ships all content: 34 building bundles, 14 heirloom bundles, every unseeded councillor. 45 fixed + 60 content = 105 items; the win ladder runs to `Wins.22` to match. *(Implemented 2026-12-11; option since removed.)* |
| 31 | Milestones at rank | **Retired** (all 9). They overlapped the `Rank.N` ladder and read as filler. Their slots pay for the new checks in rows 32+. Location ids are positional, so removing them renumbers later locations: fine before the first real seed, never after. *(Implemented 2026-12-11; since retired.)* |
| 32 | Endless depth | **`Endless.1`, `.3`, `.5`, `.10`, `.15`** (reach Endless I/III/V/X/XV), plus the existing `Endless.Reach`; all need `Mechanic.Endless`. XV is the game's own second win screen. Read from `MilestoneManager.EndlessIndex` in the existing milestone hook. *(Implemented 2026-12-11; seen in game.)* |
| 33 | Temple | **`Temple.Complete`**: the South Wing (last of North → East → West → South) is built. Logic: Civic (seeded or found) + `Buildings.Civic.T3`: the client's placement log showed all four wings on Civic level 5 (2026-12-11). *(Implemented 2026-12-11; seen in game.)* |
| 34 | Collections | **`Collection.Bookshelf`** and **`Collection.JewelleryBox`**: fire on the transform itself (a full Bookshelf/Jewellery Box is unequipped and creates Book of the Seven Guilds/Lost Crown), not on owning the reward item, which can also be drafted. Logic: Heirlooms + 1 `Slot.Heirloom` + every heirloom bundle (conservative; the client logs where books, gems and containers resolve). *(Implemented 2026-12-11; seen in game in part: the Jewellery Box has fired, the Bookshelf not yet.)* |
| 35 | Gold | **Hoarding checks: `Gold.Hold.30/60/100/200/500`** (hold that much gold at once). No item requirements (Gold is always available). 200 and 500 are `EXCLUDED` (filler only) until real gold numbers are seen, so no progression can be stranded there; the client logs peak gold per run for tuning. *(Implemented 2026-12-11; seen in game.)* |
| 36 | Arcane and Rogues | **`Unlock.Arcane`** / **`Unlock.Rogues`**: the first Wizard / Spymaster vote in any run (vanilla's unlock trigger; under AP the guild items stay the real unlock). Logic, either vanilla route: Arcane = Council + (`Councillor.Wizard` or the Jewellery Box route, since Lost Crown gives a Wizard favour); Rogues = Council + (`Councillor.Spymaster` or `Councillor.Witch`, whose quest offers the first Spymaster favour). *(Implemented 2026-12-11; seen in game.)* |
| 37 | Paying for rows 31-36 | -9 milestone-at-rank, +15 new checks: the win ladder shrinks from 22 to 16 to keep items equal to locations. Every item any rule references is classified progression. *(Implemented 2026-12-11; awaiting a live test.)* |
| 38 | Councillor top tiers | **`Council.<Name>`** for all 15 councillors: a vote takes them to their top tier in a run. Tier n needs n votes and the top tier is the number of effect lines (`CouncilCharacterData.EffectStrings`), read at runtime. Logic: Council + that councillor (seeded ones are free). *(Implemented 2026-12-11; seen in game.)* |
| 39 | Filler | **`Gold Purse`**: +10 gold on arrival during a run, or at the next run start. The pool is padded with Gold Purses up to the location count, so new checks never need item bookkeeping again. *(Implemented 2026-12-11; awaiting a live test.)* |
| 40 | Neutral heirlooms | **`Heirlooms.Neutral.H1/H2` added.** The client claims every track's content, Neutral's included, but only the seven majors had heirloom bundles, so any Neutral heirloom was locked for good. The client now logs each guild's heirloom count; if Neutral has none, both items report "resolved to no tags" and come out again. *(Implemented 2026-12-11; awaiting a live test.)* |
| 41 | Wizard and Spymaster | **Earned, never items or seeded.** The `Unlock.Arcane` / `Unlock.Rogues` check *is* the permanent unlock, as vanilla's first vote is: the client grants that councillor for the slot once the check is done. Logic: Arcane via the Jewellery Box route, Rogues via the Witch; their `Council.*` top tiers follow the same routes. *(Implemented 2026-12-11; seen in game.)* |
| 42 | Paint | **One `Mechanic.Paint` item gates every paint**, replacing `Mechanic.RainbowPaint` / `Mechanic.GhostPaint`. Blue still also needs Dismisses and Purple the Wizard, as in vanilla. The client filters paints out of the building-supply pool while locked; explicit paint makers (Painter's Stall, the Artist's votes) still produce paint rather than crash on an empty roll. *(Implemented 2026-12-11; awaiting a live test.)* |
| 43 | Heirloom packs | **2 × `Progressive Heirloom Pack`** (Small, then Big) on top of `Mechanic.Heirlooms`, mirroring the blueprint packs; enforced by the same pack gate. *(Implemented 2026-12-11; awaiting a live test.)* |
| 44 | Rank Up name | **Renamed `Progressive Difficulty`**: clear to non-players in the multiworld feed and consistent with the progressive pack items. The client still names the game's rank ("Yeoman (rank 2) now selectable"); the summary shows "Max difficulty Yeoman (2/10)". *(Implemented 2026-12-11; seen in game.)* |
| 45 | Collection checks stay in logic | **Kept in logic** (Alice, 2026-12-11) despite an open risk: the placement log found no books, Bookshelf or Jewellery Box on any track level, so they come from guild starting lists or never unlock. The `piece:` log (claimed/granted state at startup) settles it; fix the row 34 rule from that data before the first real seed if needed. Affects `Collection.*`, `Unlock.Arcane`, `Council.Wizard`. |
| 46 | Collections need the Antiquarian | The collection rule (and so `Unlock.Arcane` / `Council.Wizard`, which reuse it) also requires `Mechanic.Council` + `Councillor.Antiquarian`, the heirloom councillor: later in logic, less punishing. A seeded Antiquarian satisfies it. |
| 47 | Starting heirlooms | **Claimed for every guild, granted with the guild.** The client never read `StartingHeirlooms`: they fell through to vanilla, so a vanilla starts-unlocked guild's book (Agricultural) appeared without that guild, and other guilds' books never did. Heirlooms only; other guilds' starting *buildings* stay unclaimed, since they may hold nature/crop tags every draft needs. Consequence for logic: `Collection.Bookshelf` also needs all seven major guilds (one book each; seeded ones free). Lost Crown and Book of the Seven Guilds only ever come from the transform, which is what the checks key on. |
| 48 | Neutral is always held | Measured: the Bookshelf, the Jewellery Box, the Uncommon Tome and nine gems are in **Neutral's `StartingHeirlooms`**; each guild's book is in that guild's. Neutral is never seeded or sent, so the client now treats it as always held and grants its starting content, as vanilla does. The collection rule drops the every-heirloom-bundle requirement: Jewellery Box = Heirlooms + 1 slot + Council + Antiquarian; Bookshelf = that + all seven major guilds. Resolves row 45's open risk. |
| 49 | Progressive guilds | **One progressive item per guild**, so a building bundle can never arrive before its guild. Each copy is the next step: guild → T1 → H1 → T2 → T3 → H2 → T4. Seeded guilds skip the first step (6 copies, others 7); `Progressive Neutral` has 8 (heirlooms only, row 52). Arcane and Rogues stay single `Guild.*` items. The separate `Guild.*`, `Buildings.*` and `Heirlooms.*` items are gone. Logic counts copies (Temple: Civic up to T3). The step order is sent in `slot_data.guild_steps`. Supersedes the bundle items of rows 30 and 40. *(Implemented 2026-12-11; seen in game.)* |
| 50 | Splitting tracks | Neutral's six building steps and every heirloom half are split by **content**, not by level: `Buildings.Neutral.T4` had resolved to no tags, because Neutral's track has no buildings at all (row 52). Majors keep the level-weighted 4-tier split (the Temple rule is measured on it). The client logs every step's size at startup (`bundles:` lines) so an empty step is visible immediately. |
| 51 | Stockpiles | **`Hold.<Rerolls/Removes/Dismisses>.10/20/100`**: hold that many at once (dismisses are the game's name for bans). Each needs its own mechanic item. The 100 tier is `EXCLUDED` (filler only), like the top gold hoards. *(Implemented 2026-12-11; seen in game.)* |
| 52 | Neutral, measured | `GetUnlocksForLevel` is **cumulative**, so the earlier per-track heirloom counts (137 for Neutral, 30 per major) were inflated by repeats. Distinct: **Neutral 22 heirlooms and no buildings**, each major 5 heirlooms. `Progressive Neutral` is therefore eight heirloom parts (2-3 each, like the majors' halves). Neutral's vanilla starting mechanics (Heirlooms, Blueprints, BuildingSupplies, GoldPerWeekEarly) are not granted by holding Neutral: anything the seed sends as an item stays an item. |
| 53 | Two paint unlocks | Splits row 42: **`Mechanic.BasicPaints`** (Red, Gold, Green, White; Blue also needs Dismisses, Purple the Wizard) and **`Mechanic.AdvancedPaints`** (Rainbow and Ghost), independent of each other. As in vanilla, paints only roll as supplies with Building Supplies. Explicit paint makers (Painter's Stall, the Artist) always produce a basic paint, even before Building Supplies, since an empty roll would crash. *(Implemented 2026-12-11; awaiting a live test. Superseded in new seeds by row 149's Progressive Paints chain; legacy items stay supported.)* |
| 54 | Council comes early | `Mechanic.Council` is an Archipelago **early item**: placed somewhere reachable from the start. Every councillor, seeded ones included, does nothing until it arrives, and 31 checks wait on it. Logic treats the whole win ladder as reachable from the start, so Council is also barred from every `Wins.N` past the second and from `Gold.Hold.100` (60 is easy in practice, per Alice). A councillor can still occasionally arrive first. |
| 55 | Councillor packs | **2 × `Progressive Councillor Pack`** (Small, then Big) on top of `Mechanic.Council`, mirroring the heirloom packs. The game also wants more than five councillors before a Big pack rolls. *(Implemented 2026-12-11; awaiting a live test.)* |
| 56 | Win ladder pacing | **Later wins expect more `Progressive Difficulty`** in logic: wins 1-2 none, then one more copy every two wins (15-16 expect seven). Supersedes row 24's "always in logic". Purely pacing: the checks still fire on any win, but a key item can no longer sit on the 16th win while logic calls it reachable from the start. |
| 57 | `shuffle_building_tiers` | **Option, off by default.** Redeals each major guild's buildings among its own four tiers, keeping tier sizes. The world sends only a seed (`slot_data.building_tier_seed`, 0 = off); the client deals, since the world has no tag table. The Temple then needs Civic up to T4, since a wing can land in any tier. *(Implemented 2026-12-11. Live-checked the same day: per-tier counts of new buildings match vanilla, the four Temple wings spread across T1–T4, and runs start cleanly. Extended by row 66.)* |
| 58 | Shuffle across factions | **Option, off by default: buildings and heirlooms change home faction** (Alice, 2026-12-11), so picking Marine can draft farms. Goal: strange synergies and unusual play, and a harder game. They keep their own effects and categories; only which faction drafts them moves. Not merely shuffled unlocks, which would bring back dead items. Hooks found: `BuildingPool.InitializePool` filters on `GetBehaviourMajorCategory`; `_BuildingBehaviour.CanAddToDraftingPool` checks `GameController.IsGuildCategorySelected(_majorCategory)` (and, for advanced buildings, a count built of that category); 34 heirloom files call `CheckCanAddToDraftingPoolGuild` with a hardcoded guild. To settle: what happens to the Temple, guild books and starting buildings, and whether swaps preserve rarity. *(Decided; not implemented yet. Proposed for after the 2026-12-12 multiworld, since it changes drafting.)* |
| 59 | A win credits Capital City | `Milestone.CapitalCity` fires on **victory** (Metropolis did too at first; removed in row 60). A win is finishing Capital City and arriving at Metropolis, and the win screen comes before the milestone hook: Capital City only fired on continuing into Endless, and Metropolis never could, though logic called both reachable from the start. |
| 60 | No checks for merely arriving at Metropolis | **`Endless.Reach` and `Milestone.Metropolis` removed.** The game counts you as in Endless on arriving at Metropolis, which is also the moment you win, so both duplicated a win. Finishing Metropolis is `Endless.1`, the first real Endless check. The tracker now says "Finish" a milestone and "Finish N Endless stages", matching what is measured. Amends row 32. |
| 61 | Run score | **`Score.500/1000/2000/3500/5000`**: the end screen's SCORE total, win or lose. Total = each finished stage (25 x its size, +10% per week early, +50% per quest) + 10 per leftover gold and heirloom value (max 1000), x (1 + rank/10). Bare win 1125 before rank; a good rank 1 win measured 2164; a flawless Regent win is about 5800. Logic expects 0/0/2/7/9 `Progressive Difficulty`; 5000 is `EXCLUDED` (filler only). *(Implemented 2026-12-11; seen in game.)* |
| 62 | Filler variety | Gold Purse is joined by **`Council Favour`** (a vote for a random councillor you have, or any ordinary one if you have none), **`Extra Week`** (+1 week this stage) and bundles. Bundles are **progressive with their unlock**, so one can never arrive first: `Progressive Rerolls` (then +3), `Removes` (+3), `Bans` (+2), `Potions` (a random potion), `Supplies` (a random building supply), replacing those five `Mechanic.*` items. Each seed rolls its own mix (`FILLER_WEIGHTS`). Only the first copy is progression. Delivered through the bank (row 63). *(Implemented 2026-12-11; seen in game.)* |
| 63 | The bank | **Filler gifts are banked, not delivered on arrival**: they wait in the AP window until the player claims them, in any run. Same total power as delivering on arrival, so difficulty is unchanged on average, but nothing is wasted on a run about to end, and there is a real choice of when to spend. Hoarding is allowed (cashing purses in together for a gold hoard costs all of them). Permanent per-run bonuses were rejected: they stack (an average seed's purses would be +60 gold every run) and make a game Alice already finds easy easier. Progressive copies that unlock a mechanic still apply at once. *(Implemented 2026-12-11; seen in game.)* |
| 64 | Overlay in the game's style | The AP window stays an overlay (a menu-only window would make claiming from the bank a detour), **reskinned in the game's design language**: parchment (`#ecd9b5`) in wood-brown frames (`#845b40`) with a title band, dark brown text (`#4c3832`), wood tabs and buttons that turn green (`#40792d`) when chosen, parchment toast slips. Colours sampled from the game's end screen; textures drawn by the client; the game's own pixel font `m6x11plus`, found at runtime, at 32px (crisp at multiples of 16) with the layout scaled 1.7x. Checked in game 2026-12-11. |
| 65 | Rewinds | **Runs start with 1 rewind**, not vanilla's 3 (the extra week the game grants when a stage runs out short; the clock counter at the top). Every seed ships 2 `Progressive Rewind`, so finding both restores vanilla; one arriving mid-run adds a rewind at once. A continued run keeps its saved count. Non-progression. No spare copies in the filler mix for now (Extra Week covers that ground). *(Implemented 2026-12-11; seen in game.)* |
| 66 | Tier shuffle covers starting buildings; Temple in one batch | **`shuffle_building_tiers` also deals each major guild's starting buildings** (Alice, 2026-12-11, from the first real playtest): the set that comes with the guild item is a fifth slot in the deal, vanilla-sized, so starters can arrive late and late buildings can come with the guild. Buildings vanilla unlocks invisibly with a guild (Civic's West, East and South Temple wings; Marine's Canal; Agricultural's Sheep Farm and Barn) are dealt too, instead of being granted with the guild. **All four Temple wings are one unit** and always unlock together (before this, three came with Civic regardless of the deal). No playability guarantee for a guild's starting set: Alice judged one can always cobble something together. Arcane and Rogues have no tiers and stay vanilla. Client-only; the world's Temple rule (Civic up to T4) already covers every slot. *(Implemented and live-checked 2026-12-11: base sizes match vanilla, the wings land together, drafts offer buildings.)* |
| 67 | Draft roles follow the deal | **Starter and Secondary roles stay with the starting set's slots, not the buildings** (Alice, 2026-12-11, after the first real playtest). Early milestones only draft `BuildingData.DraftGroup` Starter (first milestone) then Secondary (Dwelling) buildings; every major guild's vanilla starting set has exactly 2 Starters and 1–4 Secondaries, and track buildings are all Default. Row 66's deal moved Starters out of starting sets, giving one-building openings ("only Apiaries") and risking an empty first draft. Now the dealt starting set keeps vanilla's Starter and Secondary slot counts, and whichever buildings land in those slots take those draft groups; buildings dealt out of the starting set lose them. Rejected: pinning Starters/Secondaries in place (vanilla openings) and a one-Starter floor (thin openings). *(Implemented and live-checked 2026-12-11: a Civic + Frontier opening offered Tannery, Herbalist and Kitchen, the dealt Starters. `DraftRoles` patches `CanAddToDraftingPool` and House Plot's override.)* |
| 68 | Councillor heirloom rewards while Heirlooms is locked | **Swapped for 10 gold** (Alice, 2026-12-11), like locked quest and pack rewards (row 22). Vanilla `CouncilFavour` hands heirlooms straight to `HeirloomsPanel.AddHeirloom` (Admiral 2: Captain's Hat; Farmer 4: Scythe; Jester Hat at 4; Antiquarian: Bookshelf/Jewellery Box, a gem or tome, a heirloom pack at 4), which fills the always-present slots even while the bar is hidden (`InteractionState.ShouldEnableHeirlooms` needs the mechanic), so the playtest's Scythe worked invisibly. Use the real held-mechanic test, not the shop floor's temporary Heirlooms allowance (row 69 territory). Rejected: showing the bar whenever it holds something; logic requirements alone. *(Implemented 2026-12-11, `CouncilGifts`; not yet seen in game: needs a councillor's 2- or 4-vote reward.)* |
| 69 | Paints gated on their payoff | **Red paint needs Removes and Green needs Rerolls**, as vanilla already gates Blue on Dismisses (Alice, 2026-12-11; the playtest offered Green without Rerolls). From `_BuildingBehaviour.Activate`: Red +1 remove, Green +1 reroll, Blue +1 ban, Gold +1 gold, Purple enchantment (Wizard votes), White +50 points. A locked payoff is refused by `RerollLock`, so the paint did nothing; selling it is the only use, which is bland. `PaintGate` strips them from the pool and paint rolls until the mechanic is held. No logic change: no check needs a specific paint. Rejected: paying gold instead. *(Implemented 2026-12-11 in `PaintGate`; not yet seen in game.)* |
| 70 | Guild levels follow AP progress | **Each guild's saved `GuildUnlockState.CurrentLevel` is written from the tiers held: T1 → 2, T2 → 4, T3 → 7, T4 → 10** (the `TierPositions` edges) (Alice, 2026-12-11). Restores vanilla's milestone ban bonuses through vanilla's own code (`MilestoneScreen`: +1 ban at Village per picked major guild at level ≥ 5, i.e. T3; +1 at Small City per guild at max level, i.e. T4; both need Dismisses), which never fired because suppressed XP left every AP guild at level 0. Guild select and the end screens then show AP progress too (helps row 71). Before relying on it, audit vanilla's own unlock bookkeeping that reads the level (`UnlockState` ~line 333) against the AP gates. Fallback if the audit fails: grant the bans from our own milestone hook. *(Implemented 2026-12-11, `GuildLevels`, audit clean; live: Civic at T3 shows Level 7. The ban bonus itself needs a Village milestone to observe. Also syncs the guild's unlocked flag, which the end screen reads.)* |
| 71 | End-of-run guild screen under AP | **Keep the screen, rewrite its text** (Alice, 2026-12-11). Locked guilds: vanilla's unlock condition ("earn N more … to unlock", slider, "will unlock at end of run") is replaced by "Find <Guild> in the multiworld", as on guild select, and the slider hides. Unlocked guilds: the XP text and bar (meaningless, XP is suppressed) give way to the next step, e.g. "next: Progressive Civic (T2)", worded as in the Items tab; level and level-up blocks come from row 70. Icon rows already read the AP gates. The sequence must keep running: score checks hook the `AddXp` it triggers. Code: `UI.EndingScreens.UnlockScreenGuild` (`SetUpUnlocksSlider`, state 1 text, `Initialize`/`UpdateLevelAndXp`). Rejected: skipping the screen; fixing only locked guilds. *(Implemented and live-checked 2026-12-11, `EndScreen`: locked guilds read "Find X in the multiworld"; unlocked guilds and the defeat-screen panels show "next: tier 2" (short, to fit).)* |
| 72 | No shop card fallback | **Until a shop card mechanic is held, the shop sells no single cards** (Alice, 2026-12-11), replacing the Heirlooms fallback of row 18-era `Grants.MechanicGranted`, which made Heirlooms count as unlocked everywhere (cards, packs, the bar) until any of Blueprints/Heirlooms/BuildingSupplies/Potions/Council arrived. `DropChancesAndPrices.GetRandomShopCard` throws with no card type, so `ShopGate` sets the visit's single-card count to 0 instead; the shop shows only unlocked packs, or nothing, with a toast naming what would stock it. Council is an early item, so the window is short. Test that a zero-card shop does not crash; if it does, auto-skip the shop instead. Rejected: a Blueprints fallback; exempting fallback purchases from row 68. *(Implemented and live-checked 2026-12-11: a zero-card visit logs "showing 0 + 0", the empty shop opens and closes, one short notice.)* |
| 73 | Strong buildings in starting sets | **Accepted as chaos** (Alice, 2026-12-11: Lodging House early "wasn't completely broken"). With rows 66-67 any track building (Lodging House, Bank, Vault, Factory, Fortress, ...) can land in a starting set, even in a Starter slot drafted from the first milestone. Revisit after the next playtest; fallbacks if openings break: only vanilla-tame buildings take Starter roles, or a per-building blocklist. *(Decided: no change.)* |
| 74 | Waking-room status | **After a connection timeout, the AP window says "room may be waking up; retrying in Ns" and keeps the last error underneath in muted text** (Alice, 2026-12-11). archipelago.gg rooms sleep when idle; the first login of the playtest timed out and the retry connected about 15 s later, while the status line swapped the reason for a bare countdown. *(Implemented 2026-12-11.)* |
| 75 | Hints tab | **One AP-window tab, two sections** (Alice, 2026-12-11, accepting the proposed defaults): "Your items" (item, where, found) and "Wanted from you" (your checks holding others' hinted items), sorted priority / unspecified / avoid, with found hints in a collapsed group at the bottom. You can re-mark your own items' hint status (`UpdateHint`). Hinted checks get a ★ in the Checks tab; a toast fires when someone gives one of your checks a priority hint. Data: `_read_hints_{team}_{slot}` via MultiClient.Net `TrackHints` (0.6.8 server and our library both support statuses, `UpdateHint`, `CreateHints`). Later: say what a hinted but unreachable check still needs (requires sending rules to the client). *(Implemented and live-checked 2026-12-11 on a two-player test seed: `Hints`, `UiHints`; status re-marking round-trips through the server.)* |
| 76 | Hint requests in game | **A Hint button on every missing item in the Items tab, filler and useful included** (Alice: "I want to be able to hint for any item"; last run she wanted her first heirloom slot). Sends `!hint <item>`; the server reveals every copy for one cost, and re-hints are free. Two-click confirm; hint points and cost shown in the Hints tab header. Hinting a progressive item returns all copies' locations. No item is ever marked non-hintable. **Every hint the player holds, from any source (own `!hint`, rumours, the host, another client), is also shown in the Items tab beside its item** ("→ Bob's world: Lighthouse", one line per copy), **until that hint is found**, i.e. its location is checked and the item arrives (Alice). *(Implemented and live-checked 2026-12-11: `!hint Slot.Heirloom` revealed all five copies, listed under the item.)* |
| 77 | Council rumours | **In-world hints from the Council**, OoT/Witness style (accepted defaults, eligibility open): earned on completing council requests and from a **Rumour** filler in the bank; mostly exact item locations, some "required" / "nothing important here" flavour; baked into `slot_data` at generation so the world controls the distribution; one numeric option to start; each councillor speaks in their own voice; recorded as real hints with `CreateHints`. Rumours name **any missing item, progression first** (Alice: option B), weighted towards the earliest useful sphere, so the odd slot or pack rumour appears without crowding out key items. *(Implemented 2026-12-11: `council_rumours` option (0-40, default 12), `Rumour` filler (weight 2, only with rumours on); live: two Rumour gifts became server hints. v1 rumours are exact locations only; "required" / "nothing here" flavours are not built yet. Reveal by request completion seen in game 2026-12-19.)* |
| 78 | Progression markers on checks | **Client-config option, off by default**: mark checks holding someone's progression (no names), via silent `LocationScouts`. Personal spoiler tolerance, so not a YAML option. *(Implemented and live-checked 2026-12-11: `[display] MarkProgressionChecks`; 86 of the test slot's unchecked locations hold progression.)* |
| 79 | Hint item groups | **`item_name_groups` per guild, Councillors, Paints, Slots, Packs and so on**, so `!hint Civic` works from any client. *(Implemented 2026-12-11: `data.ITEM_NAME_GROUPS`, one group per guild plus Guilds, Councillors, Mechanics, Paints, Slots, Shop Slots, Packs, Difficulty, Rewinds, Gifts; generation checked.)* |
| 80 | Heirlooms from the start | **Runs start with the Heirlooms mechanic** (Alice, 2026-12-11, for game design reasons): the one starting heirloom slot (row 26) is usable from the first run instead of sitting behind a hidden bar until `Mechanic.Heirlooms` arrives. `Mechanic.Heirlooms` leaves the item pool (one more filler pads it); the collection rules no longer list it; the client counts Heirlooms as always available, and vanilla's Neutral starting mechanics already grant it once it is not a seed item. Heirloom slots, heirloom packs and the shop's heirloom cards are unchanged. Row 68's councillor swap goes dormant (Heirlooms is always held) but stays as a safety net. Also renamed in the Checks tab: "Arcane and Rogues" is now "Secret guilds", and `Clear.AllPairsRank10` reads "All pairs at Rank 10". The Items tab counts only the first copy of each progressive mechanic (Rerolls, Removes, Bans, Potions, Supplies) under its mechanic group; the later copies are listed under Gifts as bundles (Alice). *(Implemented and live-checked 2026-12-11: the baseline logs Heirlooms, Gold.)* |
| 81 | A guaranteed opener per guild | **One of each major guild's two vanilla Starters stays in its starting set and keeps a Starter role** (Alice, 2026-12-11, second seed: row 67 gave Civic's Starter slots to Temple wings, Commercial's to Reliquary and Vault, Marine's to Lighthouse and Canal, none of which score from the first milestone). The pinned Starter is chosen by the seed and taken out of the deal (so the starting set keeps its size); the second Starter slot and the Secondary slots still come from the deal. Buildings that cannot open on their own never take a Starter role: the Temple wings, Irrigation, Quay, Canal, Statue. The buildings gated on a mechanic (rows 82-83: Wizard's Tower, Arsenal, Grove, Kelp Field, Lantern, Wheat Field) are excluded too, since they may not draft at all early (found in the pre-seed test, a Lantern in Frontier's Starter slot). Vanilla Starters and Secondary counts are a fixed table (v1.0.7a) so the deal is identical on every launch. Changes the deal, so an in-progress seed's tiers shift once on update. Rejected: fully vanilla openings; a hand-classified list of solo scorers. *(Implemented 2026-12-11; awaiting a live check.)* |
| 82 | Buildings gated on their payoff | **The Wizard's Tower is not drafted until Potions is held** (Alice, 2026-12-11, third seed): each activation hands out a random potion (`WizardsTower.Activate` → `ConsumablesPool.GetSpellSingle`), so without Potions it is a dud. `BuildingGate` holds a building → mechanic table and postfixes `CanAddToDraftingPool` (the base, and each listed building's own override). *(Implemented 2026-12-11; not yet seen in game.)* |
| 83 | Reroll/remove-only buildings gated | **Buildings whose *only* payoff is rerolls or removes wait for that mechanic** (Alice: "gate those, but only if that's *all* that they do"). From each building's `Activate`: Arsenal (removes) waits for Removes; Grove, Kelp Field and Lantern (rerolls) wait for Rerolls; Wheat Field (a reroll and a remove) waits only while both are locked. Not gated because they do more: Herb Garden (also 30 points), Sparring Yard (also activates nearby buildings), Bank and Shaman (gold/points, rerolls only as a condition). Same `BuildingGate` table as row 82. *(Implemented 2026-12-11; not yet seen in game.)* |
| 84 | Recent checks on the Summary tab | **The Summary tab lists the last six checks and what each sent** ("Win 3 runs   Bob's Hookshot", progression in bold blue) (Alice, 2026-12-11). Source: the server's item announcements (`ItemSendLogMessage` where we are the sender; hint and cheat messages ignored), so it covers checks sent after an offline stretch too. Session-only, not saved. *(Implemented 2026-12-11; not yet seen in game.)* |
| 85 | Secret guilds are earned | **Arcane and Rogues unlock with their councillor's first vote, as in vanilla, never as items** (Alice, 2026-12-11, third seed: `Guild.Arcane` arrived from the multiworld with no quest). Supersedes row 36's "the guild items stay the real unlock". `Guild.Arcane` / `Guild.Rogues` leave the pool (their ids stay registered; two more filler pad the pool); `Faction.Arcane` / `Faction.Rogues` take the same rule as `Unlock.Arcane` / `Unlock.Rogues`; their hint groups go. Client: `GuildGranted` counts the unlock check, and on the first vote it rebuilds grants, refreshes the draft pool and syncs guild state, with a notice; older seeds' guild items still work. Items tab lists them as "earned with the first Wizard / Spymaster vote". *(Implemented 2026-12-11; applies from the next seed.)* |
| 86 | The Council as one progressive chain | **`Progressive Council` × 11 replaces `Mechanic.Council` and the 13 councillor items, and nobody starts with councillors** (Alice, 2026-12-11, third seed: a councillor arrived before the Council). The first copy unlocks the Council with the first three councillors of a per-seed `council_order` (requests draw three); each later copy adds the next. Same item count as before (1 + 10). Rules still name `Mechanic.Council` / `Councillor.<X>`; `Rules.make_rule` turns them into copy counts (`data.council_copies`), so every check that needs a councillor needs that many copies. `early_items` and the late-location ban now apply to the chain. Client: `Grants.ExpandCouncil`, no free Council or councillors from vanilla baselines when the chain ships, toasts "Council unlocked: A, B, C" / "Councillor joined: X", and the Items tab shows "Council n/11" plus who has joined (who is next stays hidden). Hint group `Council` / `Councillors`. Supersedes rows 50 (seeded councillors) and 54's early `Mechanic.Council`. *(Implemented and live-checked 2026-12-11 on a local seed: no starting councillors, "Council unlocked: Witch, Fool, Politician" then "Councillor joined: Sensei" in the seed's order, Items tab "Council 2/11". World change, from the next seed.)* |
| 87 | Recent items say where they came from | **Each Recent items line ends with its source**: "from Bob's Lighthouse", "from your Win 3 runs", or "from the server" (starting inventory, `/send`) (Alice, 2026-12-11). Resolved from the item stream's `ItemInfo` on the session thread. *(Implemented 2026-12-11; seen in game.)* |
| 88 | Readable item and location names | **Archipelago and the other players see readable names** (Alice, 2026-12-11: other games showed "Mechanic.Council"): `Mechanic.X` → "Skip", "Endless Mode", "Basic Paints"…; `Slot.Heirloom` → "Heirloom Slot"; `ShopSlot.Individual` → "Shop Card Slot"; locations as the Checks tab words them ("Win with Civic + Marine", "Win 3 Runs", "Finish Small Town", "Quest: Earn Gold", "Hold 20 Bans", "Max Out the Admiral", "Summon the Arcane"…). `data.display_item` / `display_location` are the single source; the world registers and creates items and locations under them, rules and logic keep the internal names (`Rules.py` translates at `state.has` / `can_reach`). `slot_data.display_names` carries the table; the client (`Names`) keeps its internal names and translates at the network edge: received items, checks sent, the location catalogue, hints (display vs key names), scouting, recent checks, item sources, `!hint`. Seeds without the table pass names through unchanged. *(Implemented and live-checked 2026-12-11 on a local two-player seed: 28 items / 132 locations translated; items sent by readable name arrive under internal names; a check went out as "Finish Dwelling"; hints, recent checks and item sources resolve. World change, from the next seed.)* |
| 89 | The bank recharges | **Every three wins, every gift already claimed from the bank comes back** (Alice, 2026-12-11), to encourage using gifts rather than hoarding them for a good run. One shared timer, counted in **wins only**: counting runs would make resetting runs the optimal way to recharge, as there is no death penalty. Unclaimed gifts never expire. Shape: a win counter in the sidecar; on every third win the per-kind claimed counts (`FillerPaid`) reset, so everything received is claimable again; the Bank tab shows "refreshes in N wins" and a notice fires on refresh. Rumours are not bank gifts (they reveal on arrival) and do not recharge. Rejected: unclaimed gifts expiring; per-gift timers; counting runs. Gated per seed: the world sends `slot_data.bank_recharge_wins` (3); seeds without it (Alice's third seed) keep a bank that never recharges. *(Implemented 2026-12-12: `Filler.OnWin` from `Hooks.OnVictory`, countdown on the Bank tab (seen in game); the recharge itself not yet seen, as the dev milestone key skips the victory screen.)* |
| 90 | Win-with-guild checks | **No new checks: the nine `Faction.<G>` checks already are "win with this guild"** (Alice, 2026-12-12, asking for them without knowing they existed). The Checks tab labelled them with the bare guild name under "Faction wins", which hid what they are; they are relabelled "Win with <guild>". The `Wins.N` ladder (rows 24-26, 30, 37) is **retired**: its 16 ids stay reserved in the registry (`data.RETIRED_LOCATIONS`) and are never created; the client still sends them for older seeds. *(Implemented 2026-12-12; relabel seen live.)* |
| 91 | Council reward checks | **A council request can pay an Archipelago item instead of its vanilla reward** (Alice, 2026-12-12). Only the **hard** request of a selection, with a **30% chance** per selection, while any remain. **20 locations**, "Council reward 1–20", handed out in order like shop caches. Logic: Council for 1–5, then 4 / 7 / 10 Progressive Council copies for 6–10 / 11–15 / 16–20; they may hold progression (repeatable across runs, so never missable). The 12 request-type checks stay. The mark is a sentinel `RewardAmount` on the reward itself, so it survives save/reload; `QuestReward.Description` and `ProcessReward` are replaced for marked rewards only. Only the regular selection (`GenerateQuests`, difficulties 1/2/3) can carry it; the introductory favour requests offered while the run has no council votes cannot. A run has 4 request milestones. *(Implemented 2026-12-12; live on a local seed with the chance forced to 100%: offer shown on the hard request, "Council Reward 1" sent on claim.)* Pacing confirmed (Alice, 2026-12-12): roughly one reward per run, so about 20 runs for all 20, "seems about right". |
| 92 | More gift kinds | **Three new gifts, and Gold Purse weight 7 → 4** (Alice, 2026-12-12), since the checks batch roughly doubles the gift count. **Blueprint** (weight 3): a blueprint of a random unlocked building; needs Blueprints and a free consumable slot. **Heirloom** (2): a random unlocked heirloom; needs a free heirloom slot. **Pack** (3): a pack to open now (the shop-skip pack). Granted through the game's own `QuestReward` paths. A Free Pack waits in the bank until some pack kind is unlocked (every pack is gated by its mechanic and pack tier). *(Implemented 2026-12-12; all three claimed live.)* |
| 93 | Challenge checks | **Two filler-only challenges** (Alice, 2026-12-12: "banning everything is really hard"). **Ban every building in your pool**: every building in the run's pool (the unlocked buildings of both chosen guilds) banned at once; needs Progressive Bans. **Buildings from 9 guilds in one run**: a placed building from each of the 7 majors, Arcane and Rogues (off-guild buildings arrive as blueprints); needs all 9 guilds and Blueprints. Both `EXCLUDED`. Guilds count only from buildings built during the run (`AddOnBuiltTrigger`): maps start with special buildings, among them a Bandit Camp and a Treasure Chest (Rogues) and a Magic Portal (Arcane). *(Implemented 2026-12-12; guild counting seen live, neither challenge completed in a test.)* |
| 94 | Map and combo checks | **Two six-rung families** (Alice, 2026-12-12). **Buildings on the map at once**: 10 / 25 / 50 / 75 / 100 / every buildable tile filled (the game's Ecumenopolis condition). **Activations in one turn** (the game's terms: a turn is one placement and its trigger chain; each building firing is one activation, up to 10 per building per turn): 10 / 25 / 50 / 100 / 250 / 500. Rungs 1–4 are in logic from the start; 5–6 are `EXCLUDED` (500 is "possible but very hard", on a long combo-focused Endless run). The client logs each run's peak of both for retuning. Only city buildings count: scenery (trees, rocks, fish, ore, herbs, flowers, berry bushes, lumber) has no major category, hazards are "Corrupted" buildings, ruins are map features. Activations are the game's own per-chain counter `TriggerQueue._scoringTriggerCounter`. *(Implemented 2026-12-12; "Have 10 Buildings" fired live at the right count; activation peak read correctly, rungs not reached.)* |
| 95 | Multiplier and score challenges | **A building-multiplier family and two challenges** (Alice, 2026-12-12). **Highest building multiplier on the map**: ×1.5 / ×2 / ×5 / ×10 / ×25 / ×100; ×1.5–×10 in logic from the start ("reaching higher multipliers is pretty flexible"), ×25 and ×100 `EXCLUDED`. **Reach x10 Enchantment** (the score panel's global multiplier, `1 + ScoreController.Enchant`; it decays 0.1 a turn): `EXCLUDED`, needs the Arcane route. **End a turn at −10,000 points or lower** (the milestone score once the trigger chain settles): `EXCLUDED`. +8 locations. Checked after each turn's chain settles (multiplier = highest `GamePiece.Multiplier` among city buildings; score = `ScoreController.Score`) and on every `ChangeEnchantment`. *(Implemented 2026-12-12; generations pass at 158 locations; readings seen live at baseline (x1, x1, lowest 0), no rung reached in a test.)* |
| 96 | Council rumours last the seed | **Rumours are no longer capped; the option sets their rate** (Alice, 2026-12-12: "why do we want a fixed number?"). Supersedes row 77's count. **List:** every real item (about 108; gifts left out, a progressive mechanic's first copy kept), in row 77's order: progression first by sphere, first copies before repeats, then the rest. **Reveals:** easy request 0, medium 1, hard 2 (difficulty read from the reward: Small / Med / Big); each Rumour gift 1. **Stale entries are skipped:** an item already received from that location this session, or a location already hinted by anyone. **Option `council_rumours`** becomes a choice: `off` (no rumours, no Rumour gifts), `sparse` (hard requests 1), `normal` (default, the rule above), `generous` (every request 1, hard 2); the old numeric 0 still reads as `off`. `slot_data.rumour_rate` carries it; older seeds (no rate) keep "every request reveals one", now with stale skipping. The rumour's speaker comes from the Council chain's members. *(Implemented 2026-12-12; all four settings generate (108 / 108 / 108 / 0 entries); live: a Rumour gift revealed 1/108 as a server hint, the next skipped an already-received item and revealed 3/108. Request-driven reveals not completed in a test.)* |
| 97 | A sidecar belongs to a seed, not just a slot | **Reusing a slot name for a new seed silently inherited the old campaign's checks** (Alice, 2026-12-12, minutes into the second real session: the room page showed a slot already replaying wins). The new room's fresh slot loaded the previous seed's sidecar — 43 items and 26 checks, slot names match — corrected the items (`Trusting the server`), and then `Plugin.OnConnected` re-queued all 26 checks, so the new slot was credited 23 checks nobody had earned plus 3 retired `Wins.N` ids. The `Hooks.Emit` guard was not enough: it only filters *new* emits, and `Checked` was replayed unguarded, on every connect, forever. **Fix:** `room_state.Seed` is stored as `Seed` in the sidecar at login; a different seed parks the file as `ap_state.<slot>.<old-seed>.json` and starts clean, on the main thread and before any item or check is applied. The location catalogue is now taken **before** the post-connect reconciliation, unknown ids are pruned from `Checked` with one warning each, and the requeue checks `InSeed` — so a retired or foreign id can neither replay nor appear as a tick. The game profile (`archipelago/<slot>/`) is still keyed by name alone: a fresh slot name per seed is the rule, documented as the checklist in `docs/RUNNING.md` 11. |
| 98 | Councillor packs wait for a councillor | **The favour-pack tiers are gated on the first councillor, not on `Mechanic.Council`** (Alice, 2026-12-12, from a playtest note: "councillor pack was unlocked before councillors"). Row 55 put `Progressive Councillor Pack` "on top of `Mechanic.Council`", but row 86 delivers the Council plus its first three councillors as one `Progressive Council` chain and everyone else a copy at a time, so the pack can arrive while there is nobody to spend a favour on: a dead item, and `ShopGate` will already roll `CouncilVote` packs for it (`MechanicGranted("Council") && CouncillorPackTier > 0`). **Not world logic:** the world has no rule that names the pack, and Archipelago cannot express "this item must arrive late", so there is nothing to gate in `worlds/`. The gate goes where the existing one is: `ShopGate` requires a councillor (the chain's first copy) before `CouncilVote` packs count as available. The tier is still counted while gated, so nothing is lost — favour packs simply become purchasable once one can be spent. **Superseded by row 109 (2026-12-13):** the gate would change nothing, since the first Council copy already brings three councillors and `ShopGate` already requires it.
| 99 | Checks toast as well as items | **The bottom-left toasts now announce checks, with both halves of a Summary line** (Alice, 2026-12-12: "should also include checks performed, and should list both outcomes and reasons for each, just like in the summary tab"). `Ui.RecordCheck` already listens to the server's item announcement, which is the only place that knows who received what; it now also raises a toast of the same string — the check's friendly label, then the outcome (`your X` / `<player>'s X`, painted blue when progression). Item toasts are unchanged and `Recent items` stays item-only. Toast width is measured from the text (clamped 560–1000 px) so a long check line is not clipped, which needed `_toastStyle.richText` turned on. *(Implemented 2026-12-12; seen in game.)*
| 100 | Gold hoards are stockpiles | **`Gold.Hold.N` joins the stockpile family** (Alice, 2026-12-12: "Gold Hoard should be organized as just another stockpile item"). Today they are two families: `Hold.{Rerolls,Removes,Dismisses}.{10,20,100}`, each gated on its mechanic item, and `Gold.Hold.{30,60,100,200,500}`, `RULE_ALWAYS`; separate "Stockpiles"/"Gold hoard" groups, and two different label forms ("Hold 10 rerolls at once" vs "Hold 30 gold at once"). **Organisation:** one **Stockpiles** group with gold as a fourth resource, labelled like the rest. **Rules stay as they are:** gold is the one stockpile with nothing to unlock — money exists from the first turn and the Gold Purse is a filler gift — so `Gold.Hold` keeps `RULE_ALWAYS` while rerolls, removes and bans keep requiring their mechanic. **Ladders stay different on purpose:** 10/20/100 counts, 30/60/100/200/500 gold, because a stockpile and a purse do not scale alike. **Ids do not change for now:** renaming `Gold.Hold.N` to `Hold.Gold.N` would be the honest family, but it retires five ids and strands every existing sidecar's checks, so it waits for a seed-breaking change (the shape row 90 used for `Wins.N`). The grouping is client-side, so it applies without a new seed. The ids became `Hold.Gold.N`, since seeds need no migration (row 108). *(Implemented 2026-12-13; seen in game.)*
| 101 | Rumours come from the councillor you helped | **The speaker is the councillor whose request was completed, not a random Council member** (Alice, 2026-12-12: "the hints should always come from the councillor you *helped*"). Today `Rumours.Speaker()` picks any member of the chain at random and pairs it with a random verb, so a hint can be attributed to someone who had nothing to do with the work — flavour that actively misleads, now that the Council is a cast of characters with their own voices (row 86). **Shape:** `Hooks.OnQuestCompleted` already holds the quest and calls `Rumours.OnRequestCompleted(quest)`, so the councillor travels with the quest into `Reveal`/`Speaker`. **Blocker:** the verified surface of `CouncilQuest` is only `CompleteQuest()`, `get_Type()` and `get_Data()` (§19.4), and `CouncilQuestData`'s members are not recorded in §19 — the quest→councillor link needs one decompile pass (`CouncilQuestData` properties, or the entries of `CouncilQuestController._possibleQuests`) before this can be built. If the quest turns out to carry no councillor at all, the fallback to decide then is the councillor whose vote last moved (`CouncilFavour.GetVotesFor`). **Gifts keep a fallback:** a Rumour gift arrives from the bank rather than from anyone's request, so it stays "A Council rumour" or a random member. **Rate and order are unchanged** (rows 77, 96). **Unblocked (2026-12-13):** `CouncilQuest.QuestGiver` is a public `CouncilCharacter` field, set from the request's favour. *(Implemented 2026-12-13; seen in game.)*
| 102 | Checks show this run's progress | **The Checks tab should carry the live number behind a rung, not just tick or not** (Alice, 2026-12-12: "many of the checks should show your current progress in this run: e.g. multiplier, or current buildings, or hoards"). Shape: the nearest unearned rung of each family gets a muted reading — `Hold 30 gold at once   (12 now)`, `25 buildings on the map   (31)`, `Building multiplier x2   (x1.5)`, `Hold 10 rerolls at once   (7)`. **Most of the numbers already exist:** `MapChecks` keeps buildings on the map, activations in one turn, multiplier, enchantment and lowest score for retuning (rows 94-95), `ExtraChecks` keeps peak gold, score and the held rerolls/removes/bans, and `MapChecks.GuildsBuilt` already counts the nine guilds the map has seen. **Reading vs peak matters:** the checks that say "at once" or "in one turn" are instantaneous, so gold, stockpiles and buildings must read the current value (`GameApi.TryGetMoney`, the held-resource patch) rather than the peak kept for retuning; multiplier, activations and lowest score are peaks by definition and can show as they are. **Refresh cadence:** on the same beat the check fires (end of turn / on change), not per frame. **Cleared per run** by the existing `OnRunBoundary` resets, and showing nothing outside a run. **Completed rows stay, at the bottom** (Alice, same session: "completed checks should probably still show up, just at the bottom of the list and struck through"): a tick-only list loses the record of what this seed has already given, so each group lists its unfinished rows first and its done ones below, struck through and muted — IMGUI's rich text has no `<s>`, so the strike is a one-pixel rule drawn over `GUILayoutUtility.GetLastRect()` (the tick icon in `UiHints` already draws a texture this way), and `DrawGroups`' scroll-height estimate has to count the extra lines. **Families with no number:** pairs are one location each (a group count of `n of 21` is the honest form), and ranks, quests, milestones, caches and councillor tiers are settled facts rather than progress. Display only — no rule, check or item changes, and client-side, so no new seed. *(Implemented 2026-12-13; not yet seen in game.)*
| 103 | The bank is claimable at the shop | **A banked gift can be claimed while the shop is open, not only while choosing a building** (Alice, 2026-12-12: "the bank items should be claimable while at the shop too"). `Filler.CannotClaim` currently requires the interaction state to be `SelectingBuilding` — deliberately, so nothing lands mid-animation, on the end screen or in the shop (row 63). The shop is the wrong side of that line: it is a settled screen where the player has gold in hand and is deciding what to buy, and a claimed potion, supply, blueprint or gold purse is exactly what they want there. **Shape:** allow the claim when the shop is open (`GameApi.ShopIsShown`, already used for the cache offer) in addition to `SelectingBuilding`; keep the run-live precondition (`ScoreController` and `MilestoneManager` alive, two seconds into the level) and keep the end screen and mid-animation exclusions. **The one thing that must not be missed:** a consumable, blueprint or heirloom claimed in the shop lands in a panel that is on screen, so the grant has to re-lay it out the way `CreateConsumableSlot(forceRebuild)` does — otherwise this becomes the heirloom-slot layout bug (2026-12-12 note) with a wider audience. Gold and votes need nothing. **Exception:** Extra Week still waits for a building choice, because the next stage resets its weeks (`ResetWeeksToBase`) after the shop closes. *(Implemented 2026-12-13; not yet seen in game.)*
| 104 | Traps show in red | **A trap item reads as one at a glance** (Alice, 2026-12-12: "traps found should be displayed in red"). Combolands ships no traps of its own, so a trap can only arrive from another player's world; the client ignores `ItemFlags` on receipt entirely, so such an item currently toasts in the ordinary item blue and nothing marks it as a trap. **Shape:** carry the flag with the item — `DrainItems` already holds the `ItemInfo` it resolves, so pass `(item.Flags & ItemFlags.Trap) != 0` through `Plugin.OnServerItem` and let `Ui.Toast` take `Theme.Red` for it (the colour `WarnColor`/`LockedColor` already use); the same red for the Recent items entry and any list the item appears in, and `Grants.Describe` should say so ("Trap: <name>") rather than leave the player to guess. **Also on the send side:** when one of this slot's checks sends a trap to someone, the check toast's outcome (row 99) takes the same red, since that is equally worth noticing. Traps are not content this world grants, so no rule, pool or seed change is involved. **Correction (2026-12-13):** a received item always belongs to Combolands, which has no traps, so only the send side can ever show one. *(Implemented 2026-12-13; not yet seen in game.)*
| 105 | A slot-bound gift waits, and says so | **Refusing a claim with no free slot is correct; the bank must say the gift is kept** (Alice, 2026-12-12, closing the question left by the 2026-12-12 note: "Refuse and stay banked is the right behavior; I wasn't sure what it did"). Nothing is lost — the gift stays owed and is claimable the moment a slot frees — so the defect is the wording, which reads as a refusal ("no free consumable slot", "no free heirloom slot") rather than as "this one is waiting for you". **Shape:** keep `Filler.CannotClaim`'s reasons, reword the UI line and the button state so it is evidently not an error; the gift counts stay on screen. **Unchanged:** the refund/recharge rule (row 89) and the rule that a claim is recorded only once the game takes it. This leaves the vote-as-consumable change from the same note as the only code change it asked for. The Council Favour gift is now the favour consumable (`GetFavourSingle`), so it needs a slot and waits like the others. *(Implemented 2026-12-13; not yet seen in game. UI amended by row 147: the Bank now greys an unavailable gift instead of printing its waiting reason.)*
| 106 | Secret guilds lose their faction win | **`Faction.Arcane` and `Faction.Rogues` are retired** (Alice, 2026-12-12: "Rogues/Arcane should be removed from Guild Wins. They already have a check for unlocking them"). Rogues and Arcane already have `Unlock.Rogues` / `Unlock.Arcane` ("Summon the …", the first Spymaster/Wizard vote, row 85), so a second check for winning *with* them double-counts the same achievement and, unlike the seven majors, it cannot be a pair (pairs are majors only, row 11.1). **Shape:** `FACTION_LOCATIONS` becomes the seven majors; the two ids move into `RETIRED_LOCATIONS` like `Wins.N` (row 90) so seeds generated before this keep their checks and the client keeps filtering them through `InSeed`. **Counts:** 158 locations become 156, and the filler pool absorbs the difference — the guild *items* stay, since `Guild.Arcane`/`Guild.Rogues` still unlock the guilds and the Arcane/Rogues routes still matter to the Jewellery Box, Endless and the Nine-Guilds challenge (which counts buildings from all nine and is untouched by this). **Client:** `Hooks.OnVictory` stops emitting a faction check for the two secret guilds rather than relying on the `InSeed` guard. World change, so it applies to seeds generated from then on. *(Implemented 2026-12-13; seen in game.)*
| 107 | Two quest checks never existed | **`Quest.FinishEarly` and `Quest.IncreaseBuildingMult` are retired** (Alice, 2026-12-13). Neither can be earned: `CouncilQuestController._possibleQuests` (level3) holds ten quests. `FinishEarly` is an enum member with no `CouncilQuestData` asset and no code that advances it; `IncreaseBuildingMult` has an asset and a progress hook but is not in the list, so it is never offered. Both were in logic and could hold progression. **Shape:** drop both from `QUEST_TYPES` (ten remain) and `FinishEarly` from `QUEST_MECHANIC_ITEM`, the client's `QuestGate` map and the validator. `Mechanic.ChooseWhenToEndMilestone` then gates no check. With row 106, 158 locations become 154. *(Implemented 2026-12-13; seen in game.)* |
| 108 | No migration for seeds in progress | **A change never needs to carry an in-progress seed across** (Alice, 2026-12-13: "don't ever worry about migrating in progress seeds"). No compatibility paths, retired-id handling or special sends for older seeds in new work; this removes that requirement from rows 100 and 106. *(Standing rule.)* |
| 109 | Packs are steps of their unlock's chain | **A pack can never arrive before the thing it needs** (Alice, 2026-12-13; supersedes row 98, amends rows 28, 55 and 86). **Council:** `Progressive Councillor Pack` is removed and `Progressive Council` grows from 11 copies to 13: 1 = the Council and three councillors, 2 = Small councillor packs, 3-5 = councillors four to six, 6 = Big councillor packs, 7-13 = councillors seven to thirteen. Big sits right after the sixth councillor because the game rolls it only with more than five (`PackManager`). **Blueprints:** `Mechanic.Blueprints` and the four `Progressive Blueprint Pack` become five `Progressive Blueprints`: the mechanic, then Common, Uncommon, Rare, Masterwork packs. **Heirloom packs do not change:** Heirlooms is on from the start (row 80), so they cannot arrive early. **Logic:** `council_copies` maps councillors to the new positions; council reward thresholds go from 1/4/7/10 copies to 1/5/9/12, which keeps them at 3/6/9/12 councillors. `BuildBlueprints` and the Nine-Guilds challenge need one `Progressive Blueprints`. Item count is unchanged. *(Implemented 2026-12-13; seen in game.)* |
| 110 | The shop cache is a shop card | **A cache on offer takes one of the shop's normal card slots**, even when the shop has only one (Alice, 2026-12-13: "perfectly normal for a randomizer and often *better* than a normal shop item"). It replaces the separate window (`Ui.DrawShopOffer`). **Unchanged:** 25 gold, the 60% chance each time the shop stocks (a paid refresh restocks, so it rolls again), and an unbought cache going back in the bag. **Shape:** after `ShopPanel.Populate`, swap one `ShopSingle` for a restyled copy with our own name, text, price and purchase action; the game has no item type for it, and `ShopSingle.Init` needs real game data, so it cannot simply be created with a made-up tag. It needs no free consumable or heirloom slot. The dormant `[AP Cache]` marker path goes if unused. The Merchant's discount applies, as to any card. *(Implemented 2026-12-13; seen in game.)* |
| 111 | One toast per request's rumours | **All rumours from one completed request share one toast** (Alice, 2026-12-13): the councillor who was helped (row 101), then each rumour on its own line. It lasts about 15 seconds, and the six-toast cap never drops it early. All long toasts wrap and grow to fit, check toasts (row 99) included; other toasts keep 7 seconds. *(Implemented 2026-12-13; seen in game.)* |
| 112 | Finish a milestone without using a turn | **One filler-only challenge: finish any milestone with zero weeks used** (Alice, 2026-12-13). The test is `GameController.WeeksSoFar == 0` when `CompleteCurrentMilestone` runs: the game zeroes it in `StartMilestone` and only `EndTurn` (a drafted placement or a skip) raises it. Everything the game treats as free is allowed: potions, **blueprints** (placing one runs the trigger queue without ending the turn) and bank gifts. A milestone completes by itself once such a score reaches the target. `EXCLUDED`, like the other challenges. *(Implemented 2026-12-13; seen in game.)* |
| 113 | 20 Effigy Pyres at once | **One filler-only challenge: 20 `EffigyPyre` on the map, counted at the end of a turn** (Alice, 2026-12-13). A pyre removes itself after 5 turns. One Torch (heirloom) replaces each lost pyre if a tile beside it is free, so the count holds; two Torches each replace it, so the count doubles. Duplicate heirlooms only roll with Top Hat equipped (`ItemPool.RefreshPool`). Pyres still count towards the other building checks. `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 114 | 25 Slums at once | **One filler-only challenge: 25 Slums on the map, counted at the end of a turn** (Alice, 2026-12-13). "Slums" is the displayed name of `ShantyTown` (`Building.ShantyTown.Name`). Each connected group has a 30% chance per turn to add one beside it, whatever its size, so several separate groups grow faster than one. `EXCLUDED`. *(Implemented 2026-12-13; seen in game.)* |
| 115 | 20 connected rails | **One filler-only challenge: 20 `Rail` in one connected network, counted at the end of a turn** (Alice, 2026-12-13). Total rails, not end-to-end length: "easiest and most intuitive", and a solid block is nearly useless to build anyway. Connection is the game's own (`BuildingExtensions.GetAdjacentTilesLocal`): four directions, with Way Stations and Magic Portals linking track without counting as rails. Rail is a Rare Neutral starting building, four per draft. `EXCLUDED`. *(Implemented 2026-12-13; seen in game.)* |
| 116 | Three Magic Portals at once | **One filler-only challenge: 3 `MagicPortal` on the map, counted at the end of a turn** (Alice, 2026-12-13). Map-spawned portals count; `MagicRuin` does not. Potions are the best route though not required (Alice): Duplication Tonic copies a portal onto another building, Imprint Charm gives its blueprint, Clover Extract guarantees Rare or better. Drafting one needs a Wizard vote in the same run. `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 117 | 8 of one building next to a Plaza | **One filler-only challenge: at least 8 of the same building adjacent to one `Plaza`, counted at the end of a turn** (Alice, 2026-12-13). "Same" is the exact building tag. Any city building counts, with or without a range: "if people want to do useless things in order to get a check more easily that's fine". Scenery does not count (row 94's rule), or a map Plaza in a forest could complete it for free. Adjacency is the game's own (`GetAdjacentTiles`), so connected rails extend it. `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 118 | Wall off a large area | **Two filler-only challenges: 25 tiles enclosed by walls, 36 tiles enclosed by palisades**, counted at the end of a turn (Alice, 2026-12-13). In open land that is a 5x5 (24 walls, four drafts of 6) and a 6x6 (28 palisades, four drafts of 9). Read from the game's own sets, `BuildingController._insideWalls` (`InsideWallsCount`) and `_insidePalisades`: every tile a diagonal flood fill from (0,0) cannot reach. So corners must be filled, the map edge can act as a side, tiles inside count built or empty, and the two cannot share a ring. Known cheese: sealing off the (0,0) corner makes the rest of the map "inside"; left alone, in the spirit of row 117. `EXCLUDED`. With rows 112-117 that is eight new challenges: 154 locations (rows 106-107) become **162**. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 119 | Start on Explorer only | **Every difficulty above Explorer is found** (Alice, 2026-12-13: "the early check isn't bad to lose, and the game is already easy"). Ten `Progressive Difficulty`, not nine: the first opens Villager, the tenth Regent. `Rank.N` needs N copies, the score checks need one more than before (500 and 1000 still none), and the client's ceiling is `RankUps`, not `1 + RankUps`. The extra item replaces one filler. *(Implemented 2026-12-13; seen in game.)* |
| 120 | 20 Treasure Chests at once | **One filler-only challenge: 20 or more `TreasureChest` on the map, counted at the end of a turn** (Alice, 2026-12-13). Sources: a Pirate Ship makes one on land within 5 tiles every three turns (and scores -100, or +100 with Fawkes Mask); selling a Treasure Map makes three on free Sand; drafting one needs a Spymaster vote in the run; a map can start with one, which counts. `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 121 | 50 Flowers at once | **One filler-only challenge: 50 or more Flowers, Sunflower Fields included, counted at the end of a turn** (Alice, 2026-12-13). The sum of `Flowers`, `SunflowerFarm` and `SunflowerFarmEmpty` (a field still growing). Flowers the map starts with count, although they are scenery and stay out of the building checks (row 94). `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 122 | Remove all Nature from the map | **One filler-only challenge: no piece on the map has the Nature category at the end of a turn** (Alice, 2026-12-13). Everything the game calls Nature counts: scenery, fish and the player's own Nature buildings. Building over Nature scenery clears it. Maps start with roughly 100 Nature tiles (estimated from the map pieces, not measured). `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 123 | 20 connected quays | **One filler-only challenge: 20 `Quay` in one connected network, counted at the end of a turn** (Alice, 2026-12-13), the sea version of row 115. Connected in four directions; Ports and Cranes link quays without counting. Three quays per draft. `EXCLUDED`. *(Implemented 2026-12-13; seen in game.)* |
| 124 | Five Hazards at once | **One filler-only challenge: 5 or more Hazards on the map, counted at the end of a turn** (Alice, 2026-12-13). Counted by category. Citizen rank and up spawns one at Village; Regent adds one at Large Town and Capital City, then every other Endless stage. Below Regent that leaves copying: Duplication Tonic and Imprint Charm both accept a Hazard. `EXCLUDED`. With rows 120-124 the total is **167** locations. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 125 | Three of the same heirloom | **One filler-only challenge: hold 3 or more copies of one heirloom at once** (Alice, 2026-12-13). Checked whenever an heirloom is gained. The pool only rolls copies of a held heirloom while Top Hat is equipped (`ItemPool.RefreshPool`), and Top Hat can roll copies of itself. Selling a Jester Hat also copies another held heirloom at random. Gems and tomes inside a Jewellery Box or Bookshelf count. `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 126 | 10 gold from Furniture | **One filler-only challenge: one Furniture payout gives 10 or more gold** (Alice, 2026-12-13). Furniture is a Rare Civic heirloom that pays 1 gold per Estate (`HouseResidence`, the last house upgrade) every 6 turns, so this is 10 Estates; a Tax Collector triggering resets its countdown. Two Furniture are two payouts, counted separately. `EXCLUDED`. The total is now **169** locations. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 127 | Every check shows its progress | **Wherever it can be measured, a check shows how far this run has got** (Alice, 2026-12-13: it helps testing and planning, and lets the player trust that a goal is being counted). Extends row 102 to every family: *pairs and guild wins* mark the ones this run would earn; *ranks* say whether a win counts; *milestones* show points of points needed; *requests* show what is left on the current one; *councillors and secret guilds* show votes; *run score* shows the end screen's total if the run ended now; *Temple* wings, *collections* filled, *Endless* stages, *full clears* (pairs won in the seed), *Council rewards and caches* on offer now, and all challenges. Ladders show it once, on the next unfinished rung. Map counts refresh every two seconds while the tab is open, but checks are still only made at the end of a turn. A number that cannot be read says "can't read progress" rather than disappearing. **Counters now follow the run:** winning no longer clears them (it wiped nine-guild progress on the way into Endless), and they are stored in the sidecar when the game saves, at each milestone start, and restored when the run is continued. *(Implemented 2026-12-13; not yet seen in game.)* |
| 128 | A full-size Hazard | **One filler-only challenge: a Hazard on the map reaches range 7**, its maximum (Alice, 2026-12-13). A Hazard starts at range 2 and grows by 1 each time it triggers, every five turns, so about 25 turns. Hazards spawn from Citizen rank up. Counted at the end of a turn. `EXCLUDED`. *(Implemented 2026-12-13; seen in game.)* |
| 129 | A blueprint with 20 charges | **One filler-only challenge: hold one blueprint with 20 or more charges** (Alice, 2026-12-13). Blueprints of the same building stack in one slot; checked whenever a consumable is gained. Multi-tile cards stack fastest (Palisade 9, Wall 6, Rail 4 a card). `EXCLUDED`. *(Implemented 2026-12-13; checked in game just under and at the target.)* |
| 130 | Win without shopping | **One filler-only challenge: win a run having bought nothing from the shop** (Alice, 2026-12-13). Buying is paying gold for a card, a pack, a reroll, a remove or a ban, and an Archipelago cache is a card. Refreshing, repairing and selling are allowed. The Checks tab says "still possible" or names the first purchase. `EXCLUDED`. Rejected the same day as too easy, free or bland: seating a full council, 5x a milestone's points, wins without votes, rerolls or rewinds, every house stage at once, Dimensional Dose placement. The total is now **172** locations. *(Implemented 2026-12-13; seen in game.)* |
| 131 | Player-facing names follow the game's text | **Every name the player sees matches the game's own display text, verified against its localization strings** (Alice, 2026-12-18: "the name is Warrior, not Sensei"). Councillors `Farmer` and `Sensei` display as **Cultivator** and **Warrior**; milestones `Dwelling` / `Hamlet` / `Village` as **Isolated Dwelling** / **Tiny Hamlet** / **Quaint Village**; `Rail` as **Railway** and `MagicPortal` as **Portal** in challenge labels; and **Dismiss/Dismisses** replaces player-facing "Ban/Bans" ("Progressive Dismisses", "Dismiss Bundle", "Hold 10 Dismisses", "Dismiss Every Building in Your Pool"). Internal ids and location names stay unchanged; `display_item` / `display_location`, `Names.Shown` and the Checks-tab labels carry the words. The guild display name **Maritime** (code `Marine`) was already done in row 88/2026-12-14, and `Progressive Rewind` now displays as **Progressive Extra Weeks** (the game calls them extra weeks; id unchanged). `Council Favour` vs the game's `Council Vote` was left as-is (Alice uses "Favour"). The first Endless rung now reads "Finish 1 Endless stage" rather than naming Metropolis. *(Implemented 2026-12-18; world validates, client builds clean.)* |
| 132 | Hazard range challenge raised | **`Challenge.BigHazard` now needs a Hazard at range 9**, not 7 (Alice, 2026-12-18: the corruption-radius challenge was too easy). Supersedes the range-7 target in row 128. The world's readable name ("Let a Hazard Grow to Range 9") and the client's target and Checks-tab label move together. *(Implemented 2026-12-18; world validates, client builds clean.)* |
| 133 | Ban-everything counts draftable buildings | **`Challenge.BanAll` counts unlocked buildings that are either already dismissed or currently pass vanilla's `CanAddToDraftingPool`**, not every unlocked tag in `_allInPool` (Alice, 2026-12-18: stuck at 35/39 with no building options). Some unlocked buildings cannot be offered at a given moment — Temple wings already on the map or missing their prerequisite wing, Reservoir/Irrigation map conditions, Quay without a port/crane, Inn without enough rares, vote-gated Arcane/Rogues buildings, our payoff gates — so they can never be dismissed and made the challenge impossible. The check now also re-evaluates at the end of each turn, not only on `DismissTag`, so a board that is already empty of options completes. Supersedes row 93's "every building in the run's pool". *(Implemented 2026-12-18; world validates, client builds clean.)* |
| 134 | Hazard range challenge is range 8 | **`Challenge.BigHazard` needs a Hazard at range 8, and its text hints that Hazards stop growing at range 7** (Alice, 2026-12-19). `_Hazard.Activate` only adds range while `Range < 7`, so 8 takes one boost after that: a range building supply, an adjacent Town Bell or Looking Glass, +1 each. Supersedes the range-9 target in row 132, which needed two. The rule stays rank 3: Town Bell is a Neutral starting building. *(Implemented 2026-12-19; world validates, client builds clean, checked in game just under and at the target.)* |
| 135 | Buildings ladder scaled up | **"Buildings on the map at once" becomes 25 / 50 / 100 / 150 / 200 / Fill**, from 10 / 25 / 50 / 75 / 100 / Fill (Alice, 2026-12-19). Set from the logged peaks of the 2026-12-18 session: of 17 runs, 10 reached 25, 8 reached 50, 5 reached 100, 1 reached 150 (best 165). `Buildings.200` and `Buildings.Fill` are `EXCLUDED`; `Buildings.150` takes over 75's place in `LATE_LOCATIONS`. Every map has about 629 buildable tiles, so 200 always fits. Ids are append-only: `Buildings.10` and `.75` are retired, `.150` and `.200` are added at the end. Amends row 94. *(Implemented 2026-12-19; world validates, client builds clean, seen in game.)* |
| 136 | Difficulty pacing | **`Progressive Difficulty` stays off slow checks, and 12 copies ship for the 10 that are needed** (Alice, 2026-12-19: the unlocks came too slowly to finish a seed in reasonable time). Nothing had paced them since the `Wins.N` ladder of row 56 was retired (row 90). **Three groups:** *filler only* (44, unchanged: shop caches, challenges, top rungs); *slow* (32, `SLOW_LOCATIONS`: Council Rewards 6-20, Endless 5/10/15, Buildings 150, hold 100 gold, hold 20 rerolls/removes/dismisses, Temple, both collections, both secret guild unlocks, maxing the Wizard or the Spymaster, both all-pairs checks), which hold anything but difficulties and the Council; *steady* (96), which hold anything. The other 13 maxed councillors, Multiplier x5/x10 and Activations 50/100 are steady, being easy with care (Alice), but the Council is still barred from those four rungs (`NOT_EARLY_LOCATIONS`), since it should arrive in the first run or two. The two spares replace filler and also cover copies that land in slow spots of other worlds, which no rule here can reach. **Estimate** (100 solo seeds, 21 pairs + rank 10, a run-by-run model partly on guessed rates): the tenth copy arrives around run 10 rather than 21, and by run 14 rather than 46 in four seeds out of five. Supersedes row 54's late list and row 135's `LATE_LOCATIONS` entry. Rejected: early items alone (little effect), later Council Rewards expecting more difficulty (none). *(Implemented 2026-12-19; not yet played.)* |
| 137 | Council reward items keep the vote | **An Archipelago council reward pays its item and the councillor's vote**, as vanilla pays the vote on top of its own reward (Alice, 2026-12-19). The client had dropped the vote from every marked request, and the request now says "an Archipelago item & [vote]". It also keeps the Spymaster's first request (hard slot, 10% once the Witch is in), whose only reward is the vote behind `Unlock.Rogues`. Amends row 91. *(Implemented 2026-12-19; seen in game.)* |
| 138 | Offers name their item | **A shop cache card and a council reward show which item they unlock and for whom** (Alice, 2026-12-19: common in other randomizers, and more interesting). Council rewards are therefore **drawn at random** from those left when the request is offered, as caches already were, instead of in order; one not taken goes back. Being equally easy, all 20 need only the Council (row 91's 4 / 7 / 10 copies are gone) and leave row 136's slow group, now **17** checks, with 111 steady. The reward number travels in the marker (`Marker - N`), so it survives save and reload. **Lookup:** one silent scout per connection, shared with row 78's markers because the library keeps a single pending scout; no hints are created and nothing is logged. Offline, offers read as before. **Estimate** (row 136's model): the tenth difficulty moves from about run 10 to run 12. *(Implemented 2026-12-19; seen in game.)* |
| 139 | Caches hold real items, and offers are hinted | **Shop caches may hold progression, and an offer the player has seen is logged as a hint** (Alice, 2026-12-19). *Caches:* an unbought one returns to the bag, so none can be lost, and in practice they are among the easier checks, more so with shop refreshes and slots. They leave `EXCLUDED` and join row 136's slow group, so guilds and other key items can land there but never `Progressive Difficulty` or the Council. They stay in logic from the start: a cache replaces a shop card, and heirloom cards are dealt from the first run (row 80). Groups are now 34 filler only, 27 slow, 111 steady. Supersedes the safety guard of section 8 and row 15. *Hints:* the item becomes a free server hint when the request selection appears, or when the player is inside the shop with the card, not while the shop is still skippable. Each is sent once, and not if the location is already hinted. Amends row 138. *(Implemented 2026-12-19; seen in game.)* |
| 140 | Request type badge | **Each council request on offer carries a small Archipelago icon for its type's check, at its lower right** (Alice, 2026-12-19): in colour while the check is still to be had, faded once done, absent if the seed has no such check. It names no item. Rejected: previewing the item, as shop caches and council rewards do (row 138). *(Implemented and seen in game 2026-12-19.)* |
| 141 | More check badges | **The same icon marks two more choices that lead to a check** (Alice, 2026-12-19): each open guild's banner at guild select ("Win with <guild>"), and each councillor ("Max out the <councillor>"), on their icon in a request and above their portrait in the council room. Same states as row 140. Rejected: guild pairs (the game shows their wins and best rank, row 142), the rank selector (one win covers every rank below it), and anything reached just by playing. *(Implemented and seen in game 2026-12-19.)* |
| 142 | Wins are saved | **The game's record of wins now survives a restart** (2026-12-19). Vanilla writes `Unlocks.save` only while awarding XP and unlocks, which `UnlockGate` suppresses, so no Archipelago profile ever had one and guild select forgot every pair's wins and best rank. The client saves after each win. On connecting it matches the record to this seed's own checks: wins of pairs not won in this seed are dropped (a profile belongs to a slot name, which can be reused), and pairs won before the record was lost come back as one win at Explorer, their real rank being unknown. *(Implemented and seen in game 2026-12-19: a win kept over a restart, restored after deleting the file, dropped on another seed.)* |
| 143 | The game's words, where it has one | **Every player-facing term uses the game's own word if one exists**, read from its localization strings, whatever anyone (Alice included) happens to call it (Alice, 2026-12-19). Extends row 131 and reverses its "Favour" exception. Council Favour is **Council Vote**; quests are **requests**; turns are **weeks**; activations are **triggers**; councillor, heirloom and blueprint packs are **Voting Ballots**, **Heirloom Chests** and **Blueprint Satchels**, sized Small and **Large**; "Endless Mode" is **Endless**; and three request types follow the request's own text (**Gain Rerolls**, **Create Blueprints**, **Score with a Category**). Building Supplies are **Building Upgrades** ("Building Supplies" is an heirloom). "Pack" stays for packs in general, which the game also uses. Our own inventions keep our names (Rumour, Gold Purse, Bank, Shop Cache). Ids are unchanged. **One exception:** `Progressive Difficulty` stays, though the game says "Rank", because other players in a multiworld understand it (row 44; confirmed by Alice, 2026-12-19). *(Implemented 2026-12-19; the world's names apply from the next seed.)* |
| 144 | Dismiss-everything waits for the stage gates | **Until Quaint Village `Challenge.BanAll` counts every unlocked building in the pool; from then on only those dismissed or draftable now** (2026-12-19). Row 133 counted only what could be drafted at the moment, but the game opens its pool by stage: a few starters, the rest at Tiny Hamlet, the Temple's wings at Quaint Village. So four dismissals at the start of a run completed the challenge. Buildings held back by the map or by votes still do not count, as in row 133. *(Implemented and checked in game 2026-12-19: 8 of 36 at the start, silent at 35 of 36 in Quaint Village, fired at 36.)* |
| 145 | Rumours wait for the reward | **A request's rumours are told when its reward is claimed, not when the request is finished** (Alice, 2026-12-19). A claim refused for want of a slot tells nothing yet. Skipping the reward still tells them: the request was done. Amends rows 96 and 111. *(Implemented 2026-12-19; not yet seen in game.)* |
| 146 | Changing guilds mid-run is not a new run | **The run's counters start over only when a newly loaded run picks its guilds** (Alice's seed, 2026-12-19). The Politician's fourth vote changes the run's guilds through `GameController.SelectStartingCategories`, the call that starts a run, so the client forgot which guilds had been built, the peaks, and the first purchase: Nine Guilds lost its progress, and Win Without Shopping could be won after shopping. *(Implemented 2026-12-19; not yet seen in game.)* |
| 147 | Shorter Bank text | **The Bank tab explains gifts in one line and greys unavailable gifts instead of saying when they can be used** (Alice, 2026-12-20). "A claimed gift lasts for that run." merges into the reset line: "Gifts are one-time bonuses. Gifts reset in N wins." (the reset stays in wins, since the timer counts wins only — row 89; a seed without recharge shows only the first sentence). The per-gift "kept until ..." waiting reasons are removed; a gift that cannot be claimed now is greyed like its disabled Waiting button (row 105's wording is superseded, its waiting behaviour unchanged). *(Implemented 2026-12-20; client builds clean.)* |
| 148 | Council Votes extend the Council chain | **Banked Council Votes are now copies 14+ of `Progressive Council`, so all ordinary councillors unlock before any vote gift arrives** (Alice, 2026-12-20). Copies 1-13 keep the row 86/109 chain (Council + three councillors, Small ballots, three more councillors, Large ballots, the last seven councillors); each copy after 13 is a banked Council Vote. The filler weight is unchanged (4), but the world now rolls that weight as extra `Progressive Council` copies and classifies copies past 13 as filler; the literal `Council Favour` item is no longer placed in new seeds, though it stays in the registry and the client still counts it so old seeds keep working. Client: `Grants.CouncilChainLength` (from new `slot_data.council_chain_copies`, falling back to the order and pack steps); excess copies toast "Council Vote banked", are excluded from the Items tab's Council n/13 chain total, and appear under Gifts as Council Vote copies. Supersedes row 62's independent Council Favour filler. Wizard and Spymaster remain earned. *(Implemented 2026-12-20; world validates, client builds clean.)* |
| 149 | Progressive Paints and Free Paint gifts | **One `Progressive Paints` chain replaces `BasicPaints` and `AdvancedPaints`, and some filler gift weight moves to paint copies** (Alice, 2026-12-20: paints are hard to unlock). Copy 1 unlocks Basic Paints, copy 2 unlocks Advanced Paints, and every copy after 2 banks a **Free Paint** gift (a random currently valid paint consumable); the two unlock copies are progression, extras filler. One copy is requested in `early_items`, so Basic Paints opens early. Filler weight moves to `Progressive Paints: 3` from Gold Purse 4→3, Council Vote 4→3 and Free Pack 3→2 (Free Heirloom stays 2; total unchanged). Client: `slot_data.paint_unlock_copies` (fallback 2), first copies add the `BasicPaints`/`AdvancedPaints` mechanics (Rainbow/Ghost mapping unchanged), excess copies show as Free Paint in Bank and Gifts, and claiming rolls any valid paint from `ConsumablesPool.GetPaintRoll` after RefreshPool (payoff gates still apply) into a free consumable slot; waits for Basic Paints and Building Supplies. Items tab shows Paints n/2. Legacy `Mechanic.BasicPaints`/`AdvancedPaints` stay registered and still work for old seeds. *(Implemented 2026-12-20; world validates, client builds clean, fresh seed generated.)* |
| 150 | Mechanic unlocks are never filler | **Every mechanic unlock item is progression-classified, even when no access rule names it** (Alice, 2026-12-20: `Complete Milestones Early` was sitting on the x100 multiplier check in her run; she had to hint for it). `Items._PROGRESSION_ITEMS` now includes `MECHANIC_ITEMS` alongside the logic-required mechanics, so single unlocks (`ChooseWhenToEndMilestone`, `GoldPerWeekEarly`, `Skip`, `ShopRefresh`, legacy paints) cannot land on `EXCLUDED` locations; extra copies of progressive mechanics remain filler via the existing per-copy overrides (`bundles`, Council past 13, Paints past 2). No placement or rule change for extra copies. *(Implemented 2026-12-20; world validates, fresh seed generated.)* |
| 151 | Checks tab groups Challenges at the bottom | **Collections, Secret guilds, Temple and Challenges merge into one Challenges group at the bottom of the Checks tab** (Alice, 2026-12-20), below Shop caches; the separate Temple, Collections and Secret guilds headers are gone. Rows keep their original wording, hints and progress readings; only the grouping/order changes. Client-side display only, no new seed needed. *(Implemented 2026-12-20; client builds clean.)* |
| 152 | Cache/reward balance | **20 Shop Caches and 10 Council Rewards** (Alice, 2026-12-20: caches are much easier, so roughly twice as many). Total locations stay 172: 10 Council Reward checks become 10 extra Shop Cache checks. `Cache.Shop.11-20` are appended after every existing registry id so no old location id moves; `Reward.Council.11-20` are retired (registered but not created). Active caches keep `RULE_ALWAYS` and stay in `SLOW_LOCATIONS`; active rewards still need the Council. Client reads `slot_data.shop_cache_count` and `council_reward_count`, falling back to 10/20 for old seeds, so both old and new rooms pick the right number of cache/reward locations. Supersedes row 91's 20 reward count and updates the counts in row 139. *(Implemented 2026-12-20; world validates, fresh seed generated, client builds clean.)* |
| 153 | Long hint tooltips wrap and grow | **Tooltips cap at the window width and size vertically from the wrapped text** (Alice, 2026-12-20: long hint text did not scale vertically). Width is the longest line (or wrapped width) capped to the window minus margins, and height comes from `CalcHeight` at that width. Client display only. *(Implemented 2026-12-20; client builds clean.)* |
| 154 | Brown Gold challenge | **New filler-only challenge `Challenge.BrownGold`: produce 5 or more Manure in one week** (Alice, 2026-12-20). A week is a game turn (one placement and its trigger chain); the client counts Manure buildings created during it via `BuildingController.BuildBuildingAt` and resets the count at `GameController.EndTurn`. World: appended after all existing registry ids (`Cache.Shop.11-20`); requires Agricultural (the whole track when tiers shuffle, like other building challenges); `EXCLUDED` like the other challenges. The total is now **173 locations** (one extra filler item). Checks tab reads "Produce 5 manure in one week" and progress shows the week's count/best. *(Implemented 2026-12-20; world validates, fresh seed generated, client builds clean.)* |
| 155 | Nomadic challenge | **New filler-only challenge `Challenge.Nomadic`: have 5 or more Nomad's Wagons at once** (Alice, 2026-12-20). `MapChallenges` counts map buildings tagged `NomadWagon` at the end of a turn (same map-count machinery as Pyres/Slums/Chests); reading shows `n now`. World rule uses the Wizard/Arcane route (`earned["Wizard"]`), since Nomad's Wagon is an Arcane guild building that only enters the draft pool after a Wizard vote. Location appended after `Challenge.BrownGold`; total locations now **174** (one extra filler item). *(Implemented 2026-12-20; world validates, fresh seed generated, client builds clean.)* |
| 156 | Hazard challenge back to range 7 | **`Challenge.BigHazard` needs a Hazard at range 7 again** (Alice, 2026-12-20). Supersedes range 8 from row 134 (and range 9 from row 132); restores row 128's original target. Label reads "Get a Hazard to Range 7". Rule stays rank 3. *(Implemented 2026-12-20; world validates, client builds clean.)* |
| 157 | Buildings ladder rebalanced | **Buildings on the map is now 25 / 50 / 75 / 100 / 150 / Fill** (Alice, 2026-12-20): the early 25/50/100 curve stays, 75 returns, 200 is retired, and 150 remains the slow-pacing top numeric rung. `.75` was already registered from the first ladder, so it is reactivated without moving ids; `.200` joins `.10` as retired. Total locations stay 174. Supersedes row 135's ladder. *(Implemented 2026-12-20; world validates, fresh seed generated, client builds clean.)* |
| 158 | No legacy IDs during active development | **Retired locations and items are deleted outright until the first numbered release** (Alice, 2026-12-20: no compatibility plumbing during active dev). Removed old registry history (`Wins.*`, obsolete building tiers, `Reward.Council.11-20`, `Council Favour`, legacy paint mechanics, `Guild.Arcane`/`Guild.Rogues` items) and old-seed fallbacks from the world and client. Empty `RETIRED_LOCATIONS` / `RETIRED_ITEMS` stubs remain as the place to append names after a numbered release. Current ids are renumbered cleanly; all active checks/items stay (174 locations, 48 item names). The existing local dev seed needs regenerating. *(Implemented 2026-12-20; world validates, fresh seed generated, client builds clean.)* |
| 159 | Summary tab shows count denominators | **Remove the Max difficulty line from the Summary tab; show checks and items as done/total** (Alice, 2026-12-21). Checks use the seed's location catalogue (`AllLocations.Count`); items use the sum of slot_data's `item_pool`. Both reuse the existing complete-progress green highlight. *(Implemented 2026-12-21; client builds clean.)* |
| 160 | Dedicated smaller line for check hint tags | **Check hint tags no longer share the check name's line in the Checks tab** (Alice, 2026-12-21). "goal", "wanted: ..." and progression tags use a dedicated smaller line, visually distinct from the goal/check label. *(Implemented 2026-12-21; client builds clean.)* |
| 161 | Tracker search bars | **Checks and Items have separate case-insensitive search fields above their group lists** (Alice, 2026-12-21). Each field filters displayed rows by plain label after stripping IMGUI rich-text tags, keeps group headers with their own filtered done/total, opens matching groups automatically, hides empty ones and shows a compact match count. Search expansion is stored separately from normal group collapse state, and each tab resets its scroll when its query changes. The search text uses the window's full-size bold palette text and a visible labelled Clear search button; the field is aligned and clipped to match its box. Location labels continue to pass through the client's player-facing formatter, so internal IDs such as `Activations.500` are not shown. | Alice |
| 162 | Old-seed cache/reward counts and saved council markers | **Old seeds without `shop_cache_count` / `council_reward_count` fall back to 10 Shop Caches and 20 Council Rewards**, matching row 152 and pre-row-152 seeds; new seeds send 20/10, so the defaults are only for old seeds. A saved council request can carry a reward marker for an index outside the current count (an old seed's saved request can be `Reward.Council.13` while a newer client falls back to 10): marker detection is deliberately independent of the active count so the marker never leaks as a negative gold reward, and stale offers fall back to another unclaimed reward on claim. Shop cache offers also skip locations absent from the seed catalogue. *(Implemented 2026-12-21; client builds clean.)* | Alice |
| 163 | Checks tab raw ids removed | **Check rows no longer append their internal location id** (Alice, 2026-12-21). The dedicated-line tag helper was given the raw location name instead of the rendered label, so every open Checks-tab row showed `...Challenge.BanAll` after its label. It now receives the rendered label, adding only the separate `goal` / `wanted:` tag line. | Alice |
| 164 | Search bar visual polish | **The Checks/Items search field matches the game's framed UI** (Alice, 2026-12-21): a light inset parchment field with a wood rim that turns green on focus, a muted per-tab placeholder ("Search checks..." / "Search items..."), a taller shared field/button height, a gap between field and button, and breathing room above and below the bar. The Clear search button dims while the field is empty. | Alice |
| 165 | No Clear search button | **Remove the Clear search button entirely** (Alice, 2026-12-21). Backspace is enough; the search field now spans the full width of the tracker with the same parchment inset, focus rim and placeholder. | Alice |
| 166 | No Checks-tab helper line | **Remove the helper line below the Checks search bar** (Alice, 2026-12-21): "Start a run to see your progress." / "In brackets: your progress in this run." The rows themselves already show the readings. | Alice |
| 167 | Goal inline, hinted clue, pin toggles | **Check-row tags and Hints-tab pinning** (Alice, 2026-12-21): the green `goal` tag returns to the check's own line; the hinted-item clue stays on its own indented line below and reads `hinted:` instead of `wanted:`. In the Hints tab the status-cycle button is gone; the pin icon at the left of each of our hint lines is the toggle — bright gold when pinned (`priority`), faded when unpinned (`unmarked`), with a hover hint, and an immediate optimistic state flip before the server confirms. | Alice |
| 168 | Pin wording is plain | **Player-facing tooltip says "Pin this hint" / "Unpin this hint" only** (Alice, 2026-12-21); the Archipelago status word "priority" is not shown, and the unused status-label helper is removed. | Alice |
| 169 | Banked extra weeks are progressive | **The `Extra Week` gift is folded into `Progressive Rewind`** (Alice, 2026-12-22), like Progressive Paints (row 149): copies 1 and 2 are starting extra weeks, every later copy banks a one-off Extra Week (+1 week this stage), so a banked week can never arrive before both starting weeks. Its filler weight (1) moves to `Progressive Rewind`. The first two copies still appear in rumours. Supersedes `Extra Week` in row 62 and "no spare copies" in row 65. The client still claims `Extra Week` for seeds generated before this row. *(Implemented 2026-12-22; not yet seen in game.)* | Alice |
| 170 | Councillors are hintable | **Councillors outside the opening three are their own items again** (Alice, 2026-12-22: wants to hint a specific councillor; chain copies are interchangeable, so no location belonged to one). `Progressive Council` is 3 copies (the Council with the first three of `council_order`, Small ballots, Large ballots), then Council Votes; the other ten are `Councillor.<X>` items. One found before the Council waits for it, with a message saying so. Large ballots may now arrive before the sixth councillor and sit unused until then (the game's own condition), relaxing row 109. Councillor items keep the Council's late-location ban. Supersedes row 86's single chain. Item and location counts and ids are unchanged. The client still handles the longer chain of earlier seeds. *(Implemented 2026-12-22; not yet seen in game.)* | Alice |

**No design questions remain.** The design is complete. What stands between this and code is one
unverified technical task: extracting `GuildUnlockConfig` (§18.1).

### Raised in playtest, not yet decided

Nothing open.

---

## 14. World options (consolidated)

| Option | Values | Default | Notes |
|---|---|---|---|
| `goal` | `rank10`, `pairs` | `pairs` | Both compound (§4): `pairs` needs the pairs *and* a rank-10 win |
| `pairs_required` | 5, 10, 21 | 21 | How many faction pairs the `pairs` goal needs; all 21 pair locations always exist and the surplus are optional (§11.7) |
| `shuffle_building_tiers` | `true`, `false` | `false` | Redeal each faction's buildings among its own tiers, starters included; the four Temple wings always travel together (row 66) |
| `council_rumours` | `off`, `sparse`, `normal`, `generous` | `normal` | Rate at which council requests reveal an in-game hint; `off` also removes the Rumour gift (row 96) |

Retired or never built as options — do not put them in a yaml: `item_bias` (retired, row 30),
`include_ruins` (§8, v2), `deathlink` (§10), and `caches` / `endless_checks`, whose counts are fixed in
`data.py` (20 shop caches, 10 council rewards; Endless depths 1, 3, 5, 10, 15). Archipelago **silently ignores** option
names it does not know, so a typo runs a seed on the defaults without complaint.

## 15. Save-state policy — decided

**AP state authoritative, save untouched, achievements neutered.** Belt and braces.

The client must decide what to do with an **existing profile**. Not hypothetical: the reference save on
this machine has 74 runs, all guilds at level 10, 52 recorded victories across ranks 0–10.

`AchievementsHandler.EvaluateAchievements` is called from `Start`, `Update` **and** `AddVictory`, and
derives entirely from `VictoriesState` + lifetime stats. On a maxed save it would fire `WinAll21Combos`,
`WinAll21CombosRank10`, `UnlockArcane`, `UnlockRogues` and all 10 rank achievements **the moment the
game launches** — auto-completing a large block of the location list before the player has done
anything.

So, three rules:

1. **Never write to or replace the save.** No renames, no swaps, no fighting Steam Autocloud. The
   player's 74 runs stay exactly where they are.
2. **Pre-existing state is never consulted.** Unlock predicates return AP state. The client keeps its
   own sidecar (`ap_state.json`) next to `Unlocks.save`, never inside it.
3. **Neuter `AchievementsHandler` by swapping its `IAchievementPlatform` for a no-op**, re-armed per
   scene. This is the exact trap ComboMod documents: `AchievementsHandler` is a scene singleton, so
   leaving a menu destroys the neutered instance and builds a fresh one with the real Steam platform.
   The guard must track the instance and re-arm.

**Consequence that matters:** with `Achieve` neutered, it is no longer a usable check hook. Every check
must come from an explicit game-event hook — `VictoriesState.AddVictory`, `UnlockStateController.ManusallyUnlock*`,
`MilestoneManager.CompleteCurrentMilestone`, `CouncilQuest.CompleteQuest`, `Ruin.Activate`, shop
purchase. That is a *good* constraint: it makes "AP mode is event-driven, never state-driven" a hard
invariant, and it means no check can ever be satisfied by something the player did before the seed
existed.

---

## 16. Client behaviour

### 16.1 Lifecycle

```
launch ─► load ap_state.json ─► connect ─► reconcile ─► apply grants ─► idle
             (absent = new)        │                                    │
                                   └─ fail: retry with backoff,         │
                                      never block the game              │
```

The client must be **fully usable offline**: the game launches, runs and saves exactly as vanilla if the
server is unreachable, minus AP items. No modal dialogs, no exceptions escaping into Unity's main loop —
a thrown exception in a Harmony patch takes the whole feature group with it (the trap ComboMod documents
in its handoff).

### 16.2 When an item arrives

| Grant kind | Applied | Rationale |
|---|---|---|
| `guild`, `tag_batch`, `councillor`, `mechanic` | **immediately**, then force `BuildingPool.InitializePool()` | the draft pool must reflect the new content on the next draft, not the next run |
| `slot`, `shop_slot`, `utility` | immediately | pure count reads, recomputed per lookup |
| `pack_kind`, `potion_kind` | immediately | roll filters are consulted live |
| `rank` | **next run** | the current run's `_currentRank` is fixed; changing it mid-run invalidates milestone thresholds already displayed. Toast must say so explicitly |

Every arrival gets an in-game toast, including "Rank Up — applies next run". Silence is how players fail
to notice they got something.

### 16.3 When a check fires

1. Event hook runs → build the canonical location ID.
2. If already in `Checked`, drop it. **Dedupe is at the ID level, not the event level** — a single run
   legitimately fires several locations at once.
3. Append to `Checked`, **flush to disk**, then send. Persist-before-send means a crash or a disconnect
   can never lose a check; the reconnect path re-sends the unacknowledged tail.
4. If the ID is in `required_pairs` or is `Rank.10`, update goal progress and, once complete, report the
   goal.

### 16.4 Per-run state

Nothing global resets on a new run. The only per-run client state is **which shop caches have been
offered this run** and the run's current rank, both memory-only. Checks are campaign-wide one-shots, so
a run that is lost contributes exactly what it already contributed before it died.

### 16.5 Failure and abandonment

Exactly as §10: no checks, no penalty, no event. Detect the ending-screen-without-victory transition only
to clear per-run memory and log. **Never** treat a failed run as a death for DeathLink purposes.

---

## 17. Out of scope (v1)

Explicitly not being built. Listing these to protect the schedule:

- **Boons and curses** — deferred to v2 (§9). Filler is plain unlocks.
- **Map ruins caches** — deferred to v2 (§8). Shop caches only.
- **DeathLink** — excluded. A 30-minute run is too much to lose to another player's mistake, and making
  it fair would need milestone-aware rules we have no data for.
- **PopTracker / map pack** — nice-to-have, not v1.
- **Steam achievement integration** — actively excluded; achievements are neutered (§15).
- **Co-op / multi-game sharing** — Combolands has no co-op, so this is pure multiworld.
- **Same-seed racing** — impossible, the game exposes no seed (§2).
- **Modifying game assets, prefabs or bundles** — never. Predicates and counts only.
- **Supporting other mods' content** — out of scope; ComboMod coexistence is best-effort.

---

## 18. Unverified claims

Named honestly so nobody mistakes a plan for a fact:

1. **`GuildUnlockConfig` contents are unextracted — and no longer load-bearing.** The 10 objects are
   located (`resources.assets`, ids 3190–3201, named `AgricultureUnlocks`, `ArcaneUnlocks`, …,
   `NeutralUnlocks`, `RoguesUnlocks`) and their `m_Script` is confirmed, but `GuildUnlockConfig` inherits
   extra serialized fields, so a byte-offset parse needs the full inheritance chain. **Worked around
   rather than solved:** tag resolution moved to runtime (§11.3), so this only affects item naming.
2. **Shop cache injection is unproven.** `ShopManager.Populate` + `PackManager` are the intended seams;
   no test has shown an AP cache displaying and purchasing cleanly alongside normal packs.
3. **Vanilla slot / shop-slot / pack-count base values** are data-driven and not yet read.
4. **Victory hook timing** — `VictoryScreenSequence.Show` → `VictoriesState.AddVictory` is inferred from
   call sites, not observed in a running game.
5. **Proton packaging** — BepInEx 5 under Proton is well-trodden but untested on this machine.
6. **Suppressing vanilla progression** (§11.4) assumes no other code path grants unlocks. The call-site
   scan found `AddXp`, `AddUnlockValue`, `AddAccumulatedUnlockProgress`, `AddToUnlockTargetValue` and
   `AddToUnlockedMidRun`; that list is believed complete but is not proven.

---

## 19. Verified game API

Read out of `Assembly-CSharp.dll` metadata (Unity 6000.0.66f2) rather than inferred from call sites.
Everything here is a fact about the shipped build; the client should bind to these signatures and
**not** to remembered approximations.

### 19.1 Unlock gates — namespace `Progression`, on `UnlockStateController`

```csharp
bool IsBuildingUnlocked(GameTag)                 bool IsHeirloomUnlocked(GameTag)
bool IsCharacterUnlocked(CouncilCharacter)       bool IsMechanicUnlocked(GameMechanicUnlock)
bool IsGuildUnlocked(GamePieceCategory)          bool IsGameTagUnlocked(GameTag)
bool IsGuildBanned(GamePieceCategory)
GuildUnlockState GetUnlockStateForGuild(GamePieceCategory)
GuildUnlockConfig GetUnlockConfigForGuild(GamePieceCategory)
```

Suppression targets (all on the same type): `AddXp(GamePieceCategory, int) -> AddXpResult`,
`AddUnlockValue(GamePieceCategory, int)`, `AddAccumulatedUnlockProgress(GamePieceCategory)`,
`ManuallyUnlockTag(GameTag)`, `ManuallyUnlockMechanic(GameMechanicUnlock)`,
`ManuallyUnlockCharacter(CouncilCharacter)`.

### 19.2 Victories — `Progression.VictoriesState`

```csharp
void AddVictory(GamePieceCategory guildA, GamePieceCategory guildB, ProgressionRank rank)
ProgressionRank get_HighestAccessibleRank()     // enum, NOT int
ProgressionRank get_HighestRankAchieved()
bool AnyVictoryWith(GamePieceCategory)          bool AnyVictoryAt(ProgressionRank)
bool HasWonAllCombos()                          bool HasWonAllCombosRank10()
int GetVictoriesCountForPairing(GamePieceCategory, GamePieceCategory)
```

There is **no type named `Victories`** — reach it via `UnlockStateController.get_Victories()`.
`AddVictory`'s arguments are in *play* order, not sorted.

### 19.3 Milestones — `GameState.MilestoneManager`

```csharp
void CompleteCurrentMilestone()                 // parameterless
Milestone get_CurrentMilestone()                int get_CurrentMilestoneIndex()
List<Milestone> get_Milestones()                bool get_IsEndlessMode()
```

`Milestone` exposes `CitySize get_CitySize()` and `string get_MilestoneName()`.

### 19.4 Quests — `Quests.CouncilQuest`

```csharp
void CompleteQuest()                            // parameterless, instance
CouncilQuestType get_Type()                     CouncilQuestData get_Data()
```

The twelve types, matched to the game's own quest text (`strings` over `resources.assets`,
2026-12-12 — 11 of them share the "…this milestone" phrasing, and `FinishEarly` is the twelfth). **Only ten are ever offered**: `FinishEarly` has no quest asset and
`IncreaseBuildingMult` is missing from `_possibleQuests` (row 107):

| Enum member | Quest text |
|---|---|
| `EarnPointsOfCategory` | Score [QuestAmountPoints] more with [QuestTargetCategory] this milestone |
| `RerollTimes` | Gain [RerollCount] more [Reroll] this milestone |
| `RemoveBuildings` | [Remove] [RemoveCount] more buildings this milestone |
| `DismissBuildings` | [Dismiss] [DismissCount] more buildings this milestone |
| `IncreaseBuildingMult` | Increase the {base} [Mult] of [QuestAmount] different buildings this milestone |
| `EarnGold` | Earn [MoneyCount] more this milestone |
| `FinishEarly` | *(none: enum member only, no quest asset; row 107)* |
| `BuildBlueprints` | Create [QuestAmount] more unique [Blueprint] this milestone |
| `UseBuildingSupplies` | Use [QuestAmount] more [BuildingUpgrade] this milestone |
| `UseSpells` | Use [QuestAmount] more [Potion] this milestone |
| `CreateBuildings` | Create [QuestAmount] more buildings this milestone |
| `TransformBuildings` | Transform [QuestAmount] more buildings this milestone |

Two naming traps this settles (Alice, 2026-12-12): `IncreaseBuildingMult` is the **multiplier**
quest, not a building-upgrade one; "use building upgrades" is `UseBuildingSupplies`. And the game
calls the spent item a **[BuildingUpgrade]** in that quest text while also having a "Building
Supplies" item and mechanic, so the client's "Use Building Supplies" label may be the wrong one of
two real names. **Resolved 2026-12-19:** the category is shown as "Building Upgrade"; "Building Supplies" is only the heirloom (row 143).

### 19.5 Guild unlock config — `Progression.GuildUnlockConfig`

```csharp
List<GuildUnlock> GetUnlocksForLevel(int level)
int get_MaxLevel()                              GamePieceCategory get_Guild()
List<GameTag> get_StartingBuildings()           List<GameTag> get_StartingHeirlooms()
GuildUnlock { List<GameTag> TagUnlocks; List<CouncilCharacter> CharacterUnlocks;
              List<GameMechanicUnlock> MechanicUnlocks; }
```

`TagUnlocks` is a plain `List<GameTag>` — there is no nested wrapper to unwrap.

### 19.6 Pools, shop and achievements

```csharp
// GameState.BuildingPool — note InitializePool is NOT parameterless
void InitializePool(bool, GamePieceCategory[])
GameTag[] GetRoll(int, bool, bool, GameTag[])
GameTag   GetSingleRoll(bool, bool, GameTag[])
void      RefreshPool()                         void DismissTag(GameTag)

// UI.Shop.ShopSingle
void Purchase()      void TryPurchase()         bool CanPurchase()
void Init(GameItemType, GameTag, int)

// External.AchievementsHandler (scene singleton)
void EvaluateAchievements()                     void Achieve(Achievement)
```

### 19.7 Traps this lookup exposed

1. **There is no `Guild` type.** Guild identity is `GamePieceCategory`, whose ids are sparse
   (`Agricultural=3, Industrial=4, Martial=5, Commercial=6, Civic=7, Arcane=9, Marine=12,
   Frontier=13, Rogues=14, Neutral=18`). Match on `ToString()`, never on the integer.
2. **`HighestAccessibleRank` returns `ProgressionRank`**, not `int`. A patch returning `int` will
   silently fail to apply.
3. **`BuildingPool.InitializePool(bool, GamePieceCategory[])`** takes two arguments.
4. **Read `CurrentMilestone` in a prefix**, not a postfix — by postfix time the index may already have
   advanced and the check would be attributed to the wrong city size.
5. **`IncreaseBuildingMult`**, not `IncreaseCategoryMult`. The exact 12 `CouncilQuestType` members:
   `EarnPointsOfCategory, RerollTimes, RemoveBuildings, DismissBuildings, IncreaseBuildingMult,
   EarnGold, FinishEarly, BuildBlueprints, UseBuildingSupplies, UseSpells, CreateBuildings,
   TransformBuildings` (0 = `None`, excluded).
6. **Tag id ranges** (measured: 139 buildings, 130 heirlooms, zero overlap):
   buildings/crops `1..268`, heirlooms `500..639`. Split on `id < 500`. Buildings start at **1**, not
   101 — the low ids are nature/crop tags.
7. **`GetUnlocksForLevel`'s level base is unproven** (0- vs 1-based) and cannot be settled from
   metadata. Bound it defensively; a missing tag list must degrade to a coarser grant, never to
   nothing.
8. **The game declares a global `Environment` namespace** (`Environment.MapController`,
   `Environment.MapRenderer`, …), which shadows `System.Environment`. A bare
   `Environment.TickCount` does not compile — fully qualify it. This cost a build failure to find.
9. **Gating by tag is a one-way door.** If the client answers "locked" for a tag that no item can ever
   grant, that content is unobtainable forever — and the two ways to trip it are easy to miss:
   - Tags outside every guild track (`TagsToUnlockInvisibly`, unlisted content) must stay **vanilla**.
     Only gate tags some guild actually claims.
   - A guild's `StartingBuildings` / `StartingHeirlooms` must be **granted with the guild**, not gated
     by a tier item. Tier 1 is an item, so without this the draft pool is empty at seed start and the
     first run is unplayable.

### 19.8 Exact enum spellings

```
CitySize          None=0 Start=1 Dwelling=2 Hamlet=3 Village=4 SmallTown=5 LargeTown=6
                  SmallCity=7 BigCity=8 CapitalCity=9 Metropolis=10
ProgressionRank   None=-1 Explorer=0 Villager=1 Yeoman=2 Citizen=3 Envoy=4 Consul=5
                  Ambassador=6 Governor=7 Chancellor=8 Viceroy=9 Regent=10
GameMechanicUnlock Shop=1 Heirlooms=2 Consumables=3 BuildingSupplies=4 Potions=5
                  Blueprints=6 Council=7 Dismisses=9 Endless=10 RainbowPaint=11
                  GhostPaint=12 Skip=13 Gold=14 GoldPerWeekEarly=15
                  ChooseWhenToEndMilestone=16 Ranks=17
```
