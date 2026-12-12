"""Access rules and the completion condition.

Rule specs live in ``data.py``; this module only turns them into predicates.  Guild
requirements are relaxed by the seed's three free guilds: those have no ``Guild.<G>``
item, so a pair or faction check on them is satisfied without one (DESIGN.md 5).
"""

from __future__ import annotations

from collections.abc import Callable
from typing import TYPE_CHECKING

from BaseClasses import CollectionState

from . import data
from .Regions import RUN_REGION

if TYPE_CHECKING:
    from . import CombolandsWorld

AccessRule = Callable[[CollectionState], bool]


def has_rank_items(state: CollectionState, player: int, count: int) -> bool:
    return state.has(data.RANK_UP_ITEM, player, count)


_PAIRS_SHOWN = tuple(data.display_location(pair) for pair in data.PAIR_LOCATIONS)
_RANK_10_SHOWN = data.display_location(data.RANK_10_LOCATION)


def _all_pairs_reached(state: CollectionState, player: int) -> bool:
    return all(state.can_reach(pair, "Location", player) for pair in _PAIRS_SHOWN)


def make_rule(
    spec: data.RuleSpec,
    player: int,
    seeded_guilds: tuple[str, ...],
    pool: frozenset[str],
    council: dict[str, int] | None = None,
) -> AccessRule:
    """``council`` maps ``Mechanic.Council`` / ``Councillor.<X>`` to copies of the Progressive
    Council needed in this seed (``data.council_copies``); those names are never pool items."""
    seeded = frozenset(seeded_guilds)
    council = council or {}

    def split(names: tuple[str, ...]) -> tuple[tuple[str, ...], int]:
        # Items are created under their readable names (row 88).
        plain = tuple(data.display_item(name) for name in names if name not in council and name in pool)
        copies = max((council[name] for name in names if name in council), default=0)
        return plain, copies

    match spec.kind:
        case data.RULE_ALWAYS:
            return lambda state: True
        case data.RULE_GUILDS:
            required = tuple(
                data.display_item(data.guild_item_name(guild)) for guild in spec.guilds if guild not in seeded
            )
            return lambda state: all(state.has(name, player) for name in required)
        case data.RULE_ITEMS:
            # An item this seed never sends is free from the start (slot_data.free_mechanics),
            # so it is not a requirement here either.
            items, copies = split(spec.items)
            copies = max(copies, spec.council_copies)
            return lambda state: all(state.has(name, player) for name in items) and (
                copies == 0 or state.has(data.COUNCIL_ITEM, player, copies)
            )
        case data.RULE_RANK_ITEMS:
            return lambda state: has_rank_items(state, player, spec.rank_items)
        case data.RULE_REQUIRES:
            guilds = tuple(
                data.display_item(data.guild_item_name(guild)) for guild in spec.guilds if guild not in seeded
            )
            items, copies = split(spec.items)
            needed = guilds + items
            steps = tuple(
                (data.display_item(data.guild_item_name(guild)), data.copies_for_step(guild, step, guild in seeded))
                for guild, step in spec.steps
            )
            return lambda state: (
                all(state.has(name, player) for name in needed)
                and all(state.has(name, player, count) for name, count in steps)
                and (copies == 0 or state.has(data.COUNCIL_ITEM, player, copies))
            )
        case data.RULE_ANY:
            options = tuple(make_rule(option, player, seeded_guilds, pool, council) for option in spec.alternatives)
            return lambda state: any(option(state) for option in options)
        case data.RULE_ALL_PAIRS:
            return lambda state: _all_pairs_reached(state, player)
        case data.RULE_ALL_PAIRS_RANK10:
            return lambda state: (
                _all_pairs_reached(state, player)
                and state.can_reach(_RANK_10_SHOWN, "Location", player)
            )
    raise ValueError(f"unknown rule kind {spec.kind!r}")


def set_rules(world: CombolandsWorld) -> None:
    specs = data.build_location_rules(bool(world.building_tier_seed))
    run = world.multiworld.get_region(RUN_REGION, world.player)
    by_shown = {data.display_location(name): name for name in specs}
    assert set(by_shown) == {location.name for location in run.locations}, "every location must get exactly one rule"
    pool = frozenset(world.pool_names)
    council = data.council_copies(world.council_order)
    for location in run.locations:
        world.set_rule(location, make_rule(specs[by_shown[location.name]], world.player, world.seeded_guilds, pool, council))


def set_completion_condition(world: CombolandsWorld) -> None:
    """Both goals are compound: ``Rank.10`` is always required (DESIGN.md 4, 11.7)."""
    player = world.player
    required_pairs = tuple(data.display_location(pair) for pair in world.required_pairs)

    def completion(state: CollectionState) -> bool:
        if not state.can_reach(_RANK_10_SHOWN, "Location", player):
            return False
        return all(state.can_reach(pair, "Location", player) for pair in required_pairs)

    world.multiworld.completion_condition[player] = completion
