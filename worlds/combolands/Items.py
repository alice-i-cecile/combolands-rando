"""The Combolands items.

Twelve ``Progressive Difficulty`` (ten needed), the guild unlocks that are not seeded, the fixed
mechanic/slot/shop/pack items, and every content unlock (DESIGN.md 13).
"""

from __future__ import annotations

from typing import TYPE_CHECKING

from BaseClasses import Item, ItemClassification

from . import data

if TYPE_CHECKING:
    from . import CombolandsWorld

# Archipelago and the other players see readable names (row 88); logic keeps the internal ones.
INTERNAL_ITEM: dict[str, str] = {data.display_item(name): name for name in data.build_item_registry()}
ITEM_NAME_TO_ID: dict[str, int] = {data.display_item(name): code for name, code in data.build_item_registry().items()}
assert len(set(ITEM_NAME_TO_ID.values())) == len(ITEM_NAME_TO_ID), "duplicate item id"

_PROGRESSION_ITEMS = frozenset(
    (
        data.RANK_UP_ITEM,
        data.COUNCIL_ITEM,
        data.PAINTS_ITEM,
        *data.GUILD_ITEM_NAMES,
        *data.LOGIC_REQUIRED_MECHANICS,
        # Every mechanic unlock is progression, even when no access rule names it (row 150); only
        # extra copies of progressive mechanics are overridden to filler in create_all_items.
        *data.MECHANIC_ITEMS,
        # Anything any access rule can depend on, or the fill would not count it.
        *(item for spec in data.build_location_rules().values() for item in data.rule_items(spec)),
    )
)
"""Items the goal needs and every mechanic unlock. Content unlocks are filler by design: nothing in
the goal depends on them, which is what makes the shop caches safe to exclude (DESIGN.md 8).
Mechanic unlocks are never filler: a lone Mechanic.* item must not land on an excluded check
(row 150)."""


class CombolandsItem(Item):
    game = data.GAME_NAME


def item_classification(name: str) -> ItemClassification:
    return (
        ItemClassification.progression if name in _PROGRESSION_ITEMS else ItemClassification.filler
    )


def create_item(world: CombolandsWorld, name: str) -> CombolandsItem:
    """``name`` may be internal or readable (Archipelago passes readable names, e.g. start_inventory)."""
    internal = INTERNAL_ITEM.get(name, name)
    shown = data.display_item(internal)
    return CombolandsItem(shown, item_classification(internal), ITEM_NAME_TO_ID[shown], world.player)


def create_all_items(world: CombolandsWorld) -> None:
    item_names = world.pool_names
    # The item budget is arithmetic, not taste: every location must hold exactly one item.
    assert len(item_names) == len(data.LOCATION_ORDER), (
        f"item pool has {len(item_names)} items for {len(data.LOCATION_ORDER)} locations"
    )
    assert all(data.display_item(name) in ITEM_NAME_TO_ID for name in item_names), "unregistered item name in pool"
    bundles = frozenset(data.PROGRESSIVE_MECHANICS.values()) | {data.BLUEPRINTS_ITEM}
    seen: set[str] = set()
    council_copies = 0
    paint_copies = 0
    rewind_copies = 0
    for name in item_names:
        item = create_item(world, name)
        # Only the copy that unlocks the mechanic matters to logic; later ones are filler bundles or blueprint packs.
        if name in bundles and name in seen:
            item.classification = ItemClassification.filler
        # The first COUNCIL_COPIES copies unlock the Council chain; later copies are banked Council Votes.
        if name == data.COUNCIL_ITEM:
            council_copies += 1
            if council_copies > data.COUNCIL_COPIES:
                item.classification = ItemClassification.filler
        # The first PAINT_UNLOCK_COPIES copies unlock Basic then Advanced Paints; later copies bank Free Paint.
        if name == data.PAINTS_ITEM:
            paint_copies += 1
            if paint_copies > data.PAINT_UNLOCK_COPIES:
                item.classification = ItemClassification.filler
        # The first REWIND_UNLOCK_COPIES copies are starting weeks, worth a rumour; later copies bank Extra Weeks.
        if name == data.REWIND_ITEM:
            rewind_copies += 1
            item.starting_week = rewind_copies <= data.REWIND_UNLOCK_COPIES
        seen.add(name)
        world.multiworld.itempool.append(item)


def filler_item_name(world: CombolandsWorld) -> str:
    """Used if core (or another world's plando) needs filler from this world."""
    return data.display_item(data.FILLER_ITEM)
