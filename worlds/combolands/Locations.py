"""The Combolands check locations, all inside the ``Run`` region."""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Location, LocationProgressType
from worlds.generic.Rules import add_item_rule

from . import data
from .Regions import RUN_REGION

if TYPE_CHECKING:
    from . import CombolandsWorld

LOCATION_NAME_TO_ID: dict[str, int] = data.build_location_registry()
assert len(LOCATION_NAME_TO_ID) == len(data.LOCATION_ORDER), "location registry is incomplete"
assert len(set(LOCATION_NAME_TO_ID.values())) == len(LOCATION_NAME_TO_ID), "duplicate location id"

_EXCLUDED_LOCATIONS = frozenset(
    data.CACHE_LOCATIONS
    + data.GOLD_EXCLUDED_LOCATIONS
    + data.HOLD_EXCLUDED_LOCATIONS
    + data.SCORE_EXCLUDED_LOCATIONS
)
"""Shop caches are genuinely missable, so they must never hold a progression item.

Marking them EXCLUDED keeps the fill algorithm from placing anything goal-critical
there (DESIGN.md 8).
"""


class CombolandsLocation(Location):
    game = data.GAME_NAME


def create_all_locations(world: CombolandsWorld) -> None:
    run = world.multiworld.get_region(RUN_REGION, world.player)
    run.add_locations(
        {name: LOCATION_NAME_TO_ID[name] for name in data.LOCATION_ORDER},
        CombolandsLocation,
    )
    for location in run.locations:
        if location.name in _EXCLUDED_LOCATIONS:
            location.progress_type = LocationProgressType.EXCLUDED
        if location.name in data.LATE_LOCATIONS:
            add_item_rule(location, lambda item: item.name != data.MECHANIC_COUNCIL)
