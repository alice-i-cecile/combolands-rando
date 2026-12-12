# Playtest notes

Raw observations from real play, to triage and fix later. Newest session first. Each note says
what was seen; a fix goes in only once it has been decided (see `DESIGN.md` §13).

Spoiler rule: no notes about where this seed's items are placed, or what the logs reveal about it,
until the seed is finished.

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
