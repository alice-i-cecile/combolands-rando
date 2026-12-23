# Running it: full setup

End-to-end instructions for playing Combolands with Archipelago, written from an actual live run on
Linux/Proton. Every claim here has been executed at least once. Where something is untested, it says so.

If you only want the fast path, jump to [Quick start](#quick-start).

---

## 1. What you need

| | |
|---|---|
| The game | Combolands: Roguelike Citybuilder (Steam appid **4075620**). Windows-only build; on Linux it runs under Proton. |
| BepInEx | **5.4.23.3 x64 (Mono)** — not 6.x, which is for IL2CPP. |
| .NET SDK | 8.0 or later, to build the plugin. |
| Archipelago | 0.6.x, to generate a seed and host a room. |
| Python | 3.10+ for the world and the standalone validator. |

You do **not** need a decompiler or the game's source. Every game symbol the client uses is resolved
by name at runtime.

---

## 2. Install BepInEx into the game

### Windows

1. Download `BepInEx_win_x64_5.4.23.3.zip` from the BepInEx releases page.
2. Extract it **directly into the game folder**, so that `winhttp.dll`, `doorstop_config.ini` and the
   `BepInEx/` folder sit next to `Combolands.exe`.
3. Run the game once and quit. BepInEx will create `BepInEx/core`, `BepInEx/plugins` and
   `BepInEx/config`, and write `BepInEx/LogOutput.log`.

> The mistake everyone makes is extracting one folder too deep. If the game launches and nothing
> appears in the log, that is what happened.

### Linux / Proton

Same extraction, into:
```
~/.steam/steam/steamapps/common/Combolands/
```

**Doorstop does not inject under Proton unless you override `winhttp`.** Add to the game's Steam
launch options:

```
WINEDLLOVERRIDES="winhttp=n,b" %command%
```

If you would rather not touch Steam's launch options, use the included script instead — it launches
through **Steam Linux Runtime 4** (see below for why that matters):

```bash
./client/Combolands.Archipelago/scripts/launch-linux.sh
```

### Two Proton traps, both learned the hard way

1. **`WINEDLLOVERRIDES="winhttp=n,b"` is mandatory.** Without it BepInEx silently does not load: the
   game starts fine and `BepInEx/LogOutput.log` is never created.
2. **You cannot run `Proton - Experimental` directly on an older host.** It requires GLIBC 2.38; Ubuntu
   22.04 ships 2.35, and invoking proton by hand fails with
   `wine: could not load ntdll.so: ... version 'GLIBC_2.38' not found`. Steam hides this by wrapping
   everything in *Steam Linux Runtime 4 (sniper)*, which supplies the newer glibc. Any manual launch
   must go through that runtime's entry point — which is exactly what
   `scripts/launch-linux.sh` does.

---

## 3. Build the plugin

```bash
export COMBOLANDS_MANAGED="$HOME/.steam/steam/steamapps/common/Combolands/Combolands_Data/Managed"

cd client/Combolands.Archipelago
dotnet build -c Release -p:BepInExPlugins="$(dirname "$COMBOLANDS_MANAGED")/../BepInEx/plugins/Combolands.Archipelago"
```

On Windows, set `COMBOLANDS_MANAGED` to `...\Combolands_Data\Managed` and use the same command.

`COMBOLANDS_MANAGED` must contain `Assembly-CSharp.dll`, the `UnityEngine*.dll` modules, and copies of
`BepInEx.dll` and `0Harmony.dll` (BepInEx keeps those in `BepInEx/core`, not in `Managed`). The build
fails early with an actionable message if any are missing.

The `BepInExPlugins` argument deploys the three output DLLs. The build prints `Deployed ... to <path>`: check
that it is inside the `Combolands` folder, since a wrong path is created silently and the game keeps
running the old client. Omit it and copy them yourself from
`bin/Release/` into `BepInEx/plugins/Combolands.Archipelago/`.

---

## 4. Set up the Archipelago side

**With an installed Archipelago (0.6.x, the usual case, and what a host needs):** package the world
and drop it into `custom_worlds/`:

```bash
cd worlds && zip -r combolands.apworld combolands -x '*__pycache__*'
cp combolands.apworld /path/to/Archipelago/custom_worlds/
```

Whoever generates the seed needs this exact `.apworld`; a seed generated with an older copy will not
match the client.

> **Unknown option names are silently ignored.** In 0.6.x neither the retired `item_bias` nor a typo
> such as `council_rumour` produces a warning: the yaml generates happily with the defaults. A bad
> *value* for a real option does fail loudly (`KeyError: Could not find option "12" for
> "CouncilRumours"`), so check the spelling against the four options below.

**From a source checkout:**

```bash
git clone --depth 1 https://github.com/ArchipelagoMW/Archipelago
cp -r worlds/combolands Archipelago/worlds/
cd Archipelago && python -m pip install -r requirements.txt
```

Write a player yaml — `Archipelago/Players/yourname.yaml`:

```yaml
name: YourName
game: Combolands
Combolands:
  goal: pairs          # rank10 | pairs
  pairs_required: "5"  # 5 | 10 | 21 — only used when goal is pairs
  shuffle_building_tiers: false # true: redeal each faction's buildings, starters included, among its tiers
  council_rumours: normal # off | sparse | normal | generous — how often council requests reveal a hint
```

`goal: pairs` also requires a rank-10 win; `rank10` ignores `pairs_required`. `council_rumours` is a
rate, not a count (row 96): `sparse` = a completed hard request, `normal` = medium 1 and hard 2,
`generous` = every request 1 and hard 2, `off` = no rumours and no Rumour gifts.

Generate and host:

```bash
python Generate.py --player_files_path Players --outputpath out
python MultiServer.py --host 0.0.0.0 out/AP_<seed>.zip
```

The server listens on **38281** by default.

> **Running outside an installed Archipelago:** if you are scripting this rather than using the
> launcher, `Generate.py` and `MultiServer.py` both call `ModuleUpdate.update()` at import time, which
> prompts interactively (and dies on a non-tty) if the full dependency set — including `kivy`, which
> is launcher-only — is not installed. Patch it out:
>
> ```python
> import sys, runpy, ModuleUpdate
> ModuleUpdate.update = lambda *a, **k: None
> sys.argv = ["Generate.py", "--player_files_path", "Players", "--outputpath", "out"]
> runpy.run_path("Generate.py", run_name="__main__")
> ```

---

## 5. Point the client at the room

`BepInEx/config/ambrose.combolands.archipelago.cfg`:

```ini
[connection]
server = 127.0.0.1:38281
slot = YourName
password =
```

- `slot` **empty disables AP entirely** — the game is then byte-for-byte vanilla, with no patches doing
  anything. That is the safe default.
- `server` accepts `host`, `host:port`, or `ws://host:port`. `wss://` works; TLS 1.2 is force-enabled
  for Unity's Mono.
- Changes take effect on the next launch. There is no hot reload.
- `[display] MarkProgressionChecks = true` (off by default) is an opt-in spoiler: on connect the client
  silently scouts your unchecked locations and marks those holding anyone's progression item as
  "important" in the Checks tab. No hint is created.
- `[diagnostics]` keys (shop, milestone, gold) are for development and default to `None`. The
  milestone key skips the milestone screen, so it never opens council requests.

Starting a **second campaign** on this machine? Read [§11](#11-starting-a-new-seed) first: a slot name
is a campaign, not a seed, and both the sidecar and the game profile persist under it.

---

## 6. Launch and verify

Start the game. Then read `BepInEx/LogOutput.log`. A healthy first launch looks like this:

```
[Info   :Combolands Archipelago] AP state: 0 item(s), 0 check(s) from ...\ap_state.json
[Info   :Combolands Archipelago] patched: gate: buildings
[Info   :Combolands Archipelago] patched: gate: heirlooms
...                                   (21 patch groups in total)
[Info   :Combolands Archipelago] patched: achievements: Achieve neutered
[Info   :Combolands Archipelago] connected to 127.0.0.1:38281 as 'Ambrose' (team 0, slot 1).
[Info   :Combolands Archipelago] goal: pairs, 10 required pair(s), 10 Rank Up(s).
```

Press **F8** for the client window; it shows server, slot, status, goal, item/check counts, resolved
content, and the sidecar path. **F9** reconnects.

### The five-minute smoke test

1. **F8** collapses or expands the AP window (it no longer hides). Status should say
   `Connected as <slot>`; the Checks and Items tabs list what remains, grouped.
2. Start a run. On the guild screen **exactly three guilds should be selectable** (the ones your seed
   sent), not the vanilla seven.
3. Pick two and continue. **The draft must offer buildings.** If the hand is empty, the seed cannot
   open — see [Troubleshooting](#troubleshooting).

### What "working" looked like on the first live run

Verified 2026-11-28 on Unity 6000.0.66f2, BepInEx 5.4.23.3, Proton Experimental + Steam Linux Runtime 4:

| Check | Result |
|---|---|
| BepInEx loads under Proton | ✅ with the `winhttp` override |
| All 21 Harmony patch groups apply | ✅ |
| Connects and authenticates | ✅ |
| `slot_data` received | ✅ seeded guilds `Commercial, Frontier, Marine` written to `ap_state.json` |
| Unlock gating visible in the guild picker | ✅ exactly 3 selectable, 4 locked |
| Draft pool non-empty with **zero** items | ✅ 33 baseline building tags, three real cards offered |
| Run-start hook fires | ✅ `run started at rank 0` |
| Vanilla profile untouched | ✅ `Unlocks.save` byte-identical (sha256) before and after |

**Since then** (by 2026-12-19) real seeds and test runs have covered wins, pairs, ranks, council requests and
rewards, shop caches, the bank, rumours and hints. Each decision row in [`DESIGN.md`](../DESIGN.md) §13 says
whether it has been seen in game.

**Install round trip verified.** Strip → reinstall → play was exercised once in each direction. After
stripping, the game folder contains exactly `Combolands_Data`, `Combolands.exe`, `D3D12`,
`MonoBleedingEdge`, `UnityCrashHandler64.exe`, `UnityPlayer.dll` and nothing else, and `Unlocks.save`
still hashes `7c525dc5…`.

---

## 7. Known issues from the first live run

Harmless unless stated otherwise.

| Symptom | Meaning |
|---|---|
| `connection rejected (400 Bad Request)` followed by `connection open` | The first handshake attempt fails, the client retries successfully and carries on with the room state. Cosmetic. |
| `Notice: your client does not support compressed websocket connections` (server side) | `Archipelago.MultiClient.Net` 6.7.1 does not negotiate `permessage-deflate`. Harmless today; the server warns it may matter later. |
| `no live instance of BuildingPool found yet` | Expected at the main menu. A pool only exists during a run. |
| `BuildingPool.RefreshPool threw: Object reference not set to an instance of an object` | Seen at run start, before a pool exists. The refresh is skipped and the pool builds normally at the next draft, so grants still apply. |
| `GuildUnlockConfig for 'Arcane'/'Rogues' has no readable MaxLevel` | Expected: those two guilds have **zero** upgrade levels — they unlock wholesale. |
| `track: <Guild> has N level(s) and M heirloom(s)` / `placement: ...` | Diagnostics for tightening the Temple and collection rules. Harmless. |
| `peak gold held last run: N` | Diagnostics for tuning the gold-hoard checks. Harmless. |

---

## 8. Uninstalling / restoring vanilla

BepInEx is purely additive; nothing in the game install is modified.

1. Delete `winhttp.dll`, `doorstop_config.ini`, `.doorstop_version`, `changelog.txt` and the `BepInEx/`
   folder. `changelog.txt` is BepInEx's, not the game's — the vanilla install has no such file.
2. Delete `ap_state.json` (and any `ap_state.<slot>.json`) from
   `%USERPROFILE%\AppData\LocalLow\Crux Games\Combolands\` (or the Proton equivalent) to forget the
   campaign.
3. Delete the `archipelago/` folder next to it. Each AP slot plays on its own fresh game profile in
   `archipelago/<slot>/` (its own `Unlocks.save` and `GameState.save`); your real profile is never read
   or written while a slot is configured.
4. Your own `Unlocks.save` and `GameState.save` are untouched, so there is nothing to restore. Steam's
   "verify integrity of game files" stays green either way.

> A slot name is a **campaign**, not a seed: the sidecar and the game profile both persist under it.
> Give every seed its own slot name, or follow [§11](#11-starting-a-new-seed).

Proton path for the save folder:

```
~/.steam/steam/steamapps/compatdata/4075620/pfx/drive_c/users/steamuser/AppData/LocalLow/Crux Games/Combolands/
```

---

## 9. Troubleshooting

**Nothing in `BepInEx/LogOutput.log` at all.** Doorstop did not inject. On Linux this is almost always
the missing `WINEDLLOVERRIDES="winhttp=n,b"`. On Windows it is the one-folder-too-deep extraction.

**`wine: could not load ntdll.so ... GLIBC_2.38`.** You invoked Proton directly on a host with older
glibc. Use `scripts/launch-linux.sh`, which goes through Steam Linux Runtime 4.

**Connected, but the guild screen offers all seven guilds.** The patches are inert, which means
`Authoritative` is off: either the slot is empty in the config, or the login did not succeed. Check the
config file first, then F8.

**Draft hand is empty.** The baseline content did not resolve. Look for
`cannot resolve the '<guild>' unlock track` in the log — the client could not reach
`UnlockStateController`, usually because it started before a scene had one. Restarting the game with a
sidecar already containing items makes it authoritative from the first frame.

**Everything is unlocked.** `ap_state.json` is being read from a different slot, or the sidecar was
written by a different campaign. The client moves a mismatched file aside to `ap_state.<slot>.json`
rather than inheriting it; if you see stale unlocks, delete `ap_state.json` and reconnect.

---

## 10. Developing

```bash
# quick invariant check, no Archipelago needed
python tools/validate_world.py

# build + deploy + relaunch; there is no hot reload
dotnet build -c Release -p:BepInExPlugins=".../BepInEx/plugins/Combolands.Archipelago"
```

### Play-testing (Linux)

Look at anything visual in the real game: a build cannot tell you that a badge covers the title.
`tools/playtest.py` runs the game against a throwaway seed on a local server, with your own saves, config and
log backed up first and put back afterwards:

```bash
python3 tools/playtest.py start --send "Progressive Council" --send "Council Vote:3"
python3 tools/playtest.py shot menu          # screenshot; prints its path
python3 tools/playtest.py click 150 771      # in window coordinates
python3 tools/playtest.py key F10            # F5 +100 gold, F6 open the shop, F10 complete the milestone
python3 tools/playtest.py console "/send_location Playtest Win with Civic"
python3 tools/playtest.py do "put Quay 19"   # arrange the run itself: see tools/playtest-helper/Helper.cs
python3 tools/playtest.py restart            # rebuild, redeploy and relaunch on the same seed
python3 tools/playtest.py stop               # ALWAYS finish with this: it restores everything
```

`do` talks to a small test-only plugin that `start` loads and `stop` removes. It places and removes buildings,
ends weeks, gives heirlooms, votes and so on through the game's own functions, and never sends a check itself, so
a challenge can be tried just under and at its target. The log reaches the disk a few seconds late: wait before
deciding that a check did not fire.

`start` refuses to run while the game is open or an earlier test has not been stopped. It needs
`xdotool`, `xwininfo`, `ffmpeg` and an installed Archipelago.

To see debug-level client logging (scene loads, check sends), raise `Logging.LogLevels` in
`BepInEx/config/BepInEx.cfg`.

Screenshots on a headless-ish Linux desktop, if you are scripting a test like I was:

```bash
# find the game window and its geometry
xwininfo -root -tree | grep Combolands
# grab one frame of the game area (1920x1080 at +0+478 in my case)
ffmpeg -f x11grab -video_size 1920x1080 -i :1+0,478 -frames:v 1 -y shot.png
# click in window-relative coordinates
xdotool mousemove <x> <y+window_y> click 1
```

---

## 11. Starting a new seed

A slot name identifies a **campaign**, not a seed. Two things persist under it, and both survive a new
seed unless you deal with them:

| What | Where | Keyed by |
|---|---|---|
| AP sidecar: items, checks, rumours, wins since recharge | `ap_state.json`, beside `Unlocks.save` | slot name **and** room seed (since 2026-12-12) |
| The game profile the slot plays on | `archipelago/<slot>/` | slot name only |

Reusing a slot name for a different seed used to inherit the old campaign's checks silently: on
2026-12-12 a fresh room with the old name loaded 43 items and 26 checks from the previous seed, corrected
the items (the `Trusting the server` warning), and credited 23 phantom checks into the new slot at
connect. The client now records the room seed and parks a mismatched sidecar as
`ap_state.<slot>.<old-seed>.json` before anything is applied — but the game profile is still keyed by
name alone, so **a fresh slot name per seed is the rule**, not a suggestion.

The checklist, in order:

1. **Pick a name you have not used.** `name:` in the yaml and `[connection] slot =` in the client config
   must be the same string, exactly.
2. **Generate with the apworld that matches the client.** Repack it from `worlds/` (§4). A world older
   than the client makes the client skip checks it knows about; a client older than the world makes the
   server reject checks (the log says `not in the server's data package`).
3. **Only if you are deliberately reusing a name**: delete `archipelago/<slot>/` (the game profile —
   wins, stats, the bank's recharge counter) and `ap_state.json`. Leaving either is how a new seed
   starts half-finished. Parked copies (`ap_state.<slot>*.json`, `ap_state.<slot>*` folders) are safe to
   keep and are never read.
4. **Every player does 1–3 on their own machine.** The sidecar and the profile live client-side; the
   server holds only the checks it was told about.
5. **Restart the game.** Server, slot and password are read at launch; there is no hot reload.
6. **Check the first connect** in `BepInEx/LogOutput.log`, in this order:
   - `AP profile is new: tutorial marked as done, runs started set to 5.` — the game profile is fresh.
   - `AP state: 0 item(s), 0 check(s)` — the sidecar is fresh (before the server's items arrive).
   - `connected to <host> as '<slot>'` and no `Trusting the server` line.
   If you see an item mismatch, the sidecar came from another seed: stop and redo 1–3 rather than
   sending checks you did not earn.
7. **Re-hosting the same seed is safe.** The sidecar is bound to the room's seed value, so a room that
   is closed and re-created from the same generated seed keeps its progress.
