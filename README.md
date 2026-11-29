# Combolands Archipelago

An [Archipelago](https://archipelago.gg) multiworld randomizer for
**Combolands: Roguelike Citybuilder** (Crux Games).

**Status: design complete, first implementation landed, not yet playtested.**

- [`DESIGN.md`](DESIGN.md) — the design. Start here; decisions log in §13, verified game API in §19.
- [`SCOUTING.md`](SCOUTING.md) — feasibility research: what is moddable, the symbols worth hooking,
  and the traps the existing modding scene already paid for.
- [`worlds/combolands/`](worlds/combolands/) — the Python Archipelago world (generation side).
- [`client/Combolands.Archipelago/`](client/Combolands.Archipelago/) — the BepInEx 5 plugin (game side).

## What it is, briefly

An **unlock randomizer**: items are content grants (guilds, ranks, buildings, heirlooms, councillors,
mechanics, slots), and checks are one-shot events across a campaign of ~30-minute runs. 83 locations,
83 items, two orthogonal check ladders (faction pairs and difficulty ranks), two compound goals.

You pick a goal in your yaml:

```yaml
Combolands:
  goal: pairs          # or rank10
  pairs_required: "10" # 5, 10, 21 — only used when goal is pairs
  item_bias: balanced  # content, balanced, systemic
```

## Verification status

What has actually been checked, and what has not:

| Check | Result |
|---|---|
| World: 83 locations, 83 items, all invariants | ✅ `tools/validate_world.py` |
| World: real Archipelago generation | ✅ 18 option combinations in one multiworld, 1494 items |
| Client: compiles against the real game assemblies | ✅ net472, `-warnaserror`, 0 warnings |
| Client: runs in game, patches apply | ❌ **not tested — needs the game** |
| Shop cache injection | ❌ **not implemented** (detection only) |

The two green ticks that matter are compile and generation. Everything behavioural is still a claim,
not a fact.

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
