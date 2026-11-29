"""The 83 Combolands items.

Nine fungible ``Rank Up`` items, the six guild unlocks that are not seeded, and the
68 unlocks allocated by the ``item_bias`` preset (DESIGN.md 7).
"""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Item, ItemClassification

from . import data

if TYPE_CHECKING:
    from . import CombolandsWorld

ITEM_NAME_TO_ID: dict[str, int] = data.build_item_registry()
assert len(set(ITEM_NAME_TO_ID.values())) == len(ITEM_NAME_TO_ID), "duplicate item id"

_PROGRESSION_ITEMS = frozenset(
    (
        data.RANK_UP_ITEM,
        *data.GUILD_ITEM_NAMES,
        *data.LOGIC_REQUIRED_MECHANICS,
    )
)
"""Items the goal needs.  Content unlocks are filler by design: nothing in the goal
depends on them, which is what makes the shop caches safe to exclude (DESIGN.md 8)."""


class CombolandsItem(Item):
    game = data.GAME_NAME


def item_classification(name: str) -> ItemClassification:
    return (
        ItemClassification.progression if name in _PROGRESSION_ITEMS else ItemClassification.filler
    )


def create_item(world: CombolandsWorld, name: str) -> CombolandsItem:
    return CombolandsItem(name, item_classification(name), ITEM_NAME_TO_ID[name], world.player)


def create_all_items(world: CombolandsWorld) -> None:
    bias = world.options.item_bias.current_key
    item_names = data.item_pool(bias, world.seeded_guilds)
    # The item budget is arithmetic, not taste: every location must hold exactly one item.
    assert len(item_names) == len(data.LOCATION_ORDER), (
        f"item pool has {len(item_names)} items for {len(data.LOCATION_ORDER)} locations"
    )
    assert all(name in ITEM_NAME_TO_ID for name in item_names), "unregistered item name in pool"
    world.multiworld.itempool.extend(create_item(world, name) for name in item_names)


def filler_item_name(world: CombolandsWorld) -> str:
    """A repeatable content unlock, used if core removes an item from the pool."""
    return world.random.choice(data.BUILDING_BUNDLES)
