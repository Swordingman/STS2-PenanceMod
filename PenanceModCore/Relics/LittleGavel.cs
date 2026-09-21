using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.RelicPools;
using MegaCrit.Sts2.Core.ValueProps;
using PenanceMod.PenanceModCode.Powers;

namespace PenanceMod.PenanceModCode.Relics;

[Pool(typeof(SharedRelicPool))]
public class LittleGavel : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Uncommon;

    // 非常关键：
    // CustomRelicModel 不会自动开启战斗 Hook。
    public override bool ShouldReceiveCombatHooks => true;

    public override string PackedIconPath =>
        $"res://PenanceMod/images/relics/large/{nameof(LittleGavel)}.png";

    protected override string PackedIconOutlinePath =>
        $"res://PenanceMod/images/relics/large/{nameof(LittleGavel)}.png";

    protected override string BigIconPath =>
        $"res://PenanceMod/images/relics/large/{nameof(LittleGavel)}.png";

    // 本次受到伤害前拥有的格挡。
    //
    // 例如：
    // 当前 5 格挡，敌人打 18。
    // 这里记录 5。
    //
    // 如果之后真的发生破盾，则获得 5 屏障。
    private int _blockBeforeDamage;

    // 防止回合结束清格挡、LoseBlock 等非伤害行为
    // 使用之前留下的缓存错误触发小法锤。
    private bool _waitingForDamageBlockBreak;

    // =========================================================
    // 伤害开始前：记录当前格挡
    // =========================================================
    public override Task BeforeDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        decimal amount,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (Owner?.Creature != target)
            return Task.CompletedTask;

        _blockBeforeDamage = target.Block;
        _waitingForDamageBlockBreak = _blockBeforeDamage > 0;

        return Task.CompletedTask;
    }

    // =========================================================
    // 格挡被伤害击碎
    //
    // 0.108 正式版：
    // AfterBlockBroken(Creature creature)
    //
    // 0.109+ Beta：
    // AfterBlockBroken(
    //     PlayerChoiceContext choiceContext,
    //     Creature target,
    //     Creature? breaker)
    // =========================================================

#if STS2_BETA

    public override async Task AfterBlockBroken(
        PlayerChoiceContext choiceContext,
        Creature target,
        Creature? breaker)
    {
        if (Owner?.Creature != target)
            return;

        await TriggerLittleGavel(choiceContext, target);
    }

#else

    public override async Task AfterBlockBroken(Creature creature)
    {
        if (Owner?.Creature != creature)
            return;

        await TriggerLittleGavel(
            new ThrowingPlayerChoiceContext(),
            creature);
    }

#endif

    // =========================================================
    // 实际发动小法锤
    // =========================================================
    private async Task TriggerLittleGavel(
        PlayerChoiceContext choiceContext,
        Creature creature)
    {
        if (!_waitingForDamageBlockBreak)
            return;

        int brokenBlockAmount = _blockBeforeDamage;

        // 一定先清掉。
        // PowerCmd.Apply 本身还可能产生新的 Hook 调用。
        ClearPendingBlockBreak();

        if (brokenBlockAmount <= 0)
            return;

        Flash();

        await PowerCmd.Apply<BarrierPower>(
            choiceContext,
            creature,
            brokenBlockAmount,
            creature,
            null);
    }

    // =========================================================
    // 本次伤害结束
    //
    // 如果没有破盾，就把缓存清掉。
    // =========================================================
    public override Task AfterDamageReceived(
        PlayerChoiceContext choiceContext,
        Creature target,
        DamageResult result,
        ValueProp props,
        Creature? dealer,
        CardModel? cardSource)
    {
        if (Owner?.Creature == target)
            ClearPendingBlockBreak();

        return Task.CompletedTask;
    }

    private void ClearPendingBlockBreak()
    {
        _blockBeforeDamage = 0;
        _waitingForDamageBlockBreak = false;
    }
}