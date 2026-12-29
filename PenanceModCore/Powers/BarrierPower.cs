using System;
using Godot;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Vfx.Utilities;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using PenanceMod.PenanceModCode.Relics;
using System.Linq;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Combat;
using PenanceMod.PenanceModCode.Scripts;
using PenanceMod.PenanceModCode.Extensions;
using PenanceMod.Scripts.Utils;

namespace PenanceMod.PenanceModCode.Powers;

public class BarrierPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    public override string? CustomPackedIconPath => $"res://PenanceMod/images/powers/{nameof(BarrierPower)}.png";
    public override string? CustomBigIconPath => $"res://PenanceMod/images/powers/large/{nameof(BarrierPower)}.png";

    private readonly HashSet<Creature> _pendingJudgementTargets = new();
    private bool _pendingBarrierBroken = false;

    // ModifyHpLostBeforeOstyLate 只能做纯计算。
    // UI / Forecast 也会调用这个钩子。只有实际伤害结算才提交吸收结果。
    private BarrierDamageResolver.Resolution? _pendingBarrierResolution;

    // 裁决可能跨玩家/跨 BarrierPower 实例产生嵌套伤害，所以重入锁必须按整场 CombatState 共享。
    // ConditionalWeakTable 会随 CombatState 回收，不会把上一场战斗的状态带到下一场。
    private sealed class JudgementResolutionState
    {
        public int Depth;
    }

    private static readonly ConditionalWeakTable<ICombatState, JudgementResolutionState> JudgementStates = new();

    private static JudgementResolutionState GetJudgementState(ICombatState combatState) =>
        JudgementStates.GetValue(combatState, static _ => new JudgementResolutionState());

    private bool IsResolvingJudgement
    {
        get
        {
            var combatState = Owner?.CombatState;
            return combatState != null && GetJudgementState(combatState).Depth > 0;
        }
    }

    // ==========================================
    // 阶段1：纯计算阶段
    // 可以被真实伤害和伤害预览安全地重复调用
    // ==========================================
    public override decimal ModifyHpLostBeforeOstyLate(
        Creature target, decimal amount, ValueProp props, Creature? dealer,
#if STS2_BETA
        CardModel? cardSource, DamagePreviewTiming timing)
#else
        CardModel? cardSource)
#endif
    {
        var owner = Owner;
        if (owner == null || target != owner)
            return amount;

        var resolution = BarrierDamageResolver.Calculate(
            owner,
            Amount,
            amount,
            props,
            dealer,
            IsResolvingJudgement);

#if STS2_BETA
        // v0.115 预览和实战共用计算入口。预览不能覆盖正在结算的伤害。
        if (timing != DamagePreviewTiming.None)
            return resolution.RemainingHpLoss;
#endif
        _pendingBarrierResolution = resolution.Absorbed ? resolution : null;

        return resolution.RemainingHpLoss;
    }

    // ==========================================
    // 阶段2：真实伤害提交阶段
    //
    // CreatureCmd.Damage 在 ModifyHpLostBeforeOsty 之后会调用这里。
    // 单纯的 UI Forecast 不应该走到这里，因此不会真的消耗屏障。
    // ==========================================
    public override Task AfterModifyingHpLostBeforeOsty()
    {
        if (_pendingBarrierResolution is not { } resolution)
            return Task.CompletedTask;

        // 先清缓存，避免下面任何同步/嵌套逻辑误用这次结果。
        _pendingBarrierResolution = null;

        var owner = Owner;
        if (owner == null)
            return Task.CompletedTask;

        if (resolution.BarrierConsumed > 0)
        {
            SetAmount(Math.Max(0, Amount - resolution.BarrierConsumed));
        }

        if (resolution.BarrierBroken)
        {
            _pendingBarrierBroken = true;
        }

        if (resolution.JudgementTarget != null)
        {
            _pendingJudgementTargets.Add(resolution.JudgementTarget);
        }

        PlayBarrierHitEffects(owner);
        return Task.CompletedTask;
    }

    private static void PlayBarrierHitEffects(Creature owner)
    {
        BarrierVfxController.PlayHit(owner);
        AudioManager.PlayGameSfx("event:/sfx/block_hit");

        Node? vfxContainer = owner.GetVfxContainer();
        if (vfxContainer != null)
        {
            vfxContainer.AddChildSafely(NBlockSparkVfx.Create(owner));
            vfxContainer.AddChildSafely(NDamageBlockedVfx.Create(owner));
        }

        NGame.Instance?.ScreenShake(ShakeStrength.Weak, ShakeDuration.Short);
    }

    // ==========================================
    // 阶段3：受击结算阶段
    // 处理破盾联动与裁决
    // ==========================================
    public override async Task AfterDamageReceived(
        PlayerChoiceContext choiceContext, Creature target, DamageResult result, ValueProp props,
        Creature? dealer, CardModel? cardSource)
    {
        var owner = Owner;
        if (owner == null || target != owner) return;

        if (_pendingBarrierBroken)
        {
            _pendingBarrierBroken = false;

            var wrath = owner.GetPower<SilenceWrathPower>();
            if (wrath != null) await wrath.OnBarrierBroken(choiceContext);
        }

        // 荆棘、Debuff 等虽然会正常扣屏障，但没有被登记为裁决目标，
        // 因此会在这里直接结束，不触发后续“屏障受到攻击”类裁决联动。
        if (dealer == null || !_pendingJudgementTargets.Remove(dealer)) return;

        var asceticism = owner.GetPower<AsceticismPower>();
        asceticism?.OnBarrierDamaged();

        var guardian = owner.GetPower<GuardianOfTheLawPower>();
        guardian?.OnBarrierDamaged();

        var silenceWrath = owner.GetPower<SilenceWrathPower>();
        if (silenceWrath != null) await silenceWrath.OnBarrierDamaged(choiceContext, dealer);

        await TriggerAllJudgementsAsync(dealer, choiceContext);
    }

    private async Task TriggerAllJudgementsAsync(Creature dealer, PlayerChoiceContext choiceContext)
    {
        var combatState = Owner?.CombatState;
        if (combatState == null || !dealer.IsAlive) return;

        var resolutionState = GetJudgementState(combatState);
        if (resolutionState.Depth > 0) return;

        resolutionState.Depth++;

        try
        {
            var playerCreatures = combatState.PlayerCreatures.ToArray();

            foreach (var playerCreature in playerCreatures)
            {
                if (!dealer.IsAlive) break;

                var judgement = playerCreature.GetPower<JudgementPower>();
                if (judgement == null || judgement.Amount <= 0) continue;

                choiceContext.PushModel(judgement);

                try
                {
                    await judgement.TriggerJudgementDamageAsync(dealer, choiceContext);
                }
                finally
                {
                    choiceContext.PopModel(judgement);
                    judgement.InvokeExecutionFinished();
                }
            }
        }
        finally
        {
            resolutionState.Depth--;
        }
    }

    public override Task AfterPowerAmountChanged(
        PlayerChoiceContext choiceContext, PowerModel power, decimal amount, Creature? applier, CardModel? cardSource) =>
        power == this ? ConvertOverflowToBlock() : Task.CompletedTask;

    internal async Task ConvertOverflowToBlock()
    {
        var owner = Owner;
        var chapterRelic = owner?.Player?.GetRelic<ChapterOfPenance>();
        if (owner == null || Amount <= owner.MaxHp || chapterRelic?.HasChallenge(PenanceChallenges.BarrierCap) != true) return;

        int overflow = Amount - owner.MaxHp;
        SetAmount(owner.MaxHp);
        chapterRelic.Flash();
        await CreatureCmd.GainBlock(owner, overflow, ValueProp.Unpowered, null);
    }

    public override Task BeforeSideTurnStart(
        PlayerChoiceContext choiceContext, CombatSide side, IReadOnlyList<Creature> participants, ICombatState combatState)
    {
        var owner = Owner;
        if (owner == null || side != owner.Side || !participants.Contains(owner) ||
            owner.Player?.PlayerCombatState is not { TurnNumber: > 1 } || Amount <= 0)
            return Task.CompletedTask;

        var chapterRelic = owner.Player.GetRelic<ChapterOfPenance>();
        if (chapterRelic?.HasChallenge(PenanceChallenges.HealingAndBarrierDecay) != true)
            return Task.CompletedTask;

        int remaining = (int)Math.Ceiling(Amount * 0.2m);
        if (remaining == Amount) return Task.CompletedTask;

        SetAmount(remaining);
        chapterRelic.Flash();
        return Task.CompletedTask;
    }
}
