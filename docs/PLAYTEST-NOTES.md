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
