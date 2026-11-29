"""Region layout.

One ``Menu`` region containing one ``Run`` region: Archipelago cannot model a
30-minute skill run, so the world is flat (DESIGN.md 11.8).
"""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Region

if TYPE_CHECKING:
    from . import CombolandsWorld

MENU_REGION = "Menu"
RUN_REGION = "Run"


def create_regions(world: CombolandsWorld) -> None:
    menu = Region(MENU_REGION, world.player, world.multiworld)
    run = Region(RUN_REGION, world.player, world.multiworld)
    menu.connect(run)
    world.multiworld.regions += [menu, run]
