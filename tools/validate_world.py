#!/usr/bin/env python3
"""Standalone invariant checks for the Combolands Archipelago world.

Archipelago is not imported: the package's ``data`` module is loaded straight from
disk, which is why ``worlds/combolands/data.py`` keeps all tables and pool
construction free of Archipelago imports.

Usage::

    python3 tools/validate_world.py

Exits 0 when every invariant holds, 1 otherwise.
"""

from __future__ import annotations

import importlib.util
import itertools
import re
import random
import sys
from pathlib import Path
from types import ModuleType

REPO_ROOT = Path(__file__).resolve().parents[1]
PACKAGE_DIR = REPO_ROOT / "worlds" / "combolands"

EXPECTED_LOCATION_COUNTS = {
    "Pair": 21,
    "Rank": 10,
    "Milestone": 8,
    "Quest": 10,
    "Faction": 7,
    "Cache": 10,
    "Endless": 5,
    "Clear": 2,
    "Temple": 1,
    "Collection": 2,
    "Unlock": 2,
    "Council": 15,
    "Hold": 14,
    "Score": 5,
    "Reward": 20,
    "Challenge": 22,
    "Buildings": 6,
    "Activations": 6,
    "Multiplier": 6,
}
TOTAL_LOCATIONS = sum(EXPECTED_LOCATION_COUNTS.values())
TOTAL_ITEMS = TOTAL_LOCATIONS  # exactly one item per location
GOALS = ("rank10", "pairs")
PAIRS_REQUIRED_CHOICES = (5, 10, 21)

_ANY_LETTER = re.compile(r"[A-Za-z]")
_NUMERIC_ENUM_ASSIGNMENT = re.compile(r"Game(?:Tag|PieceCategory)\w*\s*[:=]\s*\d")


class ValidationError(AssertionError):
    pass


def require(condition: object, message: str) -> None:
    if not condition:
        raise ValidationError(message)


def load_data_module() -> ModuleType:
    spec = importlib.util.spec_from_file_location("combolands_data", PACKAGE_DIR / "data.py")
    if spec is None or spec.loader is None:
        raise ValidationError(f"cannot load {PACKAGE_DIR / 'data.py'}")
    module = importlib.util.module_from_spec(spec)
    # dataclasses resolve their annotations through sys.modules, so register first.
    sys.modules[spec.name] = module
    try:
        spec.loader.exec_module(module)
    except BaseException:
        sys.modules.pop(spec.name, None)
        raise
    return module


def check_locations(data: ModuleType) -> str:
    locations = data.LOCATION_ORDER
    require(len(locations) == TOTAL_LOCATIONS, f"expected {TOTAL_LOCATIONS} locations, found {len(locations)}")
    require(len(set(locations)) == len(locations), "duplicate location name")

    prefixes = {
        "Pair": "Pair.",
        "Rank": "Rank.",
        "Milestone": "Milestone.",
        "Quest": "Quest.",
        "Faction": "Faction.",
        "Cache": "Cache.Shop.",
        "Endless": "Endless.",
        "Clear": "Clear.",
        "Temple": "Temple.",
        "Collection": "Collection.",
        "Unlock": "Unlock.",
        "Council": "Council.",
        "Hold": "Hold.",
        "Score": "Score.",
        "Reward": "Reward.Council.",
        "Challenge": "Challenge.",
        "Buildings": "Buildings.",
        "Activations": "Activations.",
        "Multiplier": "Multiplier.",
    }
    for group, prefix in prefixes.items():
        found = sum(name.startswith(prefix) for name in locations)
        require(
            found == EXPECTED_LOCATION_COUNTS[group],
            f"{group}: expected {EXPECTED_LOCATION_COUNTS[group]} locations, found {found}",
        )

    paced = data.SLOW_LOCATIONS | data.NOT_EARLY_LOCATIONS
    require(paced <= set(locations), f"pacing lists name unknown locations: {sorted(paced - set(locations))}")
    require(not data.SLOW_LOCATIONS & data.NOT_EARLY_LOCATIONS, "a location is in both pacing lists")
    filler_only = set(
        data.GOLD_EXCLUDED_LOCATIONS
        + data.HOLD_EXCLUDED_LOCATIONS
        + data.SCORE_EXCLUDED_LOCATIONS
        + data.HARD_EXCLUDED_LOCATIONS
    )
    require(not paced & filler_only, "a filler-only location needs no pacing rule")

    require(len(data.PAIR_LOCATIONS) == 21, "expected 21 guild pairs")
    for pair in data.PAIR_LOCATIONS:
        _, guild_a, guild_b = pair.split(".")
        require(guild_a < guild_b, f"{pair}: pair key must be alphabetical")
        known = guild_a in data.MAJOR_GUILDS and guild_b in data.MAJOR_GUILDS
        require(known, f"{pair}: unknown guild")
    require(len(set(data.PAIR_LOCATIONS)) == 21, "duplicate pair")

    ids = data.build_location_registry()
    require(set(ids) == set(locations) | data.RETIRED_LOCATIONS, "location registry does not match the location list")
    require(not set(locations) & data.RETIRED_LOCATIONS, "a retired location is still created")
    require(len(set(ids.values())) == len(ids), "duplicate location id")
    require(all(not name.startswith("Wins.") for name in locations), "win-count checks are retired (row 90+)")

    return (
        f"{TOTAL_LOCATIONS} locations, {len(set(ids.values()))} unique ids ({len(data.RETIRED_LOCATIONS)} retired) "
        f"({', '.join(f'{group} {count}' for group, count in EXPECTED_LOCATION_COUNTS.items())})"
    )


def check_rules(data: ModuleType) -> str:
    rules = data.build_location_rules()
    require(
        tuple(rules) == data.LOCATION_ORDER,
        "rule table must define exactly one rule per location, in canonical order",
    )
    kinds = {spec.kind for spec in rules.values()}
    require(kinds <= data.RULE_KINDS, f"unknown rule kinds: {kinds - data.RULE_KINDS}")

    for pair in data.PAIR_LOCATIONS:
        _, guild_a, guild_b = pair.split(".")
        spec = rules[pair]
        require(spec.kind == data.RULE_GUILDS, f"{pair}: pair checks need guild items")
        require(spec.guilds == (guild_a, guild_b), f"{pair}: wrong guild requirement {spec.guilds}")

    for rank in range(1, 11):
        require(
            rules[f"Rank.{rank}"].kind == data.RULE_RANK_ITEMS
            and rules[f"Rank.{rank}"].rank_items == rank,
            f"Rank.{rank}: must need {rank} rank items",
        )

    for milestone in data.MILESTONES:
        require(
            rules[f"Milestone.{milestone}"].kind == data.RULE_ALWAYS,
            f"Milestone.{milestone}: milestone checks are unconditional",
        )

    quest_items = dict(data.QUEST_MECHANIC_ITEM)
    require(
        quest_items
        == {
            "RerollTimes": "Progressive Rerolls",
            "RemoveBuildings": "Progressive Removes",
            "DismissBuildings": "Progressive Bans",
            "BuildBlueprints": "Progressive Blueprints",
            "UseBuildingSupplies": "Progressive Supplies",
            "UseSpells": "Progressive Potions",
        },
        "quest mechanic requirements do not match DESIGN.md 13 (rows 21-22, 107, 109)",
    )
    for quest in data.QUEST_TYPES:
        spec = rules[f"Quest.{quest}"]
        required_item = quest_items.get(quest)
        expected = (data.MECHANIC_COUNCIL, required_item) if required_item else (data.MECHANIC_COUNCIL,)
        require(
            spec.kind == data.RULE_ITEMS and spec.items == expected,
            f"Quest.{quest}: should need {expected}",
        )

    for guild in data.MAJOR_GUILDS:
        require(
            rules[f"Faction.{guild}"].kind == data.RULE_GUILDS
            and rules[f"Faction.{guild}"].guilds == (guild,),
            f"Faction.{guild}: must need Guild.{guild}",
        )
    # The secret guilds are earned by their first vote (row 85) and have no win check (row 106).
    for guild in data.MINOR_GUILDS:
        require(f"Faction.{guild}" not in rules, f"Faction.{guild}: secret guilds have no win check")
        require(data.guild_copies(guild, False) == 0, f"{guild}: secret guilds ship no item")

    for location in data.COUNCIL_REWARD_LOCATIONS:
        require(rules[location].items == (data.MECHANIC_COUNCIL,), f"{location} must need the Council and nothing else (row 138)")

    expected_ranks = [rules[location].rank_items for location in data.SCORE_LOCATIONS]
    require(
        expected_ranks == sorted(expected_ranks) and expected_ranks[-1] <= data.RANK_UP_COUNT,
        "score checks must expect more difficulty as they rise, and no more than exists",
    )

    for cache in data.CACHE_LOCATIONS:
        require(rules[cache].kind == data.RULE_ALWAYS, f"{cache}: caches are unconditional")
        require(cache in data.SLOW_LOCATIONS, f"{cache}: caches never hold difficulties or the Council (row 139)")

    for location in data.ENDLESS_DEPTH_LOCATIONS:
        require(rules[location].items == (data.MECHANIC_ENDLESS,), f"{location} must need Mechanic.Endless")
    require(
        rules[data.CLEAR_ALL_PAIRS_LOCATION].kind == data.RULE_ALL_PAIRS,
        "Clear.AllPairs must need all 21 pair checks",
    )
    require(
        rules[data.CLEAR_ALL_PAIRS_RANK10_LOCATION].kind == data.RULE_ALL_PAIRS_RANK10,
        "Clear.AllPairsRank10 must need all 21 pair checks and Rank.10",
    )

    registry = data.build_item_registry()
    for name, spec in rules.items():
        for guild in spec.guilds:
            require(guild in data.GUILDS, f"{name}: unknown guild {guild!r}")
            require(data.guild_item_name(guild) in registry, f"{name}: no item for guild {guild!r}")
        for guild, step in spec.steps:
            require(guild in data.MAJOR_GUILDS, f"{name}: step rule on non-major guild {guild!r}")
            require(step in data.GUILD_STEPS, f"{name}: unknown step {step!r}")
        for item in data.rule_items(spec):
            require(item in registry, f"{name}: rule requires unregistered item {item!r}")

    return f"{len(rules)} rules, one per location, {len(kinds)} rule kinds"


def check_item_counts(data: ModuleType) -> str:
    content = len(data.content_item_names())
    # The Council chain: one copy for the Council and its first three, one per further councillor, one per
    # favour pack size (rows 86 and 109).
    expected_content = 1 + len(data.COUNCILLOR_NAMES) - data.COUNCIL_OPENING + len(data.COUNCIL_PACK_STEPS)
    require(content == expected_content, f"content items: {content}, expected {expected_content}")
    order = data.council_order(random.Random(7))
    require(sorted(order) == sorted(data.COUNCILLOR_NAMES), "council_order must list every itemised councillor once")
    needed = data.council_copies(order)
    require(needed[data.MECHANIC_COUNCIL] == 1, "the Council comes with the first Progressive Council")
    require(max(needed.values()) == data.COUNCIL_COPIES, "the last councillor needs every Progressive Council copy")
    require(
        sorted(needed[data.councillor_item_name(name)] for name in order[: data.COUNCIL_OPENING]) == [1] * data.COUNCIL_OPENING,
        "the first three councillors come with the Council",
    )
    copies = [needed[data.councillor_item_name(name)] for name in order]
    require(not set(copies) & set(data.COUNCIL_PACK_STEPS), "a favour pack copy must not also bring a councillor")
    big_pack = data.COUNCIL_PACK_STEPS[-1]
    require(sum(copy < big_pack for copy in copies) == 6, "Big favour packs come right after the sixth councillor")
    filler = TOTAL_ITEMS - data.FIXED_ITEM_COUNT - content
    require(filler >= 0, f"fixed {data.FIXED_ITEM_COUNT} + content {content} exceed the location count {TOTAL_ITEMS}")
    council = tuple(name.split(".", 1)[1] for name in data.LOCATION_ORDER if name.startswith(data.COUNCIL_TIER_PREFIX))
    require(council == data.ALL_COUNCILLORS, "Council.<Name> locations must list ALL_COUNCILLORS in order")
    require(
        not set(data.EARNED_COUNCILLORS) & set(data.COUNCILLOR_NAMES),
        "the Wizard and the Spymaster are earned, never items or seeded",
    )
    return f"{data.FIXED_ITEM_COUNT} fixed + {content} content + {filler} filler = {TOTAL_ITEMS}"


def check_item_pools(data: ModuleType) -> str:
    registry = data.build_item_registry()
    seeded_triples = list(itertools.combinations(data.MAJOR_GUILDS, data.SEEDED_GUILD_COUNT))
    require(len(seeded_triples) == 35, "expected 35 three-guild starting combinations")
    councillor_triples = list(
        itertools.combinations(data.COUNCILLOR_NAMES, data.SEEDED_COUNCILLOR_COUNT)
    )

    pools = 0
    combinations = 0
    for goal, pairs_required in itertools.product(GOALS, PAIRS_REQUIRED_CHOICES):
        combinations += 1
        for index, seeded in enumerate(seeded_triples):
            # Councillor seeding is orthogonal to guild seeding; rotate through triples.
            councillors = councillor_triples[index % len(councillor_triples)]
            pool = data.item_pool(seeded, councillors, random.Random(index))
            pools += 1
            context = f"{goal}/{pairs_required}/{'-'.join(seeded)}"
            require(len(pool) == TOTAL_ITEMS, f"{context}: {len(pool)} items, expected {TOTAL_ITEMS}")
            require(
                sum(name == data.RANK_UP_ITEM for name in pool) == data.RANK_UP_COPIES,
                f"{context}: expected {data.RANK_UP_COPIES} Rank Up items",
            )

            # Every major guild ships one progressive item per step; a seeded guild already has the
            # first step (the guild itself), so it ships one copy fewer (DESIGN.md 13, row 49).
            for guild in data.GUILDS:
                expected = data.guild_copies(guild, guild in seeded)
                found = sum(name == data.guild_item_name(guild) for name in pool)
                require(found == expected, f"{context}: {guild}: {found} copies, expected {expected}")
            neutral = sum(name == data.NEUTRAL_ITEM for name in pool)
            require(neutral == len(data.NEUTRAL_STEPS), f"{context}: {neutral} Neutral copies")

            missing = set(pool) - set(registry)
            require(not missing, f"{context}: unregistered item names {sorted(missing)}")

            require(
                not set(data.COUNCILLOR_ITEMS) & set(pool) and data.MECHANIC_COUNCIL not in pool,
                f"{context}: councillors and the Council come only through the Progressive Council (row 86)",
            )
            council = sum(name == data.COUNCIL_ITEM for name in pool)
            require(
                council >= data.COUNCIL_COPIES,
                f"{context}: {council} Progressive Council copies; need the {data.COUNCIL_COPIES}-copy unlock chain",
            )
            require(
                "Council Favour" not in pool,
                f"{context}: literal Council Favour items are retired in favour of extra Progressive Council copies (row 148)",
            )
            paints = sum(name == data.PAINTS_ITEM for name in pool)
            require(
                paints >= data.PAINT_UNLOCK_COPIES,
                f"{context}: {paints} Progressive Paints copies; need the {data.PAINT_UNLOCK_COPIES}-copy unlock chain",
            )
            require(
                "Mechanic.BasicPaints" not in pool and "Mechanic.AdvancedPaints" not in pool,
                f"{context}: literal paint mechanics are retired in favour of Progressive Paints (row 149)",
            )

            # Every seed ships every mechanic (DESIGN.md 13, row 23), so none is ever free.
            missing_mechanics = sorted(set(data.SHIPPED_MECHANIC_ITEMS) - set(pool))
            require(not missing_mechanics, f"{context}: mechanics missing from the pool {missing_mechanics}")
            require(not data.free_mechanics(pool), f"{context}: free mechanics should be empty")

    require(combinations == 6, f"expected 6 option combinations, checked {combinations}")
    return (
        f"{combinations}/6 option combinations x {len(seeded_triples)}/35 seeded triples"
        f" -> {TOTAL_ITEMS} items ({pools} pools)"
    )


def check_registries(data: ModuleType) -> str:
    items = data.build_item_registry()
    locations = data.build_location_registry()
    require(len(set(items)) == len(items), "duplicate item name")
    require(len(set(items.values())) == len(items), "duplicate item id")
    require(len(set(locations.values())) == len(locations), "duplicate location id")
    require(
        all(isinstance(code, int) and code > 0 for code in items.values()),
        "item ids must be positive ints",
    )
    require(
        all(isinstance(code, int) and code > 0 for code in locations.values()),
        "location ids must be positive ints",
    )
    return f"{len(items)} item names, {len(locations)} location ids, all unique"


def check_no_numeric_game_ids(data: ModuleType, strict: bool = True) -> str:
    """The game's content enum values are sparse and unstable, so they must not be used."""
    names = tuple(data.build_item_registry()) + tuple(data.build_location_registry())
    non_string = [name for name in names if not isinstance(name, str)]
    require(not non_string, f"non-string identifiers: {non_string}")
    numeric_names = [name for name in names if not _ANY_LETTER.search(name)]
    require(not numeric_names, f"identifiers without a name component: {numeric_names}")

    require(all(isinstance(guild, str) for guild in data.GUILDS), "guild ids must be strings")
    require(
        all(isinstance(guild, str) for guild in data.MAJOR_GUILDS + data.MINOR_GUILDS),
        "guild ids must be strings",
    )

    if strict:
        for path in sorted(PACKAGE_DIR.glob("*.py")):
            source = path.read_text(encoding="utf-8")
            match = _NUMERIC_ENUM_ASSIGNMENT.search(source)
            require(match is None, f"{path.name}: maps a game enum to a numeric id ({match})")
    return "0 numeric game ids in identifiers or code"


def main() -> int:
    data = load_data_module()
    print("Combolands world validation")

    try:
        results = (
            ("locations", check_locations(data)),
            ("rules", check_rules(data)),
            ("item counts", check_item_counts(data)),
            ("item pools", check_item_pools(data)),
            ("registries", check_registries(data)),
            ("game ids", check_no_numeric_game_ids(data)),
        )
    except ValidationError as error:
        print(f"\nFAILED: {error}")
        return 1

    for label, summary in results:
        print(f"  {label:<12} {summary}")
    print("\nOK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
