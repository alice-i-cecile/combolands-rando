"""The Combolands check locations, all inside the ``Run`` region."""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Location, LocationProgressType
from worlds.generic.Rules import add_item_rule

from . import data
from .Regions import RUN_REGION

if TYPE_CHECKING:
    from . import CombolandsWorld

# Readable names for Archipelago and the other players (row 88); logic keeps the internal ones.
LOCATION_NAME_TO_ID: dict[str, int] = {
    data.display_location(name): code for name, code in data.build_location_registry().items()
}
INTERNAL_LOCATION: dict[str, str] = {data.display_location(name): name for name in data.LOCATION_ORDER}
assert len(LOCATION_NAME_TO_ID) == len(data.build_location_registry()), "two locations share a readable name"
assert set(data.LOCATION_ORDER) <= set(data.build_location_registry()), "location registry is incomplete"
assert len(set(LOCATION_NAME_TO_ID.values())) == len(LOCATION_NAME_TO_ID), "duplicate location id"

_EXCLUDED_LOCATIONS = frozenset(
    data.GOLD_EXCLUDED_LOCATIONS
    + data.HOLD_EXCLUDED_LOCATIONS
    + data.SCORE_EXCLUDED_LOCATIONS
    + data.HARD_EXCLUDED_LOCATIONS
)
"""Challenges and the top rungs of each family: the fill never places anything goal-critical there."""


class CombolandsLocation(Location):
    game = data.GAME_NAME


def create_all_locations(world: CombolandsWorld) -> None:
    run = world.multiworld.get_region(RUN_REGION, world.player)
    run.add_locations(
        {data.display_location(name): LOCATION_NAME_TO_ID[data.display_location(name)] for name in data.LOCATION_ORDER},
        CombolandsLocation,
    )
    # Councillors count as the Council for pacing (rows 139 and 170).
    council = frozenset(data.display_item(name) for name in (data.COUNCIL_ITEM, *data.COUNCILLOR_ITEMS))
    rank_up = data.display_item(data.RANK_UP_ITEM)
    for location in run.locations:
        internal = INTERNAL_LOCATION[location.name]
        if internal in _EXCLUDED_LOCATIONS:
            location.progress_type = LocationProgressType.EXCLUDED
        # Pacing (row 136): logic knows what is possible, not how long it takes.
        if internal in data.SLOW_LOCATIONS:
            add_item_rule(location, lambda item: item.name not in council and item.name != rank_up)
        elif internal in data.NOT_EARLY_LOCATIONS:
            add_item_rule(location, lambda item: item.name not in council)
