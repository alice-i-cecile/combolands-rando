"""Options for the Combolands world (DESIGN.md 14).

No DeathLink and no ruins: both are out of scope for v1 (DESIGN.md 10, 17).
"""

from dataclasses import dataclass

from Options import Choice, PerGameCommonOptions, Range, Toggle


class Goal(Choice):
    """What a winning seed has to satisfy.

    Both goals are compound (DESIGN.md 4):
    ``rank10`` wins a run at rank 10, ``pairs`` wins the chosen number of pairs *and*
    a run at rank 10.
    """

    display_name = "Goal"
    option_rank10 = 0
    option_pairs = 1
    default = option_pairs


class PairsRequired(Choice):
    """How many distinct faction pairs the ``pairs`` goal needs.

    Absolute, not a percentage.  All 21 pair checks always exist; the surplus ones are
    optional (DESIGN.md 11.7).
    """

    display_name = "Pairs Required"
    option_5 = 5
    option_10 = 10
    option_21 = 21
    default = option_21


class ShuffleBuildingTiers(Toggle):
    """Shuffle which tier each building unlocks in, within its own faction.

    A faction's starting buildings join the deal: every tier, and the set that comes with the faction
    itself, keeps its usual number of buildings, so rare late buildings may come with the faction and
    familiar starters may arrive late. The four Temple wings always unlock together.
    """

    display_name = "Shuffle Building Tiers"


class CouncilRumours(Choice):
    """How often the Council reveals a rumour: an in-game hint naming where one of your items is.

    Rumours point at items you are still missing, the ones you can use soonest first; there is one for
    every real item you have not found, so they last the whole seed. Rumour gifts each reveal one.

    off: no rumours, and no Rumour gifts.
    sparse: a completed hard request reveals one.
    normal: a medium request reveals one, a hard request two. Easy requests reveal none.
    generous: every completed request reveals one, a hard request two.
    """

    display_name = "Council Rumours"
    option_off = 0
    option_sparse = 1
    option_normal = 2
    option_generous = 3
    default = 2


@dataclass
class CombolandsOptions(PerGameCommonOptions):
    goal: Goal
    pairs_required: PairsRequired
    shuffle_building_tiers: ShuffleBuildingTiers
    council_rumours: CouncilRumours
