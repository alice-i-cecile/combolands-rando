# Combolands Archipelago

Design notes for an [Archipelago](https://archipelago.gg) multiworld randomizer for
**Combolands: Roguelike Citybuilder** (Crux Games).

**Status: design complete, implementation not started.**

- [`DESIGN.md`](DESIGN.md) — the design itself. Start here. Decisions log in §13.
- [`SCOUTING.md`](SCOUTING.md) — feasibility research: what the game is, what is moddable, the
  symbols worth hooking, and the traps the existing modding scene already paid for.

## What it is, briefly

An **unlock randomizer**: multiworld items are content grants (guilds, ranks, buildings, heirlooms,
councillors, mechanics, slots), and checks are one-shot events across a campaign of ~30-minute runs.
83 locations, 83 items, two orthogonal check ladders (pairs / difficulty ranks), two compound goals.

## Not included, by design

No game files. No extracted assets, no decompiled assemblies, no reference DLLs, no save data.
Combolands is a paid game; this repository contains only prose and design reasoning. Anything derived
from the game binaries is gitignored and must stay that way.

## License

[MIT-0](LICENSE) — public domain equivalent, no attribution required.

Combolands is © Crux Games. This project is unaffiliated.
