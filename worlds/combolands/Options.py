"""Options for the Combolands world (DESIGN.md 14).

No DeathLink and no ruins: both are out of scope for v1 (DESIGN.md 10, 17).
"""

from dataclasses import dataclass

from Options import Choice, PerGameCommonOptions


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


class ItemBias(Choice):
    """How the 68 non-fixed item slots are split between content and system unlocks.

    One fixed location list, three item-pool presets, so logic is identical across
    biases and only the pool varies (DESIGN.md 7).
    """

    display_name = "Item Bias"
    option_content = 0
    option_balanced = 1
    option_systemic = 2
    default = option_balanced


@dataclass
class CombolandsOptions(PerGameCommonOptions):
    goal: Goal
    pairs_required: PairsRequired
    item_bias: ItemBias
