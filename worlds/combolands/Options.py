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


class CouncilRumours(Range):
    """How many Council rumours this seed holds: in-game hints, each naming where one of your items is.

    A rumour is revealed whenever you complete a council request, and by Rumour gifts. Rumours favour
    progression items you can use soonest, then anything else you are missing. 0 turns them off (and
    removes Rumour gifts from the filler).
    """

    display_name = "Council Rumours"
    range_start = 0
    range_end = 40
    default = 12


@dataclass
class CombolandsOptions(PerGameCommonOptions):
    goal: Goal
    pairs_required: PairsRequired
    shuffle_building_tiers: ShuffleBuildingTiers
    council_rumours: CouncilRumours
