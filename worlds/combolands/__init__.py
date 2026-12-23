"""Combolands: an Archipelago unlock randomizer.

Archipelago items are *grants* that unlock content: ranks, guilds, buildings,
heirlooms, councillors, mechanics and slots.  Checks are one-shot campaign
milestones: winning runs with a guild pair, at a rank, through the city-size ladder,
plus council quest types, shop caches and the endless milestone.

The draft itself keeps working exactly as vanilla; Archipelago only decides what is
in the pool and how hard the game gets (DESIGN.md 1).
"""

from __future__ import annotations

from collections import Counter
from typing import Any, Mapping

from worlds.AutoWorld import World

from . import Items, Locations, Regions, Rules, data
from .Options import CombolandsOptions, Goal


class CombolandsWorld(World):
    """Combolands is a 30-minute run-based citybuilder with meta-progression.

    Archipelago takes ownership of that progression: ranks and guilds are the
    critical path, and everything else widens the content pool.
    """

    game = data.GAME_NAME
    options_dataclass = CombolandsOptions
    options: CombolandsOptions

    item_name_to_id = Items.ITEM_NAME_TO_ID
    item_name_groups = {name: {data.display_item(item) for item in items} for name, items in data.ITEM_NAME_GROUPS.items()}
    location_name_to_id = Locations.LOCATION_NAME_TO_ID

    # Access rules and the completion condition call can_reach on locations, so the
    # reachability sweep has to re-evaluate them rather than rely on indirect conditions.
    explicit_indirect_conditions = False

    seeded_guilds: tuple[str, ...]
    """The three major guilds unlocked from the start of this seed."""

    seeded_councillors: tuple[str, ...]
    council_order: tuple[str, ...]
    """The three councillors unlocked from the start of this seed (bare names)."""

    building_tier_seed: int
    """Seed for the client's building-tier shuffle; 0 when the option is off."""

    pool_names: tuple[str, ...]
    """This seed's item pool by name; rules drop requirements on items it lacks."""

    required_pairs: tuple[str, ...]
    """The pair locations the ``pairs`` goal requires; empty for ``rank10``."""

    def generate_early(self) -> None:
        chosen = frozenset(self.random.sample(data.MAJOR_GUILDS, data.SEEDED_GUILD_COUNT))
        self.seeded_guilds = tuple(guild for guild in data.MAJOR_GUILDS if guild in chosen)

        # No councillor starts unlocked: the Council and all of them come as one chain (row 86).
        self.seeded_councillors = ()
        self.council_order = data.council_order(self.random)
        self.pool_names = data.item_pool(
            self.seeded_guilds, self.council_order[: data.COUNCIL_OPENING], self.random, rumours=self.options.council_rumours.value > 0
        )

        self.building_tier_seed = (
            self.random.randint(1, 2**31 - 1) if self.options.shuffle_building_tiers else 0
        )

        # The chain's first copy is the Council itself, and 31 checks wait on it, so ask the fill
        # for an early spot (DESIGN.md 13, rows 54, 86).
        self.multiworld.early_items[self.player][data.COUNCIL_ITEM] = 1
        # Paints are hard to unlock when both pieces land late; seed one Progressive Paints copy
        # early so Basic Paints opens first (row 149).
        self.multiworld.early_items[self.player][data.PAINTS_ITEM] = 1

        if self.options.goal.value == Goal.option_pairs:
            pair_count = self.options.pairs_required.value
            self.required_pairs = tuple(self.random.sample(data.PAIR_LOCATIONS, pair_count))
        else:
            self.required_pairs = ()

    def create_regions(self) -> None:
        Regions.create_regions(self)
        Locations.create_all_locations(self)

    def create_items(self) -> None:
        Items.create_all_items(self)

    def set_rules(self) -> None:
        Rules.set_rules(self)
        Rules.set_completion_condition(self)

    def create_item(self, name: str) -> Items.CombolandsItem:
        return Items.create_item(self, name)

    def get_filler_item_name(self) -> str:
        return Items.filler_item_name(self)

    def fill_slot_data(self) -> Mapping[str, Any]:
        return {
            "protocol": data.PROTOCOL_VERSION,
            "game_build": data.GAME_BUILD,
            "seeded_guilds": list(self.seeded_guilds),
            "seeded_councillors": list(self.seeded_councillors),
            # The order councillors join through the Progressive Council (row 86).
            "council_order": list(self.council_order),
            # Which copies of that chain are favour packs instead of a councillor (row 109).
            "council_pack_steps": list(data.COUNCIL_PACK_STEPS),
            # Unlock-chain length: later Progressive Council copies bank Council Votes (row 148).
            "council_chain_copies": data.COUNCIL_COPIES,
            # Unlock-chain length: later Progressive Paints copies bank Free Paint gifts (row 149).
            "paint_unlock_copies": data.PAINT_UNLOCK_COPIES,
            # Later Progressive Rewind copies bank Extra Week gifts (row 169).
            "rewind_unlock_copies": data.REWIND_UNLOCK_COPIES,
            "required_pairs": list(self.required_pairs),
            "goal": self.options.goal.current_key,
            "rank_ups_required": data.RANK_UP_COUNT,
            "free_mechanics": list(data.free_mechanics(self.pool_names)),
            # What each copy of a progressive guild item unlocks, in order (DESIGN.md 13, row 49).
            "guild_steps": {"major": list(data.GUILD_STEPS), "neutral": list(data.NEUTRAL_STEPS)},
            # 0 = vanilla tiers; otherwise the seed for the client's redeal (DESIGN.md 13, row 57).
            "building_tier_seed": self.building_tier_seed,
            # Every item this slot can receive, with counts, for the client's item tracker.
            "item_pool": dict(Counter(self.pool_names)),
            # In-game hints, revealed one at a time by the client (DESIGN.md 13, row 77).
            "rumours": self.council_rumours(),
            "rumour_rate": self.options.council_rumours.current_key,
            # Claimed bank gifts come back every this many wins (row 89).
            "bank_recharge_wins": data.BANK_RECHARGE_WINS,
            # Active check counts (row 152).
            "shop_cache_count": data.SHOP_CACHE_COUNT,
            "council_reward_count": data.COUNCIL_REWARD_COUNT,
            # Internal -> readable item and location names, for the client's network edge (row 88).
            "display_names": data.display_names(),
        }

    def council_rumours(self) -> list[dict[str, Any]]:
        """Where this player's real items are, in reveal order: progression first, earliest sphere first
        (each item name once before any repeats), then everything else, shuffled. Every real item is
        listed, so rumours never run out before the seed does (row 96); gifts are left out. The client
        skips entries that have gone stale (item found, location checked or already hinted)."""
        if self.options.council_rumours.value == 0:
            return []
        gifts = frozenset(data.display_item(name) for name in data.FILLER_WEIGHTS)
        gifts |= {data.display_item(data.COUNCIL_ITEM)}
        mine = [
            location
            for location in self.multiworld.get_filled_locations()
            if location.item is not None
            and location.item.player == self.player
            and location.item.code is not None
            and location.address is not None
            # A progressive mechanic's first copy is its unlock (progression); later copies are gifts.
            # Starting weeks are filler but still real items (row 169).
            and (
                location.item.advancement
                or getattr(location.item, "starting_week", False)
                or location.item.name not in gifts
            )
        ]
        sphere_of: dict[Any, int] = {}
        for index, sphere in enumerate(self.multiworld.get_spheres()):
            for location in sphere:
                sphere_of.setdefault(location, index)
        self.random.shuffle(mine)
        progression = sorted(
            (location for location in mine if location.item.advancement),
            key=lambda location: sphere_of.get(location, len(sphere_of)),
        )
        others = [location for location in mine if not location.item.advancement]

        ordered: list[Any] = []
        for group in (progression, others):
            seen: set[str] = set()
            firsts = [location for location in group if not (location.item.name in seen or seen.add(location.item.name))]
            ordered += firsts + [location for location in group if location not in firsts]
        return [
            {
                "player": location.player,
                "location": location.address,
                "item": location.item.name,
                "where": location.name,
                "finder": self.multiworld.get_player_name(location.player),
            }
            for location in ordered
        ]


# Module-level alias kept for the pre-0.5 world discovery convention.
world = CombolandsWorld
