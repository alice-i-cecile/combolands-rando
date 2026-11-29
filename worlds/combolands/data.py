"""Static tables for the Combolands Archipelago world.

This module deliberately imports nothing from Archipelago: ``tools/validate_world.py``
loads it directly to check the generation invariants without Archipelago installed,
and the rest of the package builds on top of it.

Every identifier here is a string.  The game's content enum values are sparse and
unstable (DESIGN.md 2), so no numeric game id is used as a key, emitted as an item,
or sent in slot data.
"""

from __future__ import annotations

from dataclasses import dataclass
from itertools import combinations
from types import MappingProxyType
from typing import Sequence

GAME_NAME = "Combolands"
GAME_BUILD = "6000.0.66f2"
PROTOCOL_VERSION = 1

# ---------------------------------------------------------------------------
# Guilds
# ---------------------------------------------------------------------------

MAJOR_GUILDS: tuple[str, ...] = (
    "Agricultural",
    "Civic",
    "Commercial",
    "Frontier",
    "Industrial",
    "Marine",
    "Martial",
)
"""The seven draftable guilds, alphabetical.

``PAIR_LOCATIONS`` is built from combinations of this tuple, so pair ids are
canonical by construction (DESIGN.md 11.1: the pair key is always alphabetical).
"""

MINOR_GUILDS: tuple[str, ...] = ("Arcane", "Rogues")
GUILDS: tuple[str, ...] = tuple(sorted(MAJOR_GUILDS + MINOR_GUILDS))
"""All nine guilds that have a ``Faction.<G>`` check and a ``Guild.<G>`` item."""

SEEDED_GUILD_COUNT = 3
"""Guilds unlocked from the start of a seed; they never appear as items (DESIGN.md 5)."""


def guild_item_name(guild: str) -> str:
    return f"Guild.{guild}"


GUILD_ITEM_NAMES: tuple[str, ...] = tuple(guild_item_name(guild) for guild in GUILDS)


def pair_location_name(guild_a: str, guild_b: str) -> str:
    first, second = sorted((guild_a, guild_b))
    return f"Pair.{first}.{second}"


PAIR_LOCATIONS: tuple[str, ...] = tuple(
    pair_location_name(guild_a, guild_b) for guild_a, guild_b in combinations(MAJOR_GUILDS, 2)
)

# ---------------------------------------------------------------------------
# Locations
# ---------------------------------------------------------------------------

MAX_RANK = 10
RANK_UP_ITEM = "Rank Up"
RANK_UP_COUNT = 9
"""Nine rank items reach rank 10; rank 1 is the starting state (DESIGN.md 5)."""

RANK_LOCATIONS: tuple[str, ...] = tuple(f"Rank.{rank}" for rank in range(1, MAX_RANK + 1))
RANK_10_LOCATION = f"Rank.{MAX_RANK}"

MILESTONES: tuple[str, ...] = (
    "Dwelling",
    "Hamlet",
    "Village",
    "SmallTown",
    "LargeTown",
    "SmallCity",
    "BigCity",
    "CapitalCity",
    "Metropolis",
)

MILESTONE_AT_RANK_REQUIREMENT: tuple[int, ...] = tuple(range(2, MAX_RANK + 1))
"""Required rank per milestone, index-aligned with ``MILESTONES``.

Escalating rather than flat so the nine checks spread across the climb instead of
all firing on the first rank-5 win (DESIGN.md 6).
"""

MILESTONE_LOCATIONS: tuple[str, ...] = tuple(f"Milestone.{name}" for name in MILESTONES)
MILESTONE_AT_RANK_LOCATIONS: tuple[str, ...] = tuple(
    f"MilestoneAtRank.{name}" for name in MILESTONES
)

# The twelve CouncilQuestType values, in the game's own order, excluding None.
QUEST_TYPES: tuple[str, ...] = (
    "EarnPointsOfCategory",
    "RerollTimes",
    "RemoveBuildings",
    "DismissBuildings",
    "IncreaseBuildingMult",
    "EarnGold",
    "FinishEarly",
    "BuildBlueprints",
    "UseBuildingSupplies",
    "UseSpells",
    "CreateBuildings",
    "TransformBuildings",
)

SHOP_CACHE_COUNT = 10
CACHE_LOCATIONS: tuple[str, ...] = tuple(
    f"Cache.Shop.{index:02d}" for index in range(1, SHOP_CACHE_COUNT + 1)
)

FACTION_LOCATIONS: tuple[str, ...] = tuple(f"Faction.{guild}" for guild in GUILDS)

ENDLESS_LOCATION = "Endless.Reach"
CLEAR_ALL_PAIRS_LOCATION = "Clear.AllPairs"
CLEAR_ALL_PAIRS_RANK10_LOCATION = "Clear.AllPairsRank10"
SPECIAL_LOCATIONS: tuple[str, ...] = (
    ENDLESS_LOCATION,
    CLEAR_ALL_PAIRS_LOCATION,
    CLEAR_ALL_PAIRS_RANK10_LOCATION,
)

LOCATION_ORDER: tuple[str, ...] = (
    PAIR_LOCATIONS
    + RANK_LOCATIONS
    + MILESTONE_LOCATIONS
    + MILESTONE_AT_RANK_LOCATIONS
    + tuple(f"Quest.{quest}" for quest in QUEST_TYPES)
    + FACTION_LOCATIONS
    + CACHE_LOCATIONS
    + SPECIAL_LOCATIONS
)
"""The 83 locations in canonical order.  Append-only: location ids are positional."""

# ---------------------------------------------------------------------------
# Access rules, as data
# ---------------------------------------------------------------------------

RULE_ALWAYS = "always"
RULE_GUILDS = "guilds"
RULE_ITEMS = "items"
RULE_RANK_ITEMS = "rank_items"
RULE_ALL_PAIRS = "all_pairs"
RULE_ALL_PAIRS_RANK10 = "all_pairs_rank10"

RULE_KINDS: frozenset[str] = frozenset(
    {RULE_ALWAYS, RULE_GUILDS, RULE_ITEMS, RULE_RANK_ITEMS, RULE_ALL_PAIRS, RULE_ALL_PAIRS_RANK10}
)


@dataclass(frozen=True)
class RuleSpec:
    """The access requirement of one location, expressed as data.

    ``Rules.py`` turns these into predicates and adds the seed's free guild unlocks;
    ``tools/validate_world.py`` checks them without importing Archipelago.
    """

    kind: str
    guilds: tuple[str, ...] = ()
    items: tuple[str, ...] = ()
    rank_items: int = 0


MECHANIC_ENDLESS = "Mechanic.Endless"

QUEST_MECHANIC_ITEM: tuple[tuple[str, str], ...] = (
    ("FinishEarly", "Mechanic.ChooseWhenToEndMilestone"),
    ("BuildBlueprints", "Mechanic.Blueprints"),
    ("UseSpells", "Mechanic.Potions"),
)
"""The three quest checks that need a mechanic item, giving mechanics real logic weight."""

LOGIC_REQUIRED_MECHANICS: tuple[str, ...] = (
    "Mechanic.Potions",
    "Mechanic.Blueprints",
    "Mechanic.ChooseWhenToEndMilestone",
    MECHANIC_ENDLESS,
)
"""Mechanics referenced by access rules, so every ``item_bias`` preset must include them."""


def build_location_rules() -> dict[str, RuleSpec]:
    """The rule for each location, in ``LOCATION_ORDER`` (DESIGN.md 11.1)."""
    quest_requirements = dict(QUEST_MECHANIC_ITEM)
    rules: dict[str, RuleSpec] = {}

    for location in PAIR_LOCATIONS:
        _, guild_a, guild_b = location.split(".")
        rules[location] = RuleSpec(RULE_GUILDS, guilds=(guild_a, guild_b))

    for rank in range(1, MAX_RANK + 1):
        rules[f"Rank.{rank}"] = RuleSpec(RULE_RANK_ITEMS, rank_items=rank - 1)

    for name in MILESTONES:
        rules[f"Milestone.{name}"] = RuleSpec(RULE_ALWAYS)

    for name, required_rank in zip(MILESTONES, MILESTONE_AT_RANK_REQUIREMENT):
        rules[f"MilestoneAtRank.{name}"] = RuleSpec(RULE_RANK_ITEMS, rank_items=required_rank - 1)

    for quest in QUEST_TYPES:
        required_item = quest_requirements.get(quest)
        rules[f"Quest.{quest}"] = (
            RuleSpec(RULE_ITEMS, items=(required_item,)) if required_item else RuleSpec(RULE_ALWAYS)
        )

    for guild in GUILDS:
        rules[f"Faction.{guild}"] = RuleSpec(RULE_GUILDS, guilds=(guild,))

    for location in CACHE_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)

    rules[ENDLESS_LOCATION] = RuleSpec(RULE_ITEMS, items=(MECHANIC_ENDLESS,))
    rules[CLEAR_ALL_PAIRS_LOCATION] = RuleSpec(RULE_ALL_PAIRS)
    rules[CLEAR_ALL_PAIRS_RANK10_LOCATION] = RuleSpec(RULE_ALL_PAIRS_RANK10)
    return rules


# ---------------------------------------------------------------------------
# Items
# ---------------------------------------------------------------------------

# Building grants.  Four contiguous bundles per major guild, plus six for Neutral,
# whose unlock track is the deepest in the game (14 levels).  7 * 4 + 6 = 34, which
# is exactly what the ``content`` bias spends (DESIGN.md 7 and 11.3).
BUILDING_BUNDLES: tuple[str, ...] = (
    tuple(f"Buildings.{guild}.T{tier}" for guild in MAJOR_GUILDS for tier in range(1, 5))
    + tuple(f"Buildings.Neutral.T{tier}" for tier in range(1, 7))
)

# Heirloom grants are bundled separately from buildings: two per major guild.
HEIRLOOM_BUNDLES: tuple[str, ...] = tuple(
    f"Heirlooms.{guild}.H{tier}" for guild in MAJOR_GUILDS for tier in (1, 2)
)

COUNCILLOR_ITEMS: tuple[str, ...] = tuple(
    f"Councillor.{name}"
    for name in (
        "Admiral",
        "Antiquarian",
        "Artist",
        "Druid",
        "Farmer",
        "Fool",
        "Inventor",
        "Merchant",
        "Politician",
        "Ranger",
        "Sensei",
        "Spymaster",
        "Tycoon",
        "Wizard",
        "Witch",
    )
)

# The GameMechanicUnlock names.  Ranks is omitted: Archipelago owns the rank gate.
MECHANIC_ITEMS: tuple[str, ...] = tuple(
    f"Mechanic.{name}"
    for name in (
        # The four that access rules depend on come first so that every bias, including
        # the leanest, keeps generation satisfiable.
        "Potions",
        "Blueprints",
        "ChooseWhenToEndMilestone",
        "Endless",
        "Shop",
        "Council",
        "Dismisses",
        "Heirlooms",
        "Consumables",
        "BuildingSupplies",
        "Gold",
        "GoldPerWeekEarly",
        "Skip",
        "RainbowPaint",
        "GhostPaint",
    )
)

SLOT_ITEMS: tuple[str, ...] = ("Slot.Heirloom", "Slot.Consumable")
SHOP_SLOT_ITEMS: tuple[str, ...] = ("ShopSlot.Individual", "ShopSlot.Pack")

# Pack kinds.  Legendary is deliberately absent: its roll weight is 0 in vanilla, so the
# grant would be dead on arrival (SCOUTING.md 2).
PACK_KINDS: tuple[str, ...] = (
    "PackKind.Common",
    "PackKind.Uncommon",
    "PackKind.Rare",
    "PackKind.Masterwork",
    "PackKind.Heirloom",
    "PackKind.Councillor",
)

POTION_KINDS: tuple[str, ...] = ("PotionKind.Paint", "PotionKind.Spell", "PotionKind.Blueprint")

ITEM_BIAS = MappingProxyType(
    {
        "content": MappingProxyType(
            {
                "buildings": 34,
                "heirlooms": 14,
                "councillors": 3,
                "mechanics": 6,
                "slots": 4,
                "shop": 2,
                "packs": 2,
                "potions": 3,
            }
        ),
        "balanced": MappingProxyType(
            {
                "buildings": 24,
                "heirlooms": 10,
                "councillors": 8,
                "mechanics": 10,
                "slots": 6,
                "shop": 3,
                "packs": 4,
                "potions": 3,
            }
        ),
        "systemic": MappingProxyType(
            {
                "buildings": 10,
                "heirlooms": 6,
                "councillors": 15,
                "mechanics": 14,
                "slots": 8,
                "shop": 6,
                "packs": 6,
                "potions": 3,
            }
        ),
    }
)
"""Non-fixed item budget per preset.  Each preset sums to 68 (DESIGN.md 7)."""

BIAS_ITEM_COUNT = 68
"""Unlocks allocated by the ``item_bias`` preset; each preset spends exactly this."""

FIXED_ITEM_COUNT = RANK_UP_COUNT + len(GUILDS) - SEEDED_GUILD_COUNT
"""Nine rank-ups plus the six guild items that are not seeded."""


def _cycle(names: Sequence[str], count: int) -> tuple[str, ...]:
    return tuple(names[index % len(names)] for index in range(count))


def bias_item_names(bias: str) -> tuple[str, ...]:
    """The 68 preset-allocated item names for one ``item_bias``."""
    allocation = ITEM_BIAS[bias]
    return (
        *BUILDING_BUNDLES[: allocation["buildings"]],
        *HEIRLOOM_BUNDLES[: allocation["heirlooms"]],
        *COUNCILLOR_ITEMS[: allocation["councillors"]],
        *MECHANIC_ITEMS[: allocation["mechanics"]],
        *_cycle(SLOT_ITEMS, allocation["slots"]),
        *_cycle(SHOP_SLOT_ITEMS, allocation["shop"]),
        *PACK_KINDS[: allocation["packs"]],
        *POTION_KINDS[: allocation["potions"]],
    )


def guild_item_pool(seeded_guilds: Sequence[str]) -> tuple[str, ...]:
    """The six guild items: the four unseeded majors, Arcane and Rogues."""
    seeded = frozenset(seeded_guilds)
    return tuple(guild_item_name(guild) for guild in GUILDS if guild not in seeded)


def item_pool(bias: str, seeded_guilds: Sequence[str]) -> tuple[str, ...]:
    """The complete 83-item pool for one seed."""
    return (RANK_UP_ITEM,) * RANK_UP_COUNT + guild_item_pool(seeded_guilds) + bias_item_names(bias)


def build_item_registry() -> dict[str, int]:
    """Every item name that can exist, with stable ids.

    Built from all tables rather than from one seed's pool so that an item name keeps
    its id as options and seeded guilds change.
    """
    names: tuple[str, ...] = (
        (RANK_UP_ITEM,)
        + GUILD_ITEM_NAMES
        + BUILDING_BUNDLES
        + HEIRLOOM_BUNDLES
        + COUNCILLOR_ITEMS
        + MECHANIC_ITEMS
        + SLOT_ITEMS
        + SHOP_SLOT_ITEMS
        + PACK_KINDS
        + POTION_KINDS
    )
    return {name: index for index, name in enumerate(dict.fromkeys(names), start=1)}


def build_location_registry() -> dict[str, int]:
    """Location name to id.  Ids are positional, so append to ``LOCATION_ORDER`` only."""
    return {name: index for index, name in enumerate(LOCATION_ORDER, start=1)}
