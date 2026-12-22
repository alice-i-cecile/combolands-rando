# Playtest notes

Raw observations from real play, to triage and fix later. Newest session first. Each note says
what was seen; a fix goes in only once it has been decided (see `DESIGN.md` §13).

Spoiler rule: no notes about where this seed's items are placed, or what the logs reveal about it,
until the seed is finished.

## 2026-12-20 — local solo session (21 pairs, slot `Alice`)

- **Hints tab showed "unspecified" buttons** (Alice). Fresh hints — rumours and our own — carry Archipelago's `HintStatus.Unspecified`, and the status-cycle button printed the raw enum word. The label now reads **"unmarked"**, which clicking moves to priority as before.
- **Multi-line hint tooltips lacked vertical space** (Alice). `DrawTooltip` sized its box with `GUIStyle.CalcSize` while `wordWrap` was on, which under-measures height for newline-separated locations. Width still comes from `CalcSize`, height now from `CalcHeight`.
- **Shop and economy grouping on the Items tab** (Alice). "Mechanics: shop and economy" mixed two unrelated items. **Fixed (2026-12-20):** Gold for Weeks Early moves to "Mechanics: run"; Shop Refresh joins the shop-slot items in a renamed **"Shop"** group (rows Shop Refresh, Shop Card Slot, Shop Pack Slot).
- **Banked Council Votes should come after all ordinary councillors** (Alice, 2026-12-20). The independent `Council Favour` filler could arrive early and be spent on the first three councillors. **Done (row 148):** extra `Progressive Council` copies past the 13-copy unlock chain are banked Council Votes, keeping the same filler weight; the old literal item still works for existing seeds.
- **Guild order in the Checks/Items tabs was alphabetical** (Alice, 2026-12-20). Guild wins, pair rows (and the guild names inside pair labels), and the Items tab's Guilds group now use the in-game order: Agricultural, Frontier, Martial, Commercial, Marine, Industrial, Civic, then Neutral, Arcane, Rogues.
- **Paints are hard to unlock** (Alice, 2026-12-20). **Done (row 149):** Basic/Advanced become one `Progressive Paints` chain (copy 1 Basic, copy 2 Advanced, extras bank **Free Paint** gifts for any valid paint), one copy is an early item, and filler weight moved from Gold Purse, Council Vote and Free Pack onto 3 paint weight (Heirloom stays 2). Client keeps legacy paint items working.
- **Single mechanic unlocks were classified as filler** (Alice, 2026-12-20): `Complete Milestones Early` landed on the x100 multiplier check in her run, and she had to hint for it. **Fixed (row 150):** all `MECHANIC_ITEMS` are progression-classified; only extra copies of progressive mechanics are filler, so lone unlocks can no longer land on excluded checks.
- **Checks tab group layout** (Alice, 2026-12-20): Collections, Secret guilds, Temple and Challenges were split across four groups. **Changed (row 151):** merged into one **Challenges** group at the bottom of the Checks tab, below Shop caches.
- **Cache/reward balance** (Alice, 2026-12-20): Shop Caches are much easier than Council Rewards, so the world now has **20 Shop Caches / 10 Council Rewards** (2:1), total locations unchanged. Cache.Shop.11-20 appended; Reward.Council.11-20 retired; client reads counts from slot_data with old 10/20 defaults.
- **Long hint tooltip height** (Alice, 2026-12-20): the tooltip measured at its unwrapped width, so long text did not wrap and its height stayed one line. **Fixed (row 153):** width is capped at the window width and height is measured with `CalcHeight` at that width.
- **New challenge idea: Brown Gold** (Alice, 2026-12-20): produce 5 or more units of Manure in a single week. **Implemented (row 154):** `Challenge.BrownGold`, filler-only, counted from Manure creations per turn.
- **New challenge idea: Nomadic** (Alice, 2026-12-20): have 5 or more Nomad's Wagons at once. **Implemented (row 155):** `Challenge.Nomadic`, filler-only, counted from map buildings at end of turn and gated on the Wizard/Arcane route.
- **Hazard challenge range** (Alice, 2026-12-20): drop `Challenge.BigHazard` from range 8 back to **range 7** (row 156); label and target updated together.
- **Buildings ladder rebalanced** (Alice, 2026-12-20): 200 was too hard and 150 very tough. **Changed (row 157):** **25 / 50 / 75 / 100 / 150 / Fill**, reusing the old `.75` location and retiring `.200`.
- **Legacy compatibility removed during active development** (Alice, 2026-12-20): deleted retired location/item registry history and old-seed fallbacks; left empty `RETIRED_LOCATIONS` / `RETIRED_ITEMS` stubs for after the first numbered release. Existing dev seed requires regeneration.
- **Summary counts show denominators** (Alice, 2026-12-21): dropped the Max difficulty line; Checks and Items now read done/total using the seed's location catalogue and item pool.
- **Check hint tags moved to their own smaller line** (Alice, 2026-12-21) in the Checks tab, clearly separated from goal/check text.
- **Search bar on the Checks and Items tabs** (Alice, 2026-12-21): case-insensitive filters were added above the group lists. Each tab keeps its own query and scroll; filtering strips colour markup before matching, expands matching groups, hides empty ones, and shows a match summary. The clear button empties the active field. Search text now uses the same full-size bold colour treatment as the tracker, with the field aligned and clipped correctly; the button is labelled **Clear search**. Normal group collapse state is kept separate, so collapsed groups behave correctly outside search and search expansion cannot leak into ordinary browsing.
- **Internal activation IDs were visible as goals** (Alice, 2026-12-21): `Activations.500` and similar identifiers must not be player-facing. The existing Checks-tab formatter renders the family as “500 triggers in one week”; the new search-label regression check keeps the world formatter and client formatter aligned.
- **Pin tooltips drop "priority"** (Alice, 2026-12-21): hover text now just says "Pin this hint" / "Unpin this hint" (row 168); the server status stays mapped internally.
- **Goal tag inline, "hinted:" wording, Hints-tab pin toggle** (Alice, 2026-12-21): `goal` sits back on the pair label's line while the hinted-item clue keeps its own line and now says `hinted:`. The Hints tab status-cycle button is replaced by clicking the pin icon on the left of each hint line (gold = pinned, faded = unpinned, hover says which click does) (row 167).
- **Checks helper line removed** (Alice, 2026-12-21): dropped "Start a run to see your progress." / "In brackets: ..." under the search bar (row 166).
- **Clear search button removed** (Alice, 2026-12-21): backspace is free. The search field now spans the full width (row 165).
- **Search bar layout polish** (Alice, 2026-12-21): the search field looked like a flat dark strip jammed against the tabs and Clear button. **Improved (row 164):** parchment inset field with wood/green focus rim, per-tab placeholder text, shared taller field/button height, spacing on both sides, and a dimmed Clear button while empty.
- **Checks tab appended raw location ids** (Alice, 2026-12-21): rows displayed e.g. `Summon the Arcane (first Wizard vote)Unlock.Arcane`, `Dismiss every building in your poolChallenge.BanAll`. The label builder passed the raw id to the tag helper instead of the rendered label. **Fixed (row 163):** rows now show only the friendly label plus the dedicated smaller tag line.
- **Druid's hard request offered “-7104 gold”** (Alice, 2026-12-21): the value was the client's hidden council-reward marker (`-7091 - Reward.Council.13`) leaking into the vanilla reward text. The old seed sends no cache/reward counts, and the legacy-cleanup commit had reversed the fallback defaults to 20 caches / 10 rewards, so reward 13 was outside the recognised range. **Fixed (row 162):** old-seed fallbacks restored to 10 Shop Caches / 20 Council Rewards, saved marker recognition no longer rejects indices outside the active count, and shop caches only offer locations present in the seed.

## 2026-12-18 — new multiworld (room `58818`, slot `Alice`)

### Balance notes

- **"Dismiss every building in your pool" broke at 35/39 with no building options left** (Alice,
  2026-12-18: "I'm at 35/39 with no building options available right now"). **Cause:** `CountBans`
  counted every *unlocked* building in `_allInPool`, but vanilla's own `CanAddToDraftingPool` excludes
  some unlocked buildings at any given moment (a Temple wing already on the map or still missing its
  prerequisite wing, Reservoir/Irrigation map conditions, Quay without a port or crane, Inn without two
  rares, a Wizard/Spymaster vote-gated Arcane/Rogues building, our own payoff gates), so they can never
  be offered and can never be dismissed. **Fixed (2026-12-18):** the target now counts unlocked
  buildings that are either already dismissed or currently pass `CanAddToDraftingPool`; the check also
  re-evaluates at the end of each turn (and the log names any unlocked-but-not-draftable buildings), so
  an already-stuck board completes on the next turn instead of needing another dismiss.
  **Corrected (2026-12-19, row 144):** that made it far too easy, since only a few starters can be drafted at the
  start of a run and dismissing those finished it. Every unlocked building counts until Quaint Village.

- **The corruption-radius challenge is a bit too easy** (Alice): raise `Challenge.BigHazard` from
  **range 7 to range 9**. **Fixed** (2026-12-18) in the world display name ("Let a Hazard Grow to Range
  9") and the client's target and Checks-tab label.
  **Amended (2026-12-19, row 134):** Hazards stop growing by themselves at range 7, so the target becomes
  **range 8** (one boost) with a hint saying so. Implemented, not yet seen in game.

- **The "buildings on the map" ladder is far too easy** (Alice). On the very first run of the seed,
  playing Maritime, she hit every numeric rung — `Buildings.10`, `.25`, `.50`, `.75` and `.100` all
  fired (confirmed in the log) — leaving only `Buildings.Fill`.
  **Direction (Alice):** scale all five numeric thresholds up; keep `Buildings.Fill` (every buildable
  tile) where it is as the last rung. Exact new numbers undecided. Touch points when we do it: the
  ladder lives in two places that must agree, `worlds/combolands/data.py` (`BUILDING_THRESHOLDS`, which
  also names the locations `Buildings.<n>`) and `client/Combolands.Archipelago/MapChecks.cs`
  (`BuildingThresholds`), plus the hard-coded `Buildings.100` / `Buildings.75` references in
  `HARD_EXCLUDED_LOCATIONS` / `LATE_LOCATIONS` and the Checks-tab wording in `UiTracker.cs`.
  **Decided (2026-12-19, row 135):** 25 / 50 / 100 / 150 / 200 / Fill. Implemented, not yet seen in game.

### Design notes

- **Names that differ from the game's own display text** (Alice: "the name is Warrior, not Sensei. Can
  you please do a pass for other mismatches like this?"). Audited our player-facing names against the
  game's localization strings in `resources.assets`, **fixed** (source + world display table; client
  installed 2026-12-18; the world's names apply from the next seed):
  - **Endless label:** the first Endless check now reads **"Finish 1 Endless stage"** (Alice,
    2026-12-18: "Finish Metropolis should just be 'Finish 1 Endless stage'"), in the world display name
    and client Checks tab alike; the higher rungs say "Finish N Endless stages".
  - **Councillors:** `Farmer` shows as **Cultivator** and `Sensei` as **Warrior**
    (`CouncilCharacter.Farmer.Name` / `.Sensei.Name`). World `display_item`/`display_location` map them
    (`Max Out the Cultivator`, `Max Out the Warrior`); client `Names.Shown` and the Items tab's council
    list do the same.
    **Rechecked (2026-12-19):** all 15 councillors' names and votes were read from `resources.assets`, and only these
    two differ. Four places skipped the mapping and now use it: the rumour speaker, the Items tab's guild lines
    ("Marine"), the nine-guilds "missing" list and the hint-request toast.
  - **Milestones:** `Dwelling` / `Hamlet` / `Village` show as **Isolated Dwelling** / **Tiny Hamlet** /
    **Quaint Village** (`Milestone.Name.*`). Fixed in world `display_location` and the Checks tab.
  - **Buildings in challenge labels:** `Rail` displays as **Railway** (not "Rails") and `MagicPortal`
    displays as **Portal** (not "Magic Portal"): now "Connect 20 Railways" and "Have 3 Portals at once".
    Checked the rest against the same table — Slums (`ShantyTown`), Effigy Pyre, Treasure Chest, Quay,
    Hazard, Wall, Palisade, Plaza, Flowers, Furniture, Nature, Enchantment, Bookshelf, Jewellery Box,
    the guild names and the milestones/ranks otherwise already match.
  - **Bans are Dismisses:** the game says **Dismiss** / **Dismisses** (`Purchase Dismiss`, `Dismiss
    gained`, `Dismiss spent`, `Gain dismissals`); it has no "Ban". Player-facing text now says
    **Progressive Dismisses**, **Dismiss Bundle**, `+2 dismisses`, `Hold 10 Dismisses`, `Dismiss Every
    Building in Your Pool`, `a dismissal`; internal ids/location names stay as they are, and the
    world's `display_item` maps `Progressive Bans` → `Progressive Dismisses` so old seeds keep working.
    The client's `Names.Shown` also maps `Bans` → `Dismisses` for existing seeds.
  - **Extra weeks, not "rewinds":** the game calls them **extra weeks**, and the starting-week item
    displays as **Progressive Extra Weeks** (Alice, 2026-12-18). Internal id stays `Progressive
    Rewind`; the world display table and client `Names.Shown` map it, the Items tab group is "Extra
    Weeks", and the toast reads "Progressive Extra Weeks: one more extra week in every run".

- **Claiming an in-game council request reward is hard-blocked when slots are full** (Alice). After
  finishing a council request, the reward claim (heirloom/consumable/etc.) was refused while the
  matching slots were full; Alice believes the base game allows this. **Direction (Alice):** these
  should be warnings, not hard blocks. Triage when picked up: we did not see an obvious client slot
  check on the council-reward claim path (`CouncilRewards.Patch_ProcessReward` returns true for
  marked rewards; `CouncilGifts` only swaps heirlooms while Heirlooms is locked), so check whether
  vanilla `QuestReward.ProcessReward` returns false on `HasSpace`, whether one of our patches is
  changing that path, or whether the AP reward replacement is involved. No fixes today.
  **Closed (2026-12-19), no change:** this is vanilla. `QuestReward.ProcessReward` refuses heirlooms and blueprints
  with no free slot; the reward stays claimable, and the milestone waits until it is claimed or skipped. Alice:
  leave it alone.

- **Explanatory text is far too verbose** (Alice). Example: **Council's Favor** says "a random
  councillor's vote, to use when you like" (`Filler.Effect`), when it should just be **"a random
  councillor's vote"**. General direction, not just this line: audit the player-facing explanatory
  strings across the AP window and item/gift descriptions and cut the extra clauses. No fixes today.
  **Done (2026-12-19):** shortened the Council Favour and Free Blueprint lines, the Bank, Checks and Hints
  intros, and the bank-recharge, Rumour, council-gift and Extra Weeks toasts.
  **Done (2026-12-20, row 147):** merged the Bank's two explanatory lines into "Gifts are one-time
  bonuses. Gifts reset in N wins." and dropped the per-gift "kept until ..." reasons, greying the gift
  text instead.

- **The consumable panel did not redraw after the Artist vote's extra slot** (Alice). Getting an extra
  consumable slot from the Artist councillor's vote left the panel mis-laid-out. This is the game's own
  vote effect, not an AP `Slot.Consumable` item arriving, so `Slots.OnSlotItem`'s
  `CreateConsumableSlot(true)` + `PanelLayout.Refresh` path never runs. Related to the already-open
  layout-refresh complaints for this panel (2026-12-12: the ban unlock's `RerollLock` refresh was
  contradicted in play) — likely wants a patch on the game's own `CreateConsumableSlot`/vote path
  rather than another caller-side refresh. No fixes today.
  **Fixed and seen in game (2026-12-19):** `PanelLayout.Refresh` now runs after the game's own
  `CreateConsumableSlot`, so the Artist's second and fourth votes resize the panel too.

## 2026-12-14 — new seed (room `62082`, slot `Alice`)

### Design notes

- **"Maritime", not "Marine"** (Alice). Player-facing text should use "Maritime" for the guild.
  `Marine` is the game's `GamePieceCategory` name, so code identifiers, item and location ids and
  `DESIGN.md`'s API references keep it. **Done (2026-12-14):** the world's readable names (`display_item`,
  `display_location`) and the client's labels and toasts (`Names.Shown`) say Maritime. Takes effect for seeds
  generated with the new apworld; the running seed keeps its old names in the data package.

## 2026-12-12 (later) — long campaign (room `52291`, slot `Alice`)

**Seed over (Alice, 2026-12-13).** It was played entirely on the 2026-12-12 00:32 client: that evening's builds
(rows 97 and 99, "Use Potions", the Free Pack text) went to `common/BepInEx`, because the deploy command in
`RUNNING.md` §3 and the client README climbs one folder too many. Fixed and installed 2026-12-13.

- **A councillor pack was unlocked before any councillor** (Alice). `Progressive Councillor Pack`
  turns on the small package of favour packs (`ShopGate`: contents `CouncilVote`, pack tier 1), but the
  Council chain had not yet delivered a councillor, so there was nothing to spend a favour on. Dead on
  arrival rather than wrong, and only for the first copy: the tier is counted, not consumed.
  **Decided (row 98):** favour packs are gated behind the first councillor in `ShopGate` — world logic
  cannot express it, since no rule names the pack. Not yet implemented. Row 55 shipped the pack "on
  top of `Mechanic.Council`" and row 86 then delivered councillors one copy at a time, which is the gap
  it fell through.
  **Superseded (2026-12-13, row 109):** packs become steps of the Council and Blueprints chains instead.

- **Heirloom slots grew and their box did not** (Alice: "the heirloom count increased, and we didn't relayout
  their box"). A `Slot.Heirloom` item arriving mid-run calls `HeirloomsPanel.AddSlot` (`Slots.OnSlotItem`)
  but nothing rebuilds the panel, so the frame keeps its old size and the new slot does not fit. The
  consumable panel needed exactly this and got an explicit `RebuildLayout` call (`RerollLock`, `47f2a85`);
  the heirloom panel has no equivalent, and whether it exposes a private one like `ConsumablesPanel`
  does is unchecked. Same shape as the earlier "ban button appeared, the panel kept its old frame" note.
  **Correction (2026-12-13):** vanilla `AddSlot` does re-lay the panel out, once, after 0.1 s. The frame is a nested
  `ContentSizeFitter`, which likely needs a second pass (the consumables panel does two). Untested.

- **The shop cache should be a normal shop slot** (Alice). Today it is a separate overlay window beside
  the shop (`Ui.DrawShopOffer`: 25 gold, rolled at 60% when the shop is stocked, cleared when you leave)
  rather than an item in it. The sentinel-card path already exists and is **dormant**: `ShopCache.TryClaim`
  looks for an `[AP Cache]` marker in a purchased card's identity, and its own docs say nothing inserts
  such a card — so the work is to inject one card when the shop is populated instead of drawing a window.
  Open, not decided: does the cache card take one of the shop's own card slots (so `ShopSlot` items make
  it likelier to appear, and the shop-card floor applies) or an extra one on top; does it keep a fixed 25
  gold or use the card's price; and "not bought" still means it goes back in the bag and may be offered
  again.
  **Decided (2026-12-13, row 110):** it takes a normal card slot; price and chance unchanged.

- **Council rumours toast badly** (Alice: "two at once, faded too quickly, and didn't have enough vertical
  space"). Three separate causes, all in the toast layer rather than in the rumour logic:
  - *Two at once*: `Rumours.OnRequestCompleted` reveals up to the seed's rate in a loop (hard request =
    2 under `normal`, row 96), so both `Ui.Notice` calls land in the same frame — two identical slips
    start their timer together and the player cannot tell which came first.
  - *Too quick*: every toast lives `ToastSeconds = 7f` (Ui), which is sized for `Item: Gold Purse`, not
    for a full sentence of speaker + item + location.
  - *No vertical space*: toasts are one fixed line (`ToastHeight = 28 * Scale`) and `_toastStyle` has no
    `wordWrap`, so a rumour's text cannot wrap onto a second line even when it needs one (the width is
    measured, the height is not).
  Triaging, not decided: give hint toasts their own longer (or dismiss-on-click) lifetime; let them wrap
  and size the slip to two or three lines; and either merge the reveals of one request into a single
  toast ("The Admiral whispers about two things", then both lines) or queue them a few seconds apart.
  Note the rumour is also a real server hint, so it is never *lost* — it is readable in the Hints tab —
  which makes this polish rather than a data bug.
  **Decided (2026-12-13, row 111):** one combined, wrapping toast per request, about 15 seconds.

- **The consumables panel still does not grow for a ban unlock** (Alice: "the resize of the right panel when
  getting bans didn't seem to work"). `47f2a85` re-lays the panel out on a mid-run Rerolls/Removes/Dismisses
  item (`RerollLock.OnItem`: `RefreshSpecialConsumablesUI(true, true, true)` then the private
  `RebuildLayout`), and in play the frame still keeps its old size — so that fix, which the 2026-12-11 notes
  call "fixed (pending install)", is **contradicted in play** and should be reopened rather than re-logged
  as newly seen.
  What the log does and does not say: `Progressive Bans` maps to `Dismisses` in `Filler.Unlocks`, so the
  guard does not silently skip; and `GameApi.InvokeByName` would log `<Type>.<method> not found` if either
  call missed. This session's log has **neither** — no `not found`, no `lock:` warning — so the calls
  either landed and changed nothing, or `FindSingleton(ConsumablesPanel)` returned null (which
  `InvokeByName` treats as a silent false). Candidates, in the order worth checking: the three booleans'
  meaning on `RefreshSpecialConsumablesUI`; layout timing (a `RebuildLayout` in the same frame the button
  becomes active can read stale sizes — vanilla only calls it from `Start` and `CreateConsumableSlot`,
  where it runs inside the panel's own flow); the wrong instance (scene-singleton churn, as with
  `BuildingPool` and `AchievementsHandler`); or the panel being merely a child of the layout group that
  actually sizes the right-hand column. Needs a temporary log line (panel rect and button rect before and
  after, once per unlock) before guessing further.

- **The bank refuses claims with full panels, and the vote gift should hand over a consumable** (Alice:
  "the 'Random council vote' bank should generate the consumable when used. These all refuse to be used when your
  consumable/heirloom slots are maxed"). What the code does today: `Filler.CannotClaim` refuses `Progressive
  Potions`, `Progressive Supplies` and `Free Blueprint` when `ConsumablesPanel.HasSpace(false)` is false, and
  `Free Heirloom` with no free heirloom slot; the gold purse, the reroll/remove/ban bundles, `Extra Week` and
  `Free Pack` are not slot-gated. **`CouncilFavour` is not slot-gated either, because `GiveVote` applies
  `AddVoteFor(random unlocked councillor)` directly and never creates an item** — so the "vote" Alice wants to
  hold as a consumable does not exist yet; that half is a change of shape, not a bug.
  **Decided (row 105):** refusing and staying banked is the right behaviour — Alice was not sure what happened,
  which is the real defect. So the claim needs to *say* it: the refusal line should read as "kept in the bank
  until you have a free slot", not as a refusal. The vote-as-consumable change stands on its own and is the only
  code change here; everything is client-side.
  **Correction (2026-12-13):** the vote consumable does exist: favours are consumables of type `CouncilVote`, rolled by
  `ConsumablesPool.GetFavourSingle`.

- **Is "activations in one turn" counting what it says?** (Alice: "I really feel like I should have hit 50 by now on
  this current run. Is it counting buildings triggering multiple times in the same turn correctly?"). The value is
  real — the hook reads the game's own `_scoringTriggerCounter` after each `ExecuteNextTrigger` and keeps the max,
  and this session's per-run peaks are 26, 23, 42, 30, 24 on maps of 50-76 buildings. What has never been verified
  is **what that counter counts**, and our own notes disagree: `GameApi.ScoringTriggerCounter` is commented
  "reset per Run", while DESIGN row 94 calls it the per-chain counter and says each firing is one activation. If it
  is per-chain it counts every fire and 42 is simply 42; if it is coarser (per run, or once per building touched)
  then the reading undercounts and the rungs `10 / 25 / 50 / 100 / 250 / 500` are scaled wrong.
  **Measurement, decided but not built (Alice: log it for now):** at each `TriggersCompleted`, log the counter's
  final value, the number of `ExecuteNextTrigger` calls since the previous chain end, and the number of distinct
  buildings those calls touched. Counter == calls settles it as per-chain and honest; a counter that keeps climbing
  across turns settles it as per-run and means both the label and the thresholds are wrong.
  **Answered (2026-12-13), no measurement needed:** `EndTurn` queues everything and calls `TriggerQueue.Run` once;
  `Run` zeroes the counter, and every building firing adds one, repeats included (heirlooms do not count). The
  readings are honest.

## 2026-12-12 — local test seed (slot `TierTest`)

- **Shop caches had never appeared** (Alice). Three client bugs, fixed in `75fa793`: shop patch
  classes without `[HarmonyPatch]`, the window gated on the storefront, the wrong `ChangeMoney`
  overload. Bought one end to end on a local seed.
- **Secondary milestone hook was inert too** (Alice: fix it). Now credits each milestone at
  completion, so a run ended at the victory screen still gets Capital City (seen live). The dev
  milestone key now calls the game's own completion, so milestone screens, shops and the victory
  screen all run in tests. Metropolis/Endless branch not reached (seed lacks Endless).
- **Bank recharge counted a real win** ("come back in 2 wins" after the first victory).
- Side finds: Recent items showed **"Mechanic: AdvancedPaints"** (raw name; fixed with the checks
  batch: "Advanced Paints unlocked"). Not yet fixed: the end screen showed **Martial at Level 0** right
  after its tier 1 arrived mid-victory, and **Civic at Level 0** after a tier arrived mid-run (row 70's
  level sync may lose to the end-screen animation, or skip items received mid-run).
  **Fixed (2026-12-19), not yet seen in game:** the levels were right, the text was stale. Both end screens write it
  once, when built; now they refresh it when shown and whenever an item arrives.
- **Checks batch (rows 90-94)** built and tried on a local seed: new Checks groups, Council Reward 1
  sent from a hard request, Free Blueprint / Heirloom / Pack claimed, "Have 10 Buildings" at the
  right count. Two bugs found and fixed on the way: scenery counted as buildings (all five building
  rungs fired on turn one), and the map's special buildings (Bandit Camp, Treasure Chest, Magic
  Portal) counted toward the nine guilds. Ban counting seen live ("1/33 of this run's pool": two
  guilds' starting sets, their unlocked tiers and the draftable neutrals). Dismiss is the icon, then
  the small button over a card; right click drops a held card (Alice). Not completed in a test: the
  ban-everything and nine-guild challenges, Fill the map, any activation rung (peak was 2).

## 2026-12-11 (later still) — third seed (archipelago.gg room, slot `Alice`)

Room: Alice (Combolands), Autopelago, OpenTTD. Same options; apworld `e842c5fb`, client as of
`394ab14` (row 81 openers, Guild Progress re-toggle).

### Notes

- **Wizard's Tower should need Potions** (Alice): it hands out a potion per activation. Done as row
  82 (`BuildingGate`), pending install. Reroll/remove-only buildings followed as row 83 (Arsenal,
  Grove, Kelp Field, Lantern, Wheat Field).

- **Summary should show recent checks and what they sent** (Alice). Done as row 84, pending install.

- **Arcane arrived as an item, without its quest** (Alice). Row 85: the secret guilds are now earned
  by their councillor's first vote; world change, so from the next seed.

- **A councillor arrived before the Council; base councillors felt off** (Alice). Row 86: one
  Progressive Council chain, Council plus three councillors first, then one per copy in a per-seed
  order. World change, from the next seed.

- **Recent items should say where they came from** (Alice). Row 87, pending install.

- **Other games saw dotted names ("Mechanic.Council")** (Alice). Row 88: readable item and location
  names; world change, from the next seed.

- **Bank recharge** (Alice's idea, row 89): built, from the next seed. Side find while testing: the
  dev milestone key into Endless queues a stray `Milestone.Metropolis` check (that location no longer
  exists; the client logs and keeps it). Harmless; worth tidying.
  **Fixed (2026-12-19):** newer clients already dropped it as not in the seed; the start-of-milestone hook no longer
  sends it at all.

## 2026-12-11 (later) — second seed (archipelago.gg room, slot `Alice`)

Room: Alice (Combolands), Autopelago, OpenTTD. Options: `goal: pairs`, `pairs_required: 21`,
`shuffle_building_tiers: true`, `council_rumours` default (12). Client and apworld as of `20b6e0c`.
Connected first try.

### Notes

- **Openings that cannot score.** Row 67 hands Starter roles to the first buildings of the dealt
  starting set, with no check that they earn points. This seed: Civic's Starters are Temple wings
  (the four-wing unit took both Starter slots and the Secondary), Commercial's are Reliquary and
  Vault, Marine's Lighthouse and Canal — support pieces with nothing to score from at milestone 1.
  **Decided (row 81, option A):** one vanilla Starter pinned per guild as a guaranteed opener;
  Temple wings, Irrigation, Quay, Canal and Statue never take a Starter role. Pinning changes the
  deal, so this seed's tiers shift once when the update is installed.

- **Guild Progress screen showed the wrong guilds unlocked** (Agricultural and Frontier, vanilla's
  defaults, unlocked; found guilds locked). The flags were synced correctly (log), but
  `UnlockScreenController` toggles its rows only once, in `Start`, and `Show` never redoes it for
  major guilds. **Fixed** (pending install): a postfix on `Show` re-toggles every row from AP.

- **Seed abandoned: hard-locked** with no way to score in many factions, on the pre-row-81 build
  (the opener bug above). Row 81's build was installed just after; its first run logged a vanilla
  Starter heading every guild's starting set. Next seed starts on that build.

## Status after the same evening's fixes

Every note below was triaged with Alice and decided in `DESIGN.md` §13, rows 66–79:

| Note | Outcome |
|---|---|
| Base buildings should be shuffled too | fixed, row 66 |
| Opening drafts repeat the same two buildings / only Apiaries | fixed, row 67: the cause was draft groups, not rarity; Starter/Secondary roles now follow the deal |
| Lodging House strong early | accepted as chaos, row 73 |
| No heirloom slots at the start | as designed; the hidden-heirloom bug behind it fixed by row 68 |
| Shop fallback sold heirlooms with nowhere to put them | fixed, row 72 (no single cards until a card type is held) |
| Paints needing their mechanic (Green, Red) | fixed, row 69 |
| Items tab: can't tell what's unlocked | fixed: all window text was gamma-darkened (`fe6aa11`); owned items bold blue |
| Councillor heirloom rewards bypass the lock (Scythe) | fixed, row 68 (10 gold while Heirlooms is locked) |
| End-of-run guild screen shows vanilla hints | fixed, rows 70–71 |
| Bans unlocked mid-run, panel didn't make room | fixed (`47f2a85`) |
| Guild-level ban bonuses never fire | fixed, row 70 |
| Council requests only possible ones | fixed (`a0bb319`) |
| First login timed out while the room woke up | row 74: friendlier status |
| Archipelago hints (asked after the session) | rows 75–79: Hints tab, hint buttons, inline hints, Council rumours, item groups |
| Tag randomization idea | parked at Alice's request |
| Seed length and starting difficulty settings (YAML options) | parked for later (Alice, 2026-12-12) |

## 2026-12-11 — first real multiworld (archipelago.gg room, slot `Alice`)

Room: Alice (Combolands), Autopelago, OpenTTD. Options: `goal: pairs`, `pairs_required: 21`,
`shuffle_building_tiers: true`. Client and apworld as of `919fc44`.

### Connection

- First login timed out while the room woke up; the retry connected about 15 s later. Harmless,
  but the window could say "room waking up, retrying" rather than showing nothing.

### Notes

- **Base buildings should be shuffled too.** `shuffle_building_tiers` only redealt T1–T4, so each
  guild's starting buildings were always vanilla. **Fixed the same evening** (`DESIGN.md` row 66):
  starting buildings join the deal, and the four Temple wings always come as one batch. Alice ruled
  out a playability guarantee for a guild's starting set.
- **The room was reset** before real play got going (another game in the room needed fixing), so the
  next notes come from a regenerated seed with the change above.
- New room up (same three slots, same options), client and apworld as of `bbd2f92`. Connected
  first try.
- **Opening drafts repeat the same two buildings.** Each run's first offers only have basic buildings
  to choose from, and this seed's starting sets hold very few, so every run opens with the same pair.
  Likely cause: the opening pack sets `PoolGuarantees.SetGuaranteedRarities(Rarity.Common)`
  (`PackData`), and `BuildingPool.GetRoll` skips anything of another rarity. Vanilla starting sets
  are mostly Common, but the row 66 deal can leave a starting set with only one or two Commons.
  Options to weigh: keep starters' Common count per slot when dealing (deal Commons among Common
  slots), guarantee N Commons in the starting slot, or widen the opening guarantee when the Common
  pool is tiny. Not a broken pool: later drafts still offer everything held.
  Worse case seen later: a run whose opening offered **only Apiaries**, i.e. a single Common across
  both picked guilds' starting sets. Strong argument for the rarity-preserving deal.
- **Lodging House is very strong early.** Vanilla holds it back until Commercial's first track level;
  with starting buildings in the deal it can be on offer from the opening turns, where it is "kind of
  broken". Expected consequence of row 66 rather than a bug. If it keeps dominating, options are a
  per-building floor (some buildings never deal into the starting slot) or leaving it as part of the
  chaos the option promises.
- **"Do I not have any heirloom slots?"** Working as designed (`Mechanic.Heirlooms` is an item; the
  heirloom bar appears with 1 slot when it arrives), but surprising. The window or a toast could say
  "Heirlooms: locked (item)" so the missing bar is explained. Related wart: while neither Heirlooms
  nor Blueprints is held, the shop floor (`Grants.MechanicGranted`, `ShopFloorMechanic`) allows
  Heirloom cards so the shop never empties, which can offer heirlooms with nowhere to equip them.
  Consider flooring with something usable instead (e.g. a gold-only or consumable card) or making
  `Mechanic.Heirlooms` or Blueprints an early item.
- **Some paints need their mechanic as well as the paint unlock.** A paint whose payoff is a
  locked mechanic is a dead consumable; Alice was offered Green paint without Rerolls. **Red** pays
  out in removes (Alice), so it should also need `Removes`. From the decompile: **Green** pays out in rerolls
  (`PaintingBuilding` maps it to `TriggerType.RerollGained`), so it should also need `Rerolls`.
  **Blue** is already gated on `Dismisses` by vanilla (`ConsumablesPool.RefreshPool`/`GetPaintRoll`
  check `IsMechanicUnlocked(Dismisses)`), which our mechanic patch answers with `Progressive Bans`; it
  needs confirming in play. **Purple** is vanilla-gated on Wizard votes. Gold and White still to
  check. Fix shape:
  extend the `PaintGate` strip with a paint → mechanic table, and mirror it in the world's rules if
  any check depends on a paint.
- **Items tab: hard to tell what's unlocked.** Owned vs missing differs only by text colour (owned
  "Council" in a muted blue, missing items in the ink brown); on parchment they read as the same.
  Owned and missing are interleaved alphabetically, and partials ("Potions 0/2") look like misses.
  "Guilds 3/56" counts guild steps, not guilds, so the header doesn't say which guilds you have.
  Ideas: a clear marker per line (green tick/box drawn as a texture, since the pixel font may lack
  ✓), owned items listed first or missing ones dimmed/greyed, bold or green for owned, partials as
  "1/2" in green; Guilds header as "3 guilds, 3/56 steps" with per-guild step lines like the Summary.
  **Root cause found (a reskin regression, row 64):** `Ui.ItemColor = Theme.Blue` renders as
  near-black navy `#071a3c` and `MutedColor = Theme.InkMuted` as dark brown `#341f14` (sampled from
  a screenshot), both chosen for the old dark window. "Muted" ended up darker than the body ink.
  Also `UiTracker.cs:233` paints partly-collected guild lines `Color.white`, near-invisible on
  parchment. Fix: owned = the game's green `#40792d` (bold), missing = a light faded ink (around
  `#a08c72`), partial = ink; audit every `Color.white` in `UiTracker` and `Ui` for the parchment skin.
  **Deeper cause, fixed the same evening:** not just the two colours. *All* window text is darkened
  (Ink `#4c3832` renders `#120a08`, green `#40792d` renders `#0d3006`): each channel is (c/255)^2.2,
  i.e. the game renders in linear colour space and IMGUI text colours get converted once more, while
  textures (the parchment) don't. `Theme.Text()` pre-corrects with `.gamma`; every text colour and
  `Paint()` go through it. Owned items are now bold blue, partials ink, missing muted. Pending a
  visual check after the next restart.
- **Councillor heirloom rewards bypass the Heirlooms lock.** Alice got a Scythe from a councillor
  (Farmer at 4 votes): its effect works but it's invisible, because the heirloom bar is hidden until
  `Mechanic.Heirlooms` arrives. `CouncilFavour.RunCharacterVotesBehaviourOnEquip` calls
  `HeirloomsPanel.AddHeirloom` directly for several councillors: Admiral 2 (Captain's Hat), Farmer 4
  (Scythe), Jester Hat at 4, Antiquarian (Bookshelf/Jewellery Box, a gem or tome; pack at 4). It
  probably also ignores the slot count. Options: (a) show the heirloom bar whenever it holds anything,
  treating the reward as a gift that outranks the lock; (b) swap the reward for gold or a consumable
  while Heirlooms is locked, as quest and pack rewards already are (`RerollLock`); (c) make
  `Mechanic.Heirlooms` a prerequisite in logic for those councillors' top-tier checks. Leaning (a):
  the reward is the councillor's identity and an invisible heirloom is the only real bug.
- **End-of-run guild screen shows vanilla unlock hints** (Alice). The post-run XP screen still says
  "reach level N to unlock X" from the vanilla guild tracks, but under AP those unlocks come from
  items (and with the tier shuffle the named building may not even be in that tier). Code to patch:
  `UI.EndingScreens` (`UnlockScreenController`, `UnlockScreenGuild`, `UnlockPopup`,
  `VictoryScreenGuildProgress`, `VictoryScreenSequence`), which read `GuildUnlockConfig`. Options:
  hide the hint lines, or replace them with the AP item that grants the next step (e.g. "next:
  Progressive Civic (T2)", as the Items tab already words it), and suppress any vanilla "unlocked!"
  popups that fire on XP level-ups.
- **Bans unlocked mid-run; the side panel didn't make room.** The ban button appeared but the
  consumables panel kept its old frame: slot poking out of the top, button hanging off the bottom.
  Vanilla only calls `ConsumablesPanel.RebuildLayout` in Start and when a consumable slot is
  added; `RerollLock.OnItem` now calls it after showing the button. **Fixed** (pending install);
  the next run lays out correctly regardless.
- **Guild-level ban bonuses never fire under AP.** Vanilla (`MilestoneScreen`, only with Dismisses
  unlocked): at the Village milestone each picked major guild at guild level >= 5 gives +1 ban; at
  Small City each picked guild at max level gives +1. Both read
  `UnlockStateController.GetUnlockStateForGuild(g).CurrentLevel`, the vanilla XP level, which stays
  0 in an AP profile because `UnlockGate` suppresses `AddXp`. Fix idea: report an AP-derived level
  (held tier T1/T2/T3/T4 maps to level 2/4/7/10, the `TierPositions` edges), so level 5 means T3
  and maxed means T4. Audit other `CurrentLevel` readers first (end screens, loadout info); this
  may also fix part of the end-screen hint problem above.
- **Council requests could be filtered to possible ones** (Alice asked). Vanilla
  `CouncilQuestController.GenerateQuests` / `GenerateInitialFavourQuests` already drop
  DismissBuildings while Dismisses is locked; extend that to the world's `QUEST_MECHANIC_ITEM` map
  (Rerolls, Removes, ChooseWhenToEndMilestone, Blueprints, BuildingSupplies, Potions) by filtering
  `_possibleQuests` in a prefix and restoring it in a finalizer. Five types need no extra mechanic,
  so a round of three always fills. Logic unaffected. **Built** (`QuestGate.cs`), installed with
  the other fixes after the session's first quit.

### Ideas raised during play

- **Tag randomization ("think Nuzlocke")** (Alice). Randomize buildings' minor tags, the way
  Pokémon randomizers shuffle types, so familiar buildings feed unfamiliar synergies. Scouting:
  minor tags are `GamePieceCategory` values (House, Residence, Farm, Crop, Ship, Sacred, Trader,
  Healing, Training, Luxury, Fishing, Monument, ...); a building's set comes from
  `_GamePieceBehaviour.GetBehaviourMinorCategories`, unioned with the major (guild) category in
  `GetBehaviourAllCategories`, so one Harmony postfix with a seeded remap would cover it. To decide:
  shuffle per building (each gets new random tags) or permute tag names globally (every Farm becomes
  a Ship); keep tag counts per building; exclude structural tags (Crop/Irrigator/Nature/Hazard/
  Ruins/Wild, guild majors); whether tooltips and the "Show guild contents" text follow; whether
  any check or rule depends on a tag (Temple, collections do not, by name). Also check what
  "Nuzlocke" should mean here beyond the randomization: a challenge ruleset (e.g. first offer per
  week must be taken, a lost run retires a guild) would be a separate option.
