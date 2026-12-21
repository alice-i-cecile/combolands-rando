"""Static tables for the Combolands Archipelago world.

This module deliberately imports nothing from Archipelago: ``tools/validate_world.py``
loads it directly to check the generation invariants without Archipelago installed,
and the rest of the package builds on top of it.

Every identifier here is a string.  The game's content enum values are sparse and
unstable (DESIGN.md 2), so no numeric game id is used as a key, emitted as an item,
or sent in slot data.
"""

from __future__ import annotations

import re

from dataclasses import dataclass
from itertools import combinations
from types import MappingProxyType
from random import Random
from typing import Mapping, Sequence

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
"""All nine guilds. Only the seven majors have a ``Faction.<G>`` check (DESIGN.md 13, row 106)."""

SEEDED_GUILD_COUNT = 3
SEEDED_COUNCILLOR_COUNT = 3
"""Councillors unlocked from the start of every seed. Vanilla starts with none, but quests
draw three unlocked councillors per round, so without these the quest checks could only open
after three Councillor items arrived (DESIGN.md 13, row 22)."""
"""Guilds unlocked from the start of a seed; they never appear as items (DESIGN.md 5)."""


NEUTRAL = "Neutral"

GUILD_STEPS: tuple[str, ...] = ("Guild", "T1", "H1", "T2", "T3", "H2", "T4")
"""What each copy of ``Progressive <Guild>`` unlocks, in order: the guild, then its building tiers
and heirloom halves. A seeded guild already has the first step, so its copies start at T1
(DESIGN.md 13, row 49). Sent to the client in ``slot_data`` so the two can never disagree."""

NEUTRAL_STEPS: tuple[str, ...] = tuple(f"H{part}" for part in range(1, 9))
"""``Progressive Neutral``: always held, so no guild step, and heirlooms only: measured in game, its
track unlocks 22 heirlooms and no buildings (DESIGN.md 13, row 52)."""

NEUTRAL_ITEM = f"Progressive {NEUTRAL}"


def guild_item_name(guild: str) -> str:
    """The item whose first copy unlocks a guild (Arcane and Rogues are single items)."""
    return f"Guild.{guild}" if guild in MINOR_GUILDS else f"Progressive {guild}"


def guild_copies(guild: str, seeded: bool) -> int:
    """How many copies of ``guild_item_name(guild)`` one seed ships.

    The secret guilds ship none: Arcane and Rogues are earned in play, by the first Wizard / Spymaster
    vote (``Unlock.<G>``), as in vanilla (DESIGN.md 13, row 85). Their ``Guild.<G>`` names stay
    registered so ids are stable."""
    if guild in MINOR_GUILDS:
        return 0
    return len(GUILD_STEPS) - (1 if seeded else 0)


def copies_for_step(guild: str, step: str, seeded: bool) -> int:
    """Copies of a major guild's item needed to have received ``step``."""
    return GUILD_STEPS.index(step) + 1 - (1 if seeded else 0)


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
RANK_UP_ITEM = "Progressive Difficulty"
"""Raises the highest selectable rank by one (DESIGN.md 13, row 44; was "Rank Up")."""
RANK_UP_COUNT = 10
"""Runs start with Explorer (rank 0) only; each copy opens the next rank, up to 10 (DESIGN.md 13, row 119)."""
RANK_UP_SPARES = 2
RANK_UP_COPIES = RANK_UP_COUNT + RANK_UP_SPARES
"""Copies in the pool. Logic still expects ``RANK_UP_COUNT``; the spares mean the last two copies found
never hold up a seed, wherever the fill put them (DESIGN.md 13, row 136)."""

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
)

MILESTONE_LOCATIONS: tuple[str, ...] = tuple(f"Milestone.{name}" for name in MILESTONES)

# The ten quests the game can offer, in CouncilQuestType order. FinishEarly and IncreaseBuildingMult are
# in the enum but not in CouncilQuestController._possibleQuests (DESIGN.md 13, row 107).
QUEST_TYPES: tuple[str, ...] = (
    "EarnPointsOfCategory",
    "RerollTimes",
    "RemoveBuildings",
    "DismissBuildings",
    "EarnGold",
    "BuildBlueprints",
    "UseBuildingSupplies",
    "UseSpells",
    "CreateBuildings",
    "TransformBuildings",
)

SHOP_CACHE_COUNT = 20
_LEGACY_SHOP_CACHE_COUNT = 10
_LEGACY_CACHE_LOCATIONS: tuple[str, ...] = tuple(
    f"Cache.Shop.{index:02d}" for index in range(1, _LEGACY_SHOP_CACHE_COUNT + 1)
)
_ADDED_CACHE_LOCATIONS: tuple[str, ...] = tuple(
    f"Cache.Shop.{index:02d}" for index in range(_LEGACY_SHOP_CACHE_COUNT + 1, SHOP_CACHE_COUNT + 1)
)
CACHE_LOCATIONS: tuple[str, ...] = _LEGACY_CACHE_LOCATIONS + _ADDED_CACHE_LOCATIONS
"""Shop cache locations. Cache.Shop.01-10 keep their original ids; 11-20 are appended at the end
of the registry so no existing location id moves (row 152)."""

FACTION_LOCATIONS: tuple[str, ...] = tuple(f"Faction.{guild}" for guild in MAJOR_GUILDS)
"""Win with each major guild. Arcane and Rogues have ``Unlock.<G>`` instead (row 106)."""

WIN_COUNT = 16
WIN_COUNT_LOCATIONS: tuple[str, ...] = tuple(f"Wins.{count}" for count in range(1, WIN_COUNT + 1))
"""Retired (DESIGN.md 13, rows 24 and 37 → 90+): the 1st..16th victory. Kept in the id registry so
later ids stay put; never created in a seed. The client still sends them for older seeds."""

COUNCIL_REWARD_COUNT = 10
_ALL_COUNCIL_REWARD_LOCATIONS: tuple[str, ...] = tuple(
    f"Reward.Council.{index:02d}" for index in range(1, 21)
)
COUNCIL_REWARD_LOCATIONS: tuple[str, ...] = _ALL_COUNCIL_REWARD_LOCATIONS[:COUNCIL_REWARD_COUNT]
RETIRED_COUNCIL_REWARD_LOCATIONS: tuple[str, ...] = _ALL_COUNCIL_REWARD_LOCATIONS[COUNCIL_REWARD_COUNT:]
"""A hard council request that pays an Archipelago item instead of its reward (row 91), drawn at
random from those left, so all are equally easy and need only the Council (row 138). Rewards 11-20
are retired (still registered, ids reserved); row 152 rebalances 20 caches to 10 rewards."""


CHALLENGE_LOCATIONS: tuple[str, ...] = ("Challenge.BanAll", "Challenge.NineGuilds")
"""Ban every building in the run's pool; place buildings from all nine guilds in one run (row 93)."""

BUILDING_THRESHOLDS: tuple[int, ...] = (25, 50, 100, 150, 200)
BUILDING_LOCATIONS: tuple[str, ...] = tuple(f"Buildings.{count}" for count in BUILDING_THRESHOLDS) + (
    "Buildings.Fill",
)
"""Buildings standing on the map at once; ``Fill`` is every buildable tile (rows 94 and 135)."""

_FIRST_BUILDING_LOCATIONS: tuple[str, ...] = tuple(f"Buildings.{count}" for count in (10, 25, 50, 75, 100)) + (
    "Buildings.Fill",
)
_ADDED_BUILDING_LOCATIONS: tuple[str, ...] = ("Buildings.150", "Buildings.200")
RETIRED_BUILDING_LOCATIONS: tuple[str, ...] = ("Buildings.10", "Buildings.75")
"""Row 135 rescaled the ladder. The registry keeps the first ladder in place and appends the new rungs."""

ACTIVATION_THRESHOLDS: tuple[int, ...] = (10, 25, 50, 100, 250, 500)
ACTIVATION_LOCATIONS: tuple[str, ...] = tuple(f"Activations.{count}" for count in ACTIVATION_THRESHOLDS)
"""Building activations in one turn: a placement and its whole trigger chain (row 94)."""

MULTIPLIER_THRESHOLDS: tuple[str, ...] = ("1.5", "2", "5", "10", "25", "100")
MULTIPLIER_LOCATIONS: tuple[str, ...] = tuple(f"Multiplier.{value}" for value in MULTIPLIER_THRESHOLDS)
"""The highest building multiplier on the map reaches this (row 95)."""

LATER_CHALLENGE_LOCATIONS: tuple[str, ...] = (
    "Challenge.Enchant10",
    "Challenge.Negative10000",
    "Challenge.NoTurns",
    "Challenge.Pyres",
    "Challenge.Slums",
    "Challenge.Rails",
    "Challenge.Portals",
    "Challenge.Plaza",
    "Challenge.Walls",
    "Challenge.Palisades",
    "Challenge.Chests",
    "Challenge.Flowers",
    "Challenge.NoNature",
    "Challenge.Quays",
    "Challenge.Hazards",
    "Challenge.ThreeAlike",
    "Challenge.Furniture",
    "Challenge.BigHazard",
    "Challenge.BigStack",
    "Challenge.NoShop",
)
"""Reach x10 Enchantment; end a turn at -10,000 points or lower (row 95). Then rows 112-118: finish a
milestone with no week used, 20 Effigy Pyres, 25 Slums, 20 connected rails, 3 Magic Portals, 8 of one
building beside a Plaza, 25 tiles inside walls and 36 inside palisades. Then rows 120-124: 20 Treasure
Chests, 50 Flowers, no Nature left on the map, 20 connected quays, 5 Hazards. Rows 125-126:
three copies of one heirloom held, and 10 gold from one Furniture payout. Rows 128-130:
a Hazard at range 8, a blueprint with 20 charges, and a win with nothing bought."""

_ADDED_CHALLENGE_LOCATIONS: tuple[str, ...] = ("Challenge.BrownGold", "Challenge.Nomadic")
"""Rows 154-155: appended after every existing location id so older ids stay put. Brown Gold: produce
5 or more Manure in one week; Nomadic: have 5 or more Nomad's Wagons at once. Filler-only like the
other challenges."""

HARD_EXCLUDED_LOCATIONS: tuple[str, ...] = CHALLENGE_LOCATIONS + LATER_CHALLENGE_LOCATIONS + _ADDED_CHALLENGE_LOCATIONS + (
    "Multiplier.25",
    "Multiplier.100",
    "Buildings.200",
    "Buildings.Fill",
    "Activations.250",
    "Activations.500",
)
"""Filler-only: challenges and the top two rungs of each family (rows 93-94)."""

ENDLESS_DEPTHS: tuple[int, ...] = (1, 3, 5, 10, 15)
ENDLESS_DEPTH_LOCATIONS: tuple[str, ...] = tuple(f"Endless.{depth}" for depth in ENDLESS_DEPTHS)
"""Finish 1/3/5/10/15 Endless stages, Metropolis being the first; 15 is the game's own second win
screen. There is no "reach Endless" or Metropolis milestone: arriving there is just winning
(DESIGN.md 13, rows 32 and 60)."""

TEMPLE_LOCATION = "Temple.Complete"
"""The Temple's South Wing, last of North -> East -> West -> South, is built (row 33)."""

COLLECTION_LOCATIONS: tuple[str, ...] = ("Collection.Bookshelf", "Collection.JewelleryBox")
"""A full Bookshelf / Jewellery Box is unequipped and transforms (row 34)."""

GOLD_THRESHOLDS: tuple[int, ...] = (30, 60, 100, 200, 500)
GOLD_LOCATIONS: tuple[str, ...] = tuple(f"Hold.Gold.{amount}" for amount in GOLD_THRESHOLDS)
GOLD_EXCLUDED_LOCATIONS: tuple[str, ...] = ("Hold.Gold.200", "Hold.Gold.500")
"""Hold that much gold at once (row 35): a stockpile that needs no unlock (row 100). The top two are excluded until real numbers are seen."""

SCORE_RANK_ITEMS: tuple[tuple[int, int], ...] = ((500, 0), (1000, 0), (2000, 3), (3500, 8), (5000, 10))
"""End-screen SCORE total -> difficulty items logic expects (DESIGN.md 13, row 61). The total is
every finished stage's points plus leftovers (at most 1000), times 1 + rank/10. A bare win is 1125
before the rank bonus; a good rank 1 win measured 2164; a flawless Regent win is about 5800."""
SCORE_LOCATIONS: tuple[str, ...] = tuple(f"Score.{score}" for score, _ in SCORE_RANK_ITEMS)
SCORE_EXCLUDED_LOCATIONS: tuple[str, ...] = ("Score.5000",)
"""Needs a very good run at the top rank, so it is filler-only, like the top gold hoards."""

HOLD_THRESHOLDS: tuple[int, ...] = (10, 20, 100)
HOLD_RESOURCES: tuple[str, ...] = ("Rerolls", "Removes", "Dismisses")
HOLD_LOCATIONS: tuple[str, ...] = tuple(
    f"Hold.{resource}.{amount}" for resource in HOLD_RESOURCES for amount in HOLD_THRESHOLDS
)
HOLD_EXCLUDED_LOCATIONS: tuple[str, ...] = tuple(f"Hold.{resource}.100" for resource in HOLD_RESOURCES)
"""Hold that many rerolls / removes / dismisses (bans) at once (row 51). 100 is filler-only."""

UNLOCK_LOCATIONS: tuple[str, ...] = ("Unlock.Arcane", "Unlock.Rogues")

COUNCIL_TIER_PREFIX = "Council."
"""``Council.<Name>``: take that councillor to their top tier in a run (DESIGN.md 13, row 38).
Built from ``ALL_COUNCILLORS`` in ``LOCATION_ORDER``, which is defined after the item tables."""
"""The first Wizard / Spymaster vote in any run: vanilla's unlock trigger (row 36)."""

CLEAR_ALL_PAIRS_LOCATION = "Clear.AllPairs"
CLEAR_ALL_PAIRS_RANK10_LOCATION = "Clear.AllPairsRank10"
SPECIAL_LOCATIONS: tuple[str, ...] = (
    CLEAR_ALL_PAIRS_LOCATION,
    CLEAR_ALL_PAIRS_RANK10_LOCATION,
)

SLOW_LOCATIONS: frozenset[str] = frozenset(
    CACHE_LOCATIONS  # shop luck, and 25 gold each
    + ("Endless.5", "Endless.10", "Endless.15")
    + ("Buildings.150", "Hold.Gold.100", "Hold.Rerolls.20", "Hold.Removes.20", "Hold.Dismisses.20")
    + (TEMPLE_LOCATION, *COLLECTION_LOCATIONS)
    # The Wizard and the Spymaster join only after their first vote.
    + (*UNLOCK_LOCATIONS, "Council.Wizard", "Council.Spymaster")
    + SPECIAL_LOCATIONS
)
"""Checks that take many runs, or a special run, whatever logic says. They may hold anything except
``Progressive Difficulty`` and the Council (DESIGN.md 13, row 136)."""

NOT_EARLY_LOCATIONS: frozenset[str] = frozenset(("Multiplier.5", "Multiplier.10", "Activations.50", "Activations.100"))
"""Easy with some care, but not in the first run or two, when the Council should arrive, so it is
barred from these as well (rows 54 and 136)."""

_REGISTRY_ORDER: tuple[str, ...] = (
    PAIR_LOCATIONS
    + RANK_LOCATIONS
    + MILESTONE_LOCATIONS
    + tuple(f"Quest.{quest}" for quest in QUEST_TYPES)
    + FACTION_LOCATIONS
    + _LEGACY_CACHE_LOCATIONS
    + SPECIAL_LOCATIONS
    + WIN_COUNT_LOCATIONS
    + ENDLESS_DEPTH_LOCATIONS
    + (TEMPLE_LOCATION,)
    + COLLECTION_LOCATIONS
    + GOLD_LOCATIONS
    + UNLOCK_LOCATIONS
    + tuple(f"{COUNCIL_TIER_PREFIX}{name}" for name in (
        "Admiral", "Antiquarian", "Artist", "Druid", "Farmer", "Fool", "Inventor", "Merchant",
        "Politician", "Ranger", "Sensei", "Spymaster", "Tycoon", "Wizard", "Witch",
    ))
    + HOLD_LOCATIONS
    + SCORE_LOCATIONS
    + _ALL_COUNCIL_REWARD_LOCATIONS
    + CHALLENGE_LOCATIONS
    + _FIRST_BUILDING_LOCATIONS
    + ACTIVATION_LOCATIONS
    + MULTIPLIER_LOCATIONS
    + LATER_CHALLENGE_LOCATIONS
    + _ADDED_BUILDING_LOCATIONS
    + _ADDED_CACHE_LOCATIONS
    + _ADDED_CHALLENGE_LOCATIONS
)
"""Every location ever registered, in id order.  Append-only: location ids are positional."""

RETIRED_LOCATIONS: frozenset[str] = frozenset(
    WIN_COUNT_LOCATIONS + RETIRED_BUILDING_LOCATIONS + RETIRED_COUNCIL_REWARD_LOCATIONS
)
"""Registered (their ids stay reserved) but no longer created in a seed."""

LOCATION_ORDER: tuple[str, ...] = tuple(name for name in _REGISTRY_ORDER if name not in RETIRED_LOCATIONS)
"""Every location a seed has, in canonical order."""

# ---------------------------------------------------------------------------
# Access rules, as data
# ---------------------------------------------------------------------------

RULE_ALWAYS = "always"
RULE_GUILDS = "guilds"
RULE_ITEMS = "items"
RULE_RANK_ITEMS = "rank_items"
RULE_ALL_PAIRS = "all_pairs"
RULE_ALL_PAIRS_RANK10 = "all_pairs_rank10"
RULE_REQUIRES = "requires"
"""Every listed guild (seeded ones are free) and every listed item."""
RULE_ANY = "any"
"""At least one of ``alternatives`` holds."""

RULE_KINDS: frozenset[str] = frozenset(
    {
        RULE_ALWAYS,
        RULE_GUILDS,
        RULE_ITEMS,
        RULE_RANK_ITEMS,
        RULE_ALL_PAIRS,
        RULE_ALL_PAIRS_RANK10,
        RULE_REQUIRES,
        RULE_ANY,
    }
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
    steps: tuple[tuple[str, str], ...] = ()
    """(guild, step) pairs: enough copies of that guild's progressive item to have the step."""
    alternatives: tuple["RuleSpec", ...] = ()


def rule_items(spec: RuleSpec) -> frozenset[str]:
    """Every item a rule can depend on, through any alternative."""
    found = set(spec.items)
    for alternative in spec.alternatives:
        found |= rule_items(alternative)
    return frozenset(found)


PROGRESSIVE_MECHANICS = MappingProxyType(
    {
        "Rerolls": "Progressive Rerolls",
        "Removes": "Progressive Removes",
        "Dismisses": "Progressive Bans",
        "Potions": "Progressive Potions",
        "BuildingSupplies": "Progressive Supplies",
    }
)
"""Mechanics whose first copy is the unlock and whose later copies are filler: 3 rerolls, 3 removes,
2 bans, a random potion or a random building supply. One item, so a bundle can never arrive before
the unlock it needs (DESIGN.md 13, row 62)."""


BLUEPRINTS_ITEM = "Progressive Blueprints"
"""Blueprints, then Common, Uncommon, Rare and Masterwork blueprint packs: one chain, so a pack can never
arrive before the mechanic it needs (DESIGN.md 13, row 109)."""


def mechanic_item(name: str) -> str:
    """The item that unlocks a mechanic."""
    if name == "Blueprints":
        return BLUEPRINTS_ITEM
    return PROGRESSIVE_MECHANICS.get(name, f"Mechanic.{name}")


MECHANIC_ENDLESS = "Mechanic.Endless"
MECHANIC_COUNCIL = "Mechanic.Council"
"""Quests only appear while the Council mechanic is unlocked, so every quest check needs it."""

QUEST_MECHANIC_ITEM: tuple[tuple[str, str], ...] = (
    ("RerollTimes", mechanic_item("Rerolls")),
    ("RemoveBuildings", mechanic_item("Removes")),
    ("DismissBuildings", mechanic_item("Dismisses")),
    ("BuildBlueprints", BLUEPRINTS_ITEM),
    ("UseBuildingSupplies", mechanic_item("BuildingSupplies")),
    ("UseSpells", mechanic_item("Potions")),
)
"""Quest checks that need a second mechanic on top of Council, to be completable at all."""

LOGIC_REQUIRED_MECHANICS: tuple[str, ...] = tuple(
    dict.fromkeys((MECHANIC_COUNCIL, MECHANIC_ENDLESS, *(item for _, item in QUEST_MECHANIC_ITEM)))
)
"""Mechanics referenced by access rules; progression items whenever a pool contains them.

A preset need not ship all of them: a mechanic missing from a seed's pool is free from the
start (``free_mechanics``), so ``Rules.make_rule`` drops it from the requirement."""


def build_location_rules(shuffled_tiers: bool = False) -> dict[str, RuleSpec]:
    """The rule for each location, in ``LOCATION_ORDER`` (DESIGN.md 11.1)."""
    quest_requirements = dict(QUEST_MECHANIC_ITEM)
    rules: dict[str, RuleSpec] = {}

    for location in PAIR_LOCATIONS:
        _, guild_a, guild_b = location.split(".")
        rules[location] = RuleSpec(RULE_GUILDS, guilds=(guild_a, guild_b))

    for rank in range(1, MAX_RANK + 1):
        rules[f"Rank.{rank}"] = RuleSpec(RULE_RANK_ITEMS, rank_items=rank)

    for name in MILESTONES:
        rules[f"Milestone.{name}"] = RuleSpec(RULE_ALWAYS)

    for quest in QUEST_TYPES:
        required_item = quest_requirements.get(quest)
        items = (MECHANIC_COUNCIL, required_item) if required_item else (MECHANIC_COUNCIL,)
        rules[f"Quest.{quest}"] = RuleSpec(RULE_ITEMS, items=items)

    for guild in MAJOR_GUILDS:
        rules[f"Faction.{guild}"] = RuleSpec(RULE_GUILDS, guilds=(guild,))

    # A cache takes a shop card's place; heirloom cards are dealt from the start (row 80).
    for location in _LEGACY_CACHE_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)

    rules[CLEAR_ALL_PAIRS_LOCATION] = RuleSpec(RULE_ALL_PAIRS)
    rules[CLEAR_ALL_PAIRS_RANK10_LOCATION] = RuleSpec(RULE_ALL_PAIRS_RANK10)

    for location in ENDLESS_DEPTH_LOCATIONS:
        rules[location] = RuleSpec(RULE_ITEMS, items=(MECHANIC_ENDLESS,))

    # All four wings are on Civic level 5, i.e. Civic building tier 3 (measured 2026-12-11, row 33).
    # Shuffled tiers can put a wing in any of them, so then it takes the whole Civic track.
    temple_step = "T4" if shuffled_tiers else "T3"
    rules[TEMPLE_LOCATION] = RuleSpec(RULE_REQUIRES, steps=(("Civic", temple_step),))

    # Measured (row 48): the Bookshelf, the Jewellery Box, the Uncommon Tome and nine gems are in
    # Neutral's starting heirlooms, which every run has. The Antiquarian (the heirloom councillor) is
    # required so collections sit later in logic and are less punishing (row 46); a seeded
    # Antiquarian is already satisfied.
    collection = RuleSpec(
        RULE_ITEMS,
        items=(
            SLOT_HEIRLOOM_ITEM,
            MECHANIC_COUNCIL,
            councillor_item_name("Antiquarian"),
        ),
    )
    # Each guild's book comes with that guild (its starting heirlooms, row 47), so the Bookshelf needs
    # all seven majors; seeded guilds are free. Gems are in heirloom bundles, so the Jewellery Box
    # needs only the collection route.
    rules["Collection.Bookshelf"] = RuleSpec(RULE_REQUIRES, guilds=MAJOR_GUILDS, items=collection.items)
    rules["Collection.JewelleryBox"] = collection

    for location in GOLD_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)

    # The vanilla routes to the first Wizard / Spymaster vote (rows 36 and 41): Lost Crown (the
    # Jewellery Box's reward) gives a Wizard favour; the Witch's quest offers a Spymaster favour.
    earned = {
        "Wizard": RuleSpec(RULE_ITEMS, items=(MECHANIC_COUNCIL, *collection.items)),
        "Spymaster": RuleSpec(RULE_ITEMS, items=(MECHANIC_COUNCIL, councillor_item_name("Witch"))),
    }
    rules["Unlock.Arcane"] = earned["Wizard"]
    rules["Unlock.Rogues"] = earned["Spymaster"]
    for name in ALL_COUNCILLORS:
        rules[f"{COUNCIL_TIER_PREFIX}{name}"] = earned.get(name) or RuleSpec(
            RULE_ITEMS, items=(MECHANIC_COUNCIL, councillor_item_name(name))
        )

    for resource in HOLD_RESOURCES:
        for amount in HOLD_THRESHOLDS:
            rules[f"Hold.{resource}.{amount}"] = RuleSpec(RULE_ITEMS, items=(mechanic_item(resource),))

    for score, rank_items in SCORE_RANK_ITEMS:
        rules[f"Score.{score}"] = RuleSpec(RULE_RANK_ITEMS, rank_items=rank_items)

    # Council rewards (rows 91 and 138) are drawn at random, so each needs only the Council.
    for location in COUNCIL_REWARD_LOCATIONS:
        rules[location] = RuleSpec(RULE_ITEMS, items=(MECHANIC_COUNCIL,))

    # Challenges (row 93), both filler-only.
    rules["Challenge.BanAll"] = RuleSpec(RULE_ITEMS, items=(mechanic_item("Dismisses"),))
    # Arcane and Rogues are earned, not items: winning with them needs their routes (row 85).
    rules["Challenge.NineGuilds"] = RuleSpec(
        RULE_REQUIRES,
        guilds=MAJOR_GUILDS,
        items=tuple(dict.fromkeys((mechanic_item("Blueprints"), *earned["Wizard"].items, *earned["Spymaster"].items))),
    )

    # Map and combo rungs (row 94): reachable from the start; the top two are filler-only.
    for location in BUILDING_LOCATIONS + ACTIVATION_LOCATIONS:
        if location not in _ADDED_BUILDING_LOCATIONS:
            rules[location] = RuleSpec(RULE_ALWAYS)

    # Row 95: multipliers are flexible to raise, so every rung is open from the start (the top two are
    # filler-only); Enchantment is Arcane's, so x10 needs the Wizard route; -10,000 needs nothing.
    for location in MULTIPLIER_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.Enchant10"] = earned["Wizard"]
    rules["Challenge.Negative10000"] = RuleSpec(RULE_ALWAYS)

    # Rows 112-130, all filler-only: the plainest requirement that makes each one possible. Starting and
    # level 5 buildings can land in any tier when tiers are shuffled, so then it takes the whole track.
    potions = RuleSpec(RULE_ITEMS, items=(mechanic_item("Potions"),))

    def needs(guild: str, step: str) -> RuleSpec:
        return RuleSpec(RULE_REQUIRES, steps=((guild, "T4" if shuffled_tiers else step),))

    rules["Challenge.NoTurns"] = RuleSpec(
        RULE_ANY, alternatives=(potions, RuleSpec(RULE_ITEMS, items=(mechanic_item("Blueprints"),)))
    )
    rules["Challenge.Pyres"] = needs("Martial", "Guild")
    rules["Challenge.Slums"] = needs("Industrial", "T3")
    rules["Challenge.Rails"] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.Portals"] = RuleSpec(RULE_ANY, alternatives=(potions, earned["Wizard"]))
    rules["Challenge.Plaza"] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.Walls"] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.Palisades"] = needs("Frontier", "T3")
    rules["Challenge.Chests"] = earned["Spymaster"]
    rules["Challenge.Flowers"] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.NoNature"] = RuleSpec(RULE_ALWAYS)
    rules["Challenge.Quays"] = needs("Marine", "T1")
    rules["Challenge.Hazards"] = RuleSpec(RULE_REQUIRES, items=potions.items)
    rules["Challenge.ThreeAlike"] = RuleSpec(RULE_ITEMS, items=(SLOT_HEIRLOOM_ITEM,))
    rules["Challenge.Furniture"] = needs("Civic", "H2")
    # Hazards only spawn from Citizen (rank 3) up.
    rules["Challenge.BigHazard"] = RuleSpec(RULE_RANK_ITEMS, rank_items=3)
    rules["Challenge.BigStack"] = RuleSpec(RULE_ITEMS, items=(mechanic_item("Blueprints"),))
    rules["Challenge.NoShop"] = RuleSpec(RULE_ALWAYS)
    for location in _ADDED_BUILDING_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)
    for location in _ADDED_CACHE_LOCATIONS:
        rules[location] = RuleSpec(RULE_ALWAYS)
    # Brown Gold (row 154): SheepFarm creates Manure; needs Agricultural (whole track if tiers shuffle).
    rules["Challenge.BrownGold"] = needs("Agricultural", "Guild")
    # Nomadic (row 155): Nomad's Wagon is an Arcane guild building, draftable after a Wizard vote.
    rules["Challenge.Nomadic"] = earned["Wizard"]
    return rules


SLOT_HEIRLOOM_ITEM = "Slot.Heirloom"


# ---------------------------------------------------------------------------
# Items
# ---------------------------------------------------------------------------

# Buildings and heirlooms are steps of the progressive guild items (GUILD_STEPS, NEUTRAL_STEPS),
# not items of their own. A major guild has four building tiers and two heirloom halves;
# Neutral has eight heirloom parts and no buildings (DESIGN.md 11.3 and 13, rows 49 and 52).

ALL_COUNCILLORS: tuple[str, ...] = (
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
"""Every council character; each has a ``Council.<Name>`` top-tier check."""

EARNED_COUNCILLORS: tuple[str, ...] = ("Wizard", "Spymaster")
"""Never items and never seeded: the first vote unlocks them, as in vanilla. The client grants them
for good once ``Unlock.Arcane`` / ``Unlock.Rogues`` is checked (DESIGN.md 13, row 41)."""

COUNCILLOR_NAMES: tuple[str, ...] = tuple(name for name in ALL_COUNCILLORS if name not in EARNED_COUNCILLORS)
"""Councillors that are items (or seeded)."""

COUNCILLOR_ITEMS: tuple[str, ...] = tuple(f"Councillor.{name}" for name in COUNCILLOR_NAMES)


def councillor_item_name(name: str) -> str:
    return f"Councillor.{name}"


COUNCIL_ITEM = "Progressive Council"
"""One chain for the whole Council (DESIGN.md 13, rows 86 and 109): the first copy unlocks the Council
with its first ``COUNCIL_OPENING`` councillors (requests draw three); the copies in
``COUNCIL_PACK_STEPS`` unlock Small, then Big favour packs; every other copy adds the next councillor in
the seed's ``council_order``. Rules still name ``Mechanic.Council`` and ``Councillor.<X>``; ``Rules.py``
turns them into copy counts with ``council_copies``."""

COUNCIL_OPENING = 3

COUNCIL_PACK_STEPS: tuple[int, ...] = (2, 6)
"""Which copies are favour packs. Big comes right after the sixth councillor, since the game only rolls
one with more than five. Sent in ``slot_data`` so the client cannot disagree."""

COUNCIL_COPIES = 1 + len(COUNCILLOR_NAMES) - COUNCIL_OPENING + len(COUNCIL_PACK_STEPS)
"""Copies in the unlock chain: the Council and its first three, one per remaining councillor, one per pack
size. Every copy after this is a banked Council Vote gift (DESIGN.md 13, row 148)."""


def council_order(rng: Random) -> tuple[str, ...]:
    """The order councillors join, fixed per seed."""
    return tuple(rng.sample(COUNCILLOR_NAMES, len(COUNCILLOR_NAMES)))


def council_copies(order: Sequence[str]) -> dict[str, int]:
    """Rule item name → copies of ``COUNCIL_ITEM`` needed, for one seed's ``order``."""
    joining = [copy for copy in range(2, COUNCIL_COPIES + 1) if copy not in COUNCIL_PACK_STEPS]
    needed = {MECHANIC_COUNCIL: 1}
    for index, name in enumerate(order):
        needed[councillor_item_name(name)] = 1 if index < COUNCIL_OPENING else joining[index - COUNCIL_OPENING]
    return needed


# The GameMechanicUnlock names.  Ranks is omitted: Archipelago owns the rank gate.
MECHANIC_NAMES: tuple[str, ...] = (
    # Every seed ships all of these (DESIGN.md 13, row 23). Absent: Shop (structural, always available), Gold (the run economy, always
    # available) and Consumables (derived from Blueprints/BuildingSupplies/Potions, as in
    # vanilla). Rerolls, Removes, ShopRefresh and paints are not game mechanics: the client
    # enforces them. AdvancedPaints is vanilla's RainbowPaint and GhostPaint together
    # (DESIGN.md 13, row 53).
    "Potions",
    "Blueprints",
    "ChooseWhenToEndMilestone",
    "Endless",
    "Rerolls",
    "Removes",
    "Dismisses",
    # Council is absent too: it is the first step of the Progressive Council chain (row 86).
    # Heirlooms is deliberately absent too: runs start with it, so the one starting heirloom slot is
    # usable from the first run (DESIGN.md 13, row 80). Vanilla's Neutral starting mechanics grant it.
    "BuildingSupplies",
    # Gold is deliberately absent: it is the run economy itself (gold income, the gold
    # counter, shop purchases), so the client treats it as always available. Gating it
    # made the shop useless and EarnGold uncompletable (rehearsal, 2026-12-11).
    "GoldPerWeekEarly",
    "Skip",
    "BasicPaints",
    "AdvancedPaints",
    "ShopRefresh",
)
MECHANIC_ITEMS: tuple[str, ...] = tuple(mechanic_item(name) for name in MECHANIC_NAMES)

PAINTS_ITEM = "Progressive Paints"
"""One progressive chain replaces BasicPaints and AdvancedPaints (row 149): copy 1 unlocks Basic
Paints, copy 2 unlocks Advanced Paints, and every copy after 2 banks a Free Paint gift."""
PAINT_UNLOCK_COPIES = 2
LEGACY_PAINT_MECHANICS: tuple[str, ...] = ("BasicPaints", "AdvancedPaints")
"""The two old paint items stay registered (and old seeds keep working), but new pools ship the
Progressive Paints chain instead."""
SHIPPED_MECHANIC_NAMES: tuple[str, ...] = tuple(
    name for name in MECHANIC_NAMES if name not in LEGACY_PAINT_MECHANICS
)
SHIPPED_MECHANIC_ITEMS: tuple[str, ...] = tuple(mechanic_item(name) for name in SHIPPED_MECHANIC_NAMES)

SLOT_ITEMS: tuple[str, ...] = ("Slot.Heirloom",) * 5 + ("Slot.Consumable",) * 2
"""Shipped in every seed. Runs start with 1 heirloom and 1 consumable slot; finding all of these
restores vanilla's 6 and 3 (DESIGN.md 13, row 26)."""
SHOP_SLOT_ITEMS: tuple[str, ...] = ("ShopSlot.Individual",) * 2 + ("ShopSlot.Pack",) * 2
"""Shipped in every seed. Each visit shows vanilla's shop minus the shop-slot items not yet found,
so finding all four restores the vanilla shop (DESIGN.md 13, row 29)."""

BLUEPRINT_PACK_ITEMS: tuple[str, ...] = (BLUEPRINTS_ITEM,) * 4
"""The chain's later copies; its first is ``mechanic_item("Blueprints")`` (DESIGN.md 13, rows 28 and 109)."""

HEIRLOOM_PACK_ITEM = "Progressive Heirloom Pack"
HEIRLOOM_PACK_ITEMS: tuple[str, ...] = (HEIRLOOM_PACK_ITEM,) * 2
"""Small, then Big heirloom packs (DESIGN.md 13, row 43); Heirlooms itself is on from the start (row 80)."""

REWIND_ITEM = "Progressive Rewind"
REWIND_ITEMS: tuple[str, ...] = (REWIND_ITEM,) * 2
"""Runs start with 1 rewind (vanilla 3); each of these adds one, so finding both restores vanilla
(DESIGN.md 13, row 65). A rewind is the extra week the game grants when a stage runs out short."""

FIXED_ITEMS: tuple[str, ...] = (
    SHIPPED_MECHANIC_ITEMS
    + (PAINTS_ITEM,) * PAINT_UNLOCK_COPIES
    + SLOT_ITEMS
    + SHOP_SLOT_ITEMS
    + BLUEPRINT_PACK_ITEMS
    + HEIRLOOM_PACK_ITEMS
    + REWIND_ITEMS
)
"""Shipped in every seed regardless of options, besides Rank Ups and guilds."""

GUILD_POOL_COUNT = (
    len(MAJOR_GUILDS) * len(GUILD_STEPS) - SEEDED_GUILD_COUNT + len(NEUTRAL_STEPS)
)
"""Every guild-item copy in a seed; constant, because seeding always removes three first steps."""

FIXED_ITEM_COUNT = RANK_UP_COPIES + GUILD_POOL_COUNT + len(FIXED_ITEMS)
"""Every Progressive Difficulty, every guild-item copy, and ``FIXED_ITEMS``."""


def content_item_names(seeded_councillors: Sequence[str] = ()) -> tuple[str, ...]:
    """The Council chain: the Council and every councillor, as ``COUNCIL_COPIES`` copies of one
    progressive item (row 86). Buildings and heirlooms come through the guild items. Extra copies
    past the chain are filler Council Votes, rolled by ``filler_items`` (row 148).

    ``seeded_councillors`` is kept for older callers and ignored: no councillor starts unlocked."""
    return (COUNCIL_ITEM,) * COUNCIL_COPIES


def guild_item_pool(seeded_guilds: Sequence[str]) -> tuple[str, ...]:
    """Every copy of every guild item, Neutral's included."""
    seeded = frozenset(seeded_guilds)
    names: list[str] = []
    for guild in GUILDS:
        names += [guild_item_name(guild)] * guild_copies(guild, guild in seeded)
    return tuple(names) + (NEUTRAL_ITEM,) * len(NEUTRAL_STEPS)


BANK_RECHARGE_WINS = 3
"""Every third win, gifts already claimed from the bank come back (DESIGN.md 13, row 89). Sent in
slot_data so seeds from before it keep a bank that never recharges."""

RUMOUR_ITEM = "Rumour"
"""Filler that reveals the next Council rumour (DESIGN.md 13, row 77); only shipped with rumours on."""

FILLER_ITEM = "Gold Purse"
"""+10 gold; also what core gets if it needs a spare item (DESIGN.md 13, row 39)."""

COUNCIL_VOTE_FILLER = "Council Favour"
"""Legacy filler token and item name (displayed "Council Vote"). New seeds roll this weight as extra
``Progressive Council`` copies, whose excess past ``COUNCIL_COPIES`` banks a Council Vote (row 148);
the literal item stays registered so old seeds and their sidecars keep working."""

FILLER_WEIGHTS = MappingProxyType(
    {
        FILLER_ITEM: 3,
        PROGRESSIVE_MECHANICS["Rerolls"]: 3,
        PROGRESSIVE_MECHANICS["Removes"]: 3,
        PROGRESSIVE_MECHANICS["Dismisses"]: 2,
        PROGRESSIVE_MECHANICS["Potions"]: 3,
        PROGRESSIVE_MECHANICS["BuildingSupplies"]: 3,
        COUNCIL_VOTE_FILLER: 3,
        "Extra Week": 1,
        RUMOUR_ITEM: 2,
        # Row 92: granted through the game's own quest-reward paths.
        "Free Blueprint": 3,
        "Free Heirloom": 2,
        "Free Pack": 2,
        # Row 149: extra Progressive Paints copies bank Free Paint gifts; weight moved from
        # Gold Purse, Council Vote and Free Pack, total unchanged.
        PAINTS_ITEM: 3,
    }
)
"""What pads the pool up to the location count, and how often. The Council Vote weight rolls extra
Progressive Council copies past the unlock chain, so all ordinary councillors must arrive first (row
148). Progressive Paints copies past the two unlock steps bank Free Paint gifts (row 149). Extra
Week adds one to the current stage (row 62)."""


ITEM_NAME_GROUPS: Mapping[str, frozenset[str]] = MappingProxyType(
    {
        **{guild: frozenset({guild_item_name(guild)}) for guild in MAJOR_GUILDS},
        NEUTRAL: frozenset({NEUTRAL_ITEM}),
        "Guilds": frozenset(tuple(guild_item_name(guild) for guild in MAJOR_GUILDS) + (NEUTRAL_ITEM,)),
        "Councillors": frozenset({COUNCIL_ITEM}),
        "Council": frozenset({COUNCIL_ITEM}),
        "Mechanics": frozenset(MECHANIC_ITEMS) | frozenset({PAINTS_ITEM}),
        "Paints": frozenset({PAINTS_ITEM, "Mechanic.BasicPaints", "Mechanic.AdvancedPaints"}),
        "Slots": frozenset(SLOT_ITEMS),
        "Shop Slots": frozenset(SHOP_SLOT_ITEMS),
        "Packs": frozenset({BLUEPRINTS_ITEM, HEIRLOOM_PACK_ITEM, COUNCIL_ITEM}),
        "Difficulty": frozenset({RANK_UP_ITEM}),
        "Rewinds": frozenset({REWIND_ITEM}),
        "Gifts": frozenset(FILLER_WEIGHTS),
    }
)
"""``!hint`` accepts these group names from any client (DESIGN.md 13, row 79): ``!hint Civic``,
``!hint Slots``, ``!hint Councillors``."""


def filler_items(count: int, rng: Random | None = None, rumours: bool = True) -> tuple[str, ...]:
    """``count`` weighted filler items, or plain Gold Purses without an ``rng``.

    The Council Favour weight becomes extra ``Progressive Council`` copies, which the client banks as
    Council Votes once the unlock chain is complete (row 148).
    """
    if rng is None:
        return (FILLER_ITEM,) * count
    weights = {name: weight for name, weight in FILLER_WEIGHTS.items() if rumours or name != RUMOUR_ITEM}
    rolled = rng.choices(tuple(weights), tuple(weights.values()), k=count)
    return tuple(COUNCIL_ITEM if name == COUNCIL_VOTE_FILLER else name for name in rolled)


def item_pool(
    seeded_guilds: Sequence[str],
    seeded_councillors: Sequence[str] = (),
    rng: Random | None = None,
    rumours: bool = True,
) -> tuple[str, ...]:
    """The complete item pool for one seed: exactly one item per location, padded with filler."""
    real = (
        (RANK_UP_ITEM,) * RANK_UP_COPIES
        + guild_item_pool(seeded_guilds)
        + FIXED_ITEMS
        + content_item_names(seeded_councillors)
    )
    padding = len(LOCATION_ORDER) - len(real)
    assert padding >= 0, f"{len(real)} items for {len(LOCATION_ORDER)} locations: add locations"
    return real + filler_items(padding, rng, rumours)


def free_mechanics(pool: Sequence[str]) -> tuple[str, ...]:
    """Mechanics this seed never sends, by bare name, for ``slot_data``.

    Every seed now ships every mechanic, so this is normally empty; it remains as a safety net so
    a future pool change can never lock a mechanic for a whole seed. Historically ``item_bias``
    took only the first N mechanic items, so the rest were not in the
    pool at all. Gating a mechanic that no item can grant locks it for the whole seed, so
    the client must treat these as available from the start (DESIGN.md 19.9, rule 9).
    """
    in_pool = frozenset(pool)
    return tuple(name for name in SHIPPED_MECHANIC_NAMES if mechanic_item(name) not in in_pool)


def build_item_registry() -> dict[str, int]:
    """Every item name that can exist, with stable ids.

    Built from all tables rather than from one seed's pool so that an item name keeps
    its id as options and seeded guilds change.
    """
    names: tuple[str, ...] = (
        (RANK_UP_ITEM,)
        + GUILD_ITEM_NAMES
        + (NEUTRAL_ITEM,)
        + COUNCILLOR_ITEMS
        + (MECHANIC_COUNCIL, COUNCIL_ITEM)
        + MECHANIC_ITEMS
        + SLOT_ITEMS
        + SHOP_SLOT_ITEMS
        + BLUEPRINT_PACK_ITEMS
        + HEIRLOOM_PACK_ITEMS
        + REWIND_ITEMS
        + tuple(FILLER_WEIGHTS)
    )
    return {name: index for index, name in enumerate(dict.fromkeys(names), start=1)}


# ---------------------------------------------------------------------------
# Display names (DESIGN.md 13, row 88)
# ---------------------------------------------------------------------------
# Logic, rules and the client keep the internal dotted names; what Archipelago and the other
# players see (item lists, hints, spoilers, chat) are these readable names. slot_data carries the
# table so the client translates at its network edge.


def _spaced(text: str) -> str:
    """'SmallTown' -> 'Small Town'."""
    out: list[str] = []
    for index, char in enumerate(text):
        if index and char.isupper() and text[index - 1].islower():
            out.append(" ")
        out.append(char)
    return "".join(out)


_MECHANIC_DISPLAY = {
    "ShopRefresh": "Shop Refresh",
    "Council": "Council Mechanic",
    "ChooseWhenToEndMilestone": "Complete Milestones Early",
    "GoldPerWeekEarly": "Gold for Weeks Early",
}

_ITEM_DISPLAY = {
    # The game's own words, from its localization strings (DESIGN.md 13, rows 131 and 143).
    "Progressive Bans": "Progressive Dismisses",
    "Progressive Rewind": "Progressive Extra Weeks",
    "Progressive Heirloom Pack": "Progressive Heirloom Chest",
    "Council Favour": "Council Vote",
    "Progressive Supplies": "Progressive Building Upgrades",
}


_COUNCILLOR_DISPLAY = {
    # The game's council characters are named differently in its display text (verified against
    # its localization strings, 2026-12-18). Ids and logic keep the enum names.
    "Farmer": "Cultivator",
    "Sensei": "Warrior",
}


def display_councillor(name: str) -> str:
    return _COUNCILLOR_DISPLAY.get(name, name)


_MILESTONE_DISPLAY = {
    "Dwelling": "Isolated Dwelling",
    "Hamlet": "Tiny Hamlet",
    "Village": "Quaint Village",
}


_CODE_GUILD, _PLAYER_GUILD = "Marine", "Maritime"
"""The game calls the guild ``Marine`` in code; players know it as Maritime (Alice, 2026-12-14). Ids
keep the code name so they stay stable, and only the readable names carry the player's word."""


def _player_words(text: str) -> str:
    return re.sub(rf"\b{_CODE_GUILD}\b", _PLAYER_GUILD, text)


def display_item(name: str) -> str:
    """The readable name of an item (identity for names that are already readable)."""
    if name.startswith("Mechanic."):
        bare = name.split(".", 1)[1]
        return _MECHANIC_DISPLAY.get(bare, _spaced(bare))
    if name.startswith("Slot."):
        return name.split(".", 1)[1] + " Slot"
    if name == "ShopSlot.Individual":
        return "Shop Card Slot"
    if name == "ShopSlot.Pack":
        return "Shop Pack Slot"
    if name.startswith("Guild."):
        return name.split(".", 1)[1] + " Guild"
    if name.endswith(" " + _CODE_GUILD):
        return name[: -len(_CODE_GUILD)] + _PLAYER_GUILD
    if name.startswith("Councillor."):
        return "Councillor " + display_councillor(name.split(".", 1)[1])
    return _ITEM_DISPLAY.get(name, name)


QUEST_WORDING: Mapping[str, str] = MappingProxyType(
    {
        # The enum names against the text of the requests themselves.
        "UseSpells": "Use Potions",
        "UseBuildingSupplies": "Use Building Upgrades",
        "RerollTimes": "Gain Rerolls",
        "BuildBlueprints": "Create Blueprints",
        "EarnPointsOfCategory": "Score with a Category",
    }
)
"""Quest types whose enum name is not what the game calls them. Mirrored in the client's
``UiTracker.LocationLabel`` so the Checks tab and every other player's display agree."""


def display_location(name: str) -> str:
    """The readable name of a location, worded as the client's Checks tab."""
    kind, _, rest = name.partition(".")
    if kind == "Pair":
        return "Win with " + _player_words(rest.replace(".", " + "))
    if kind == "Rank":
        return f"Win at Rank {rest} or Higher"
    if kind == "Milestone":
        return "Finish " + _MILESTONE_DISPLAY.get(rest, _spaced(rest))
    if kind == "Quest":
        return "Request: " + QUEST_WORDING.get(rest, _spaced(rest))
    if kind == "Faction":
        return "Win with " + _player_words(rest)
    if kind == "Wins":
        return f"Win {rest} Run" + ("" if rest == "1" else "s")
    if kind == "Endless":
        return f"Finish {rest} Endless stage" + ("" if rest == "1" else "s")
    if kind == "Temple":
        return "Complete the Temple"
    if kind == "Collection":
        return "Fill the " + ("Bookshelf" if rest == "Bookshelf" else "Jewellery Box")
    if kind == "Score":
        return f"Score {rest} in One Run"
    if kind == "Hold":
        resource, amount = rest.split(".")
        return f"Hold {amount} " + resource
    if kind == "Council":
        return "Max Out the " + display_councillor(rest)
    if kind == "Unlock":
        return "Summon the " + rest
    if kind == "Clear":
        return "Win with All Pairs" + (" at Rank 10" if rest == "AllPairsRank10" else "")
    if kind == "Cache":
        return "Shop Cache " + rest.split(".")[-1]
    if kind == "Reward":
        return "Council Reward " + str(int(rest.split(".")[-1]))
    if kind == "Challenge":
        return {
            "BanAll": "Dismiss Every Building in Your Pool",
            "NineGuilds": "Build from All Nine Guilds in One Run",
            "Enchant10": "Reach x10 Enchantment",
            "Negative10000": "End a Week at -10000 Points",
            "NoTurns": "Finish a Milestone Without Using a Week",
            "Pyres": "Have 20 Effigy Pyres at Once",
            "Slums": "Have 25 Slums at Once",
            "Rails": "Connect 20 Railways",
            "Portals": "Have 3 Portals at Once",
            "Plaza": "Put 8 of the Same Building Next to a Plaza",
            "Walls": "Enclose 25 Tiles with Walls",
            "Palisades": "Enclose 36 Tiles with Palisades",
            "Chests": "Have 20 Treasure Chests at Once",
            "Flowers": "Have 50 Flowers at Once",
            "NoNature": "Remove All Nature from the Map",
            "Quays": "Connect 20 Quays",
            "Hazards": "Have 5 Hazards at Once",
            "ThreeAlike": "Hold 3 of the Same Heirloom at Once",
            "Furniture": "Gain 10 Gold at Once from Furniture",
            "BigHazard": "Get a Hazard to Range 8 (They Stop Growing at 7)",
            "BigStack": "Hold a Blueprint with 20 Charges",
            "NoShop": "Win Without Buying Anything from the Shop",
            "BrownGold": "Produce 5 Manure in One Week",
            "Nomadic": "Have 5 Nomad's Wagons at Once",
        }[rest]
    if kind == "Buildings":
        return "Fill the Map" if rest == "Fill" else f"Have {rest} Buildings at Once"
    if kind == "Activations":
        return f"{rest} Triggers in One Week"
    if kind == "Multiplier":
        return f"A Building at x{rest} Multiplier"
    return name


def display_names() -> dict[str, dict[str, str]]:
    """Every renamed item and location, internal -> readable, for slot_data."""
    items = {name: display_item(name) for name in build_item_registry() if display_item(name) != name}
    locations = {name: display_location(name) for name in LOCATION_ORDER if display_location(name) != name}
    return {"items": items, "locations": locations}


def build_location_registry() -> dict[str, int]:
    """Location name to id.  Ids are positional, so append to ``LOCATION_ORDER`` only."""
    return {name: index for index, name in enumerate(_REGISTRY_ORDER, start=1)}
