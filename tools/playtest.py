#!/usr/bin/env python3
"""Run the real game against a throwaway seed on a local server (Linux, X11, Proton).

``start`` backs up the saves, the client config and the log; ``stop`` puts them back and checks them.
See docs/RUNNING.md, section 10.
"""

from __future__ import annotations

import argparse
import filecmp
import os
import re
import shutil
import subprocess
import sys
import time
from pathlib import Path

REPO = Path(__file__).resolve().parent.parent
CLIENT = REPO / "client" / "Combolands.Archipelago"
STEAMAPPS = Path(os.environ.get("STEAMAPPS", Path.home() / ".local/share/Steam/steamapps"))
GAME = STEAMAPPS / "common" / "Combolands"
BEPINEX = GAME / "BepInEx"
PLUGIN = BEPINEX / "plugins" / "Combolands.Archipelago"
CONFIG = BEPINEX / "config" / "ambrose.combolands.archipelago.cfg"
LOG = BEPINEX / "LogOutput.log"
HELPER = BEPINEX / "plugins" / "Combolands.PlaytestHelper"
HELPER_COMMANDS = BEPINEX / "playtest-commands.txt"
HELPER_RESULTS = BEPINEX / "playtest-results.txt"
SAVES = STEAMAPPS / "compatdata/4075620/pfx/drive_c/users/steamuser/AppData/LocalLow/Crux Games/Combolands"
ARCHIPELAGO = Path(os.environ.get("ARCHIPELAGO", Path.home() / "Applications/Archipelago"))

WORK = Path(os.environ.get("PLAYTEST_DIR", Path.home() / ".cache/combolands-playtest"))
BACKUP = WORK / "backup"
COMPLETE = BACKUP / "complete"
"""Written last, so a half-made backup is never restored over real saves."""
CONSOLE = WORK / "console"
SERVER_LOG = WORK / "server.log"
SLOT = "Playtest"
PORT = 38299
GAME_PROCESS = r"Combolands\.exe"
SERVER_PROCESS = f"ArchipelagoServer --port {PORT}"
KEYS = {"DebugAddGoldKey": "F5", "DebugOpenShopKey": "F6", "DebugCompleteMilestoneKey": "F10"}
"""Not F7 (the game's feedback form), F8 or F9 (the client's window)."""


def running(pattern: str) -> bool:
    return subprocess.run(["pgrep", "-f", pattern], stdout=subprocess.DEVNULL).returncode == 0


def kill(pattern: str) -> None:
    subprocess.run(["pkill", "-f", pattern])
    for _ in range(50):
        if not running(pattern):
            return
        time.sleep(0.5)
    sys.exit(f"still running: {pattern}")


def same(a: Path, b: Path) -> bool:
    """Both folders hold the same files with the same bytes."""
    files = [sorted(p.relative_to(root) for p in root.rglob("*") if p.is_file()) for root in (a, b)]
    return files[0] == files[1] and all(filecmp.cmp(a / f, b / f, shallow=False) for f in files[0])


def backup() -> None:
    if BACKUP.exists():
        sys.exit(f"an earlier test was not stopped: run 'stop' first ({BACKUP})")
    BACKUP.mkdir(parents=True)
    shutil.copytree(SAVES, BACKUP / "saves", copy_function=shutil.copy2)
    shutil.copytree(CONFIG.parent, BACKUP / "config", copy_function=shutil.copy2)
    if LOG.exists():
        shutil.copy2(LOG, BACKUP / LOG.name)
    if not (same(SAVES, BACKUP / "saves") and same(CONFIG.parent, BACKUP / "config")):
        sys.exit(f"the backup does not match the originals; nothing was changed. Look at {BACKUP}")
    COMPLETE.touch()


def restore() -> None:
    if not COMPLETE.exists():
        sys.exit("no complete backup to restore; nothing was changed")
    for source, target in ((BACKUP / "saves", SAVES), (BACKUP / "config", CONFIG.parent)):
        subprocess.run(["rsync", "-a", "--checksum", "--delete", f"{source}/", f"{target}/"], check=True)
        if not same(source, target):
            sys.exit(f"{target} does not match its backup; the backup is kept in {BACKUP}")
    if (BACKUP / LOG.name).exists():
        shutil.copy2(BACKUP / LOG.name, LOG)
    shutil.rmtree(BACKUP)
    print("saves, config and log restored")


def dotnet_build(project: Path, *extra: str) -> None:
    env = {**os.environ, "COMBOLANDS_MANAGED": str(GAME / "Combolands_Data/Managed")}
    dotnet = shutil.which("dotnet") or str(Path.home() / ".dotnet/dotnet")
    done = subprocess.run([dotnet, "build", "-c", "Release", *extra], cwd=project, env=env, capture_output=True, text=True)
    if done.returncode:
        sys.exit(done.stdout[-3000:])


def remove_helper() -> None:
    shutil.rmtree(HELPER, ignore_errors=True)
    HELPER_COMMANDS.unlink(missing_ok=True)
    HELPER_RESULTS.unlink(missing_ok=True)


def build() -> None:
    dotnet_build(CLIENT, f"-p:BepInExPlugins={PLUGIN}")
    project = REPO / "tools" / "playtest-helper"
    dotnet_build(project)
    remove_helper()
    HELPER.mkdir(parents=True)
    shutil.copy2(project / "bin/Release/Combolands.PlaytestHelper.dll", HELPER)
    print("client built and installed (it stays installed after 'stop'); test helper loaded until 'stop'")


def arrange(line: str) -> None:
    """Have the helper plugin change the run, and print its answer."""
    before = HELPER_RESULTS.read_text() if HELPER_RESULTS.exists() else ""
    draft = HELPER_COMMANDS.with_suffix(".part")
    draft.write_text(line + "\n")
    draft.rename(HELPER_COMMANDS)
    for _ in range(900):  # a crowded map can take the game a minute or two
        time.sleep(0.2)
        after = HELPER_RESULTS.read_text() if HELPER_RESULTS.exists() else ""
        if len(after) > len(before):
            print(after[len(before):].rstrip())
            return
    sys.exit("the helper did not answer: is a run in progress?")


def generate(seed: int | None, options: list[str]) -> Path:
    """A solo seed with this checkout's world, from a private copy of Archipelago."""
    app = WORK / "archipelago"
    if not app.exists():
        shutil.copytree(ARCHIPELAGO, app, symlinks=True)
    worlds = app / "custom_worlds"
    shutil.rmtree(worlds, ignore_errors=True)
    worlds.mkdir()
    world = worlds / "combolands.apworld"
    subprocess.run(["zip", "-qr", world, "combolands", "-x", "*__pycache__*"], cwd=REPO / "worlds", check=True)

    for name in ("players", "out"):
        shutil.rmtree(WORK / name, ignore_errors=True)
        (WORK / name).mkdir()
    lines = [f"name: {SLOT}", "game: Combolands", "Combolands:", "  goal: pairs"]
    lines += ["  " + option.replace("=", ": ", 1) for option in options]
    (WORK / "players" / "playtest.yaml").write_text("\n".join(lines) + "\n")
    command = [app / "ArchipelagoGenerate", "--player_files_path", WORK / "players", "--outputpath", WORK / "out"]
    if seed is not None:
        command += ["--seed", str(seed)]
    done = subprocess.run(
        command, cwd=app, env={**os.environ, "HOME": str(WORK)}, stdin=subprocess.DEVNULL, capture_output=True, text=True
    )
    seeds = list((WORK / "out").glob("*.zip"))
    if not seeds:
        sys.exit((done.stdout + done.stderr)[-3000:])
    return seeds[0]


def serve(seed: Path) -> None:
    CONSOLE.unlink(missing_ok=True)
    os.mkfifo(CONSOLE)
    with SERVER_LOG.open("w") as log:
        # Opened for reading and writing, so the console never reaches end of file.
        console = os.open(CONSOLE, os.O_RDWR)
        subprocess.Popen(
            [WORK / "archipelago/ArchipelagoServer", "--port", str(PORT), "--host", "127.0.0.1", seed],
            cwd=WORK / "archipelago", env={**os.environ, "HOME": str(WORK)},
            stdin=console, stdout=log, stderr=log, start_new_session=True,
        )
        os.close(console)
    for _ in range(60):
        if "server listening" in SERVER_LOG.read_text():
            return
        time.sleep(0.5)
    sys.exit(SERVER_LOG.read_text()[-2000:])


def console(line: str) -> None:
    if not running(SERVER_PROCESS):
        sys.exit("the test server is not running")
    with CONSOLE.open("w") as pipe:
        pipe.write(line + "\n")
    time.sleep(0.4)


def configure() -> None:
    values = {"server": f"127.0.0.1:{PORT}", "slot": SLOT, "password": "", **KEYS}
    text = CONFIG.read_text()
    for key, value in values.items():
        text, found = re.subn(rf"^{key} = ?.*$", f"{key} = {value}", text, flags=re.M)
        if found != 1:
            sys.exit(f"{CONFIG}: expected one '{key}' line, found {found}")
    CONFIG.write_text(text)


def launch() -> None:
    LOG.unlink(missing_ok=True)
    with (WORK / "game.log").open("w") as log:
        subprocess.Popen([CLIENT / "scripts/launch-linux.sh"], stdout=log, stderr=log, start_new_session=True)
    for _ in range(120):
        time.sleep(1)
        if LOG.exists() and f"as '{SLOT}'" in LOG.read_text(errors="ignore"):
            time.sleep(6)  # the menu is still appearing
            print("the game is up and connected")
            return
    sys.exit(f"the game did not connect; see {LOG} and {WORK / 'game.log'}")


def window() -> tuple[str, int, int, int, int]:
    tree = subprocess.run(["xwininfo", "-root", "-tree"], capture_output=True, text=True).stdout
    found = re.search(r'(0x[0-9a-f]+) "Combolands"', tree)
    if not found:
        sys.exit("no game window")
    info = subprocess.run(["xwininfo", "-id", found[1]], capture_output=True, text=True).stdout

    def number(label: str) -> int:
        return int(re.search(rf"{label}:\s+(-?\d+)", info)[1])

    return found[1], number("Absolute upper-left X"), number("Absolute upper-left Y"), number("Width"), number("Height")


def xdotool(*args: object) -> None:
    subprocess.run(["xdotool", *map(str, args)], check=True)


def click(x: int, y: int, button: int = 1) -> None:
    identity, left, top, _, _ = window()
    xdotool("windowactivate", identity)
    place = subprocess.run(["xdotool", "getmouselocation", "--shell"], capture_output=True, text=True).stdout
    start_x, start_y = (int(re.search(rf"^{axis}=(\d+)", place, re.M)[1]) for axis in "XY")
    # Glide: a jump can close a menu that only stays open under the pointer.
    for step in range(1, 9):
        xdotool("mousemove", start_x + (left + x - start_x) * step // 8, start_y + (top + y - start_y) * step // 8)
        time.sleep(0.03)
    time.sleep(0.2)
    xdotool("mousedown", button)
    time.sleep(0.08)
    xdotool("mouseup", button)


def key(name: str) -> None:
    if name.upper() == "F7":
        sys.exit("F7 opens the game's feedback form")
    xdotool("windowactivate", window()[0])
    time.sleep(0.2)
    xdotool("keydown", name)
    time.sleep(0.08)
    xdotool("keyup", name)


def shot(name: str) -> None:
    _, left, top, width, height = window()
    path = WORK / "shots" / f"{name}.png"
    path.parent.mkdir(parents=True, exist_ok=True)
    grab = ["-f", "x11grab", "-video_size", f"{width}x{height}", "-i", f"{os.environ['DISPLAY']}+{left},{top}"]
    subprocess.run(["ffmpeg", "-loglevel", "error", *grab, "-frames:v", "1", "-y", path], check=True)
    print(path)


def start(args: argparse.Namespace) -> None:
    if running(GAME_PROCESS):
        sys.exit("the game is running; close it first")
    if BACKUP.exists():
        sys.exit("an earlier test was not stopped: run 'stop' first")
    kill(SERVER_PROCESS)
    WORK.mkdir(parents=True, exist_ok=True)
    serve(generate(args.seed, args.option))
    for wanted in args.send:
        item, _, count = wanted.partition(":")
        console(f"/send_multiple {count or 1} {SLOT} {item}")
    backup()
    build()
    configure()
    launch()


def restart(_: argparse.Namespace) -> None:
    if not COMPLETE.exists():
        sys.exit("no test to restart: run 'start'")
    kill(GAME_PROCESS)
    build()
    launch()


def stop(_: argparse.Namespace) -> None:
    kill(GAME_PROCESS)
    kill(SERVER_PROCESS)
    remove_helper()
    if LOG.exists() and COMPLETE.exists():
        shutil.copy2(LOG, WORK / "last-playtest.log")
    restore()


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    begin = commands.add_parser("start", help="back up, generate, serve, launch")
    begin.add_argument("--seed", type=int)
    begin.add_argument("--option", action="append", default=[], metavar="NAME=VALUE", help="a yaml option")
    begin.add_argument("--send", action="append", default=[], metavar="ITEM[:COUNT]", help="an item to start with")
    begin.set_defaults(run=start)
    commands.add_parser("restart", help="rebuild and relaunch on the same seed").set_defaults(run=restart)
    commands.add_parser("stop", help="close everything and restore the saves").set_defaults(run=stop)
    point = commands.add_parser("click", help="click at window coordinates")
    point.add_argument("x", type=int)
    point.add_argument("y", type=int)
    point.add_argument("--right", action="store_true", help="right click: puts a held building back")
    point.set_defaults(run=lambda a: click(a.x, a.y, 3 if a.right else 1))
    press = commands.add_parser("key", help="press a key")
    press.add_argument("name")
    press.set_defaults(run=lambda a: key(a.name))
    picture = commands.add_parser("shot", help="take a screenshot")
    picture.add_argument("name")
    picture.set_defaults(run=lambda a: shot(a.name))
    line = commands.add_parser("console", help="type into the server console")
    line.add_argument("line")
    line.set_defaults(run=lambda a: console(a.line))
    change = commands.add_parser("do", help="have the test helper change the run (see tools/playtest-helper/Helper.cs)")
    change.add_argument("line")
    change.set_defaults(run=lambda a: arrange(a.line))
    args = parser.parse_args()
    args.run(args)


if __name__ == "__main__":
    main()
