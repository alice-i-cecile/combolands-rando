# Combolands Archipelago

An [Archipelago](https://archipelago.gg) multiworld randomizer for
**Combolands: Roguelike Citybuilder** (Crux Games).

**Status: playtested end to end (2026-12-11 rehearsal); first real multiworld 2026-12-12.**

- [`DESIGN.md`](DESIGN.md) — the design. Start here; decisions log in §13, verified game API in §19.
- [`SCOUTING.md`](SCOUTING.md) — feasibility research: what is moddable, the symbols worth hooking,
  and the traps the existing modding scene already paid for.
- [`worlds/combolands/`](worlds/combolands/) — the Python Archipelago world (generation side).
- [`client/Combolands.Archipelago/`](client/Combolands.Archipelago/) — the BepInEx 5 plugin (game side).
- [`docs/RUNNING.md`](docs/RUNNING.md) — **how to actually set up and play it**, including the two
  Proton traps that stop BepInEx loading at all.

## What it is, briefly

An **unlock randomizer**: items are content grants (guilds, difficulty, buildings, heirlooms,
councillors, mechanics, slots, packs), and checks are one-shot events across a campaign of ~30-minute
runs: pairs, difficulty ranks, milestones, quests, factions, a win ladder, Endless depth, the Temple,
the Bookshelf and Jewellery Box, gold hoards and stockpiles, Arcane/Rogues, and every councillor's top tier.
158 locations and 158 items (a random mix of small gifts pads the pool), two compound goals. Each AP slot plays on
its own fresh game profile; your real save is never touched.

You pick a goal in your yaml:

```yaml
Combolands:
  goal: pairs          # or rank10
  pairs_required: "10" # 5, 10, 21 — only used when goal is pairs
  shuffle_building_tiers: false # true: redeal each faction's buildings, starters included, among its tiers
  council_rumours: normal # off, sparse, normal, generous — how often council requests reveal a hint
```

`council_rumours` is a word, not a number: the rumour list holds every real item, so the option picks
how *often* a hint is revealed. There is no count to set. (Spell it right — Archipelago silently
ignores option names it does not recognise.)

Hints work like any Archipelago game (`!hint Civic`, `!hint Slots`, and every item name), and the AP
window shows them: a Hints tab, a hint button beside every missing item, and your held hints listed
under each item until found.

## Verification status

What has actually been checked, and what has not:

| Check | Result |
|---|---|
| World: all invariants (counts, rules, ids, pools) | ✅ `tools/validate_world.py` |
| World: real Archipelago 0.6.8 generation | ✅ 6-player multiworlds, both goals, all `pairs_required` |
| Client: compiles against the real game assemblies | ✅ net472, `-warnaserror`, 0 warnings |
| Client: loads under Proton, every patch group applies | ✅ 49 groups, 2026-12-11 |
| Client: milestone checks → server → items | ✅ live, 2026-12-11 |
| Client: win → faction, pair, rank and win-count checks | ✅ live, 2026-12-11 |
| Client: shop populates under AP gating | ✅ live, after the shop-card floor fix |
| Client: per-slot fresh profile, real save untouched | ✅ live; `Unlocks.save` hash unchanged |
| Gold Purse payout, `Gold.Hold.30`, one starting heirloom and consumable slot | ✅ live, 2026-12-11 |
| The bank: gifts banked on arrival, claimed in a run (gold, rerolls, potion, vote, extra week) | ✅ live, 2026-12-11 |
| Runs start with 1 rewind; unlocks from progressive bundles apply at once | ✅ live, 2026-12-11 |
| Reroll lock: a dropped gain shows its marker and plays its sound | ✅ live, 2026-12-11 |
| Shop sized from shop-slot items (1 card + 0 packs at the start) | ✅ live, 2026-12-11 |
| Other locks (removes/refresh/paint/packs/slots), new checks (Endless, Temple, collections, stockpiles, Arcane/Rogues, councillor tiers), progressive guilds | ⚠️ built and generating; **not yet seen in game** |
| Shop cache offers: rolled on stocking, shown inside the shop, bought for 25 gold | ✅ local seed, 2026-12-12 (three bugs had hidden them; see client README) |
| Building multiplier rungs and two more challenges (row 95) | ⚠️ built, generating; readings seen live at baseline, no rung reached yet |
| Checks batch (rows 90-94): win ladder retired; council rewards; buildings on the map; activations in one turn; two filler-only challenges; Free Blueprint / Heirloom / Pack gifts | ✅ local seed, 2026-12-12: council reward sent, gifts claimed, building rung at the right count. ⚠️ Not completed in a test: both challenges, Fill the map, activation rungs |
| First real multiworld playtest (2026-12-11): fixes in `docs/PLAYTEST-NOTES.md`, rows 66–74 | see rows below |
| Tier shuffle deals starting buildings; Temple wings as one unit; draft roles follow the deal | ✅ live: a Civic + Frontier opening offered the dealt Starters |
| AP window text colours (gamma fix); owned items bold blue | ✅ live |
| Guild levels from tiers; end screens say "Find X in the multiworld" / "next: tier 2" | ✅ live (level 7 at T3) |
| Zero-card shop until a card mechanic is held | ✅ live: empty shop opens and closes cleanly |
| Hints tab, hint buttons, inline hints, status re-marking, rumours as server hints | ✅ live on a two-player test seed |
| Opt-in progression markers (`MarkProgressionChecks`) | ✅ live |
| Red/Green paint gating, councillor heirlooms → gold, council requests filtered, Village/Small City ban bonus, mid-run ban button layout | ⚠️ built; **not yet seen in game** (need real play to reach) |

The decisions behind all of the above are in `DESIGN.md` §13, rows 17–79.

## Build

World (needs Archipelago):

```bash
cp -r worlds/combolands /path/to/Archipelago/worlds/
python tools/validate_world.py     # standalone, no Archipelago needed
```

Client (needs the game installed and BepInEx 5.4.x):

```bash
export COMBOLANDS_MANAGED="$HOME/.steam/steam/steamapps/common/Combolands/Combolands_Data/Managed"
cd client/Combolands.Archipelago && dotnet build -c Release
```

See the client README for the deploy loop and the list of unverified game APIs.

## Not included, by design

No game files. No extracted assets, no decompiled assemblies, no reference DLLs, no save data.
Combolands is a paid game; this repository contains only source and prose. Anything derived from the
game binaries is gitignored and must stay that way.

## License

[MIT-0](LICENSE) — public domain equivalent, no attribution required.

Combolands is © Crux Games. This project is unaffiliated.
