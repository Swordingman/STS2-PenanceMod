using System.Collections.Generic;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace PenanceMod.PenanceModCode.Powers;

public class IroncladDoctrinePower : CustomPowerModel
{
    internal const int BarrierPerCopy = 8;
    private const int BaseHealAmount = 3;

    public override PowerType Type =>
        PowerType.Buff;

    public override PowerStackType StackType =>
        PowerStackType.Counter;

    public override string? CustomPackedIconPath =>
        $"res://PenanceMod/images/powers/{nameof(IroncladDoctrinePower)}.png";

    public override string? CustomBigIconPath =>
        $"res://PenanceMod/images/powers/large/{nameof(IroncladDoctrinePower)}.png";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new IntVar(
            "HealAmount",
            BaseHealAmount)
    ];

    private IntVar HealAmountVar =>
        (IntVar)DynamicVars["HealAmount"];

    // 层数显示的是屏障总消耗，每 8 点对应一份治疗。
    public int HealAmount => Amount / BarrierPerCopy * BaseHealAmount;

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext,
        PowerModel power,
        decimal amount,
        Creature? applier,
        CardModel? cardSource)
    {
        if (!ReferenceEquals(power, this))
            return Task.CompletedTask;

        HealAmountVar.BaseValue = HealAmount;
        InvokeDisplayAmountChanged();

        return Task.CompletedTask;
    }

    public override async Task AfterPlayerTurnStart(
        PlayerChoiceContext choiceContext,
        Player player)
    {
        if (Owner != player.Creature)
            return;

        BarrierPower? barrier =
            Owner.GetPower<BarrierPower>();

        int heal = HealAmount;
        if (heal <= 0 || barrier == null || barrier.Amount < Amount)
            return;

        Flash();

        int remainingBarrier =
            barrier.Amount - Amount;

        if (remainingBarrier <= 0)
        {
            barrier.SetAmount(0);
            await PowerCmd.Remove(barrier);
        }
        else
        {
            barrier.SetAmount(
                remainingBarrier);
        }

        await CreatureCmd.Heal(
            Owner,
            heal,
            true);
    }
}
