using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using System.Linq;
using PenanceMod.PenanceModCode.Powers;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using PenanceMod.PenanceModCode.Extensions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Vfx;
using MegaCrit.Sts2.Core.Localization;
using PenanceMod.Scripts.Utils;
using PenanceMod.PenanceModCode.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Context;

namespace PenanceMod.Scripts.Cards;

public abstract class PenanceBaseCard : CustomCardModel
{
    // 自动获取卡图路径
    public override string PortraitPath => $"res://PenanceMod/images/cards/{GetType().Name}.png";

    public string WolfCurseSfx => "res://PenanceMod/scenes/audio/trigger_wolfcurse.wav";
    public string OWWWWWW => "res://PenanceMod/scenes/audio/OWWWW.wav";

    public PenanceBaseCard(int energyCost, CardType type, CardRarity rarity, TargetType targetType, bool shouldShowInCardLibrary) 
        : base(energyCost, type, rarity, targetType, shouldShowInCardLibrary)
    {
    }

    // ==========================================
    // 常用工具方法 (Utility Methods)
    // ==========================================

    /// <summary>
    /// 判断目标生物是否处于半血或以下状态
    /// </summary>
    protected bool IsHalfHealth(Creature creature)
    {
        // 提示：如果在你的 IDE 中报错，请将 CurrentHealth / MaxHealth 替换为代码提示中的正确属性（例如 HpCurrent 等）
        return creature.CurrentHp <= (creature.MaxHp / 2f);
    }

    /// <summary>
    /// 获取当前玩家本回合打出的卡牌数量
    /// </summary>
    protected int GetCardsPlayedThisTurn()
    {
        if (Owner == null || CombatState == null) return 0;

        return CombatManager.Instance.History.CardPlaysStarted
            .Count(entry => 
                entry.HappenedThisTurn(CombatState) &&
                entry.CardPlay.Card.Owner == Owner); 
    }

    /// <summary>
    /// 快捷施加“屏障” (Barrier)
    /// </summary>
    protected async Task ApplyBarrier(Creature target, int amount)
    {
        if (amount <= 0) return;
        await PowerCmd.Apply<BarrierPower>(new ThrowingPlayerChoiceContext(), target, amount, Owner.Creature, this);
    }

    /// <summary>
    /// 快捷施加“审判” (Judgement)
    /// </summary>
    protected async Task ApplyJudgement(Creature target, int amount)
    {
        if (amount <= 0) return;
        await PowerCmd.Apply<JudgementPower>(new ThrowingPlayerChoiceContext(), target, amount, Owner.Creature, this);
    }

        /// <summary>
    /// 快捷施加“荆棘环身” (ThornAura)
    /// </summary>
    protected async Task ApplyThornAura(Creature target, int amount)
    {
        if (amount <= 0) return;
        await PowerCmd.Apply<ThornAuraPower>(new ThrowingPlayerChoiceContext(), target, amount, Owner.Creature, this);
    }

    // ==========================================
    // 狼群诅咒相关逻辑 (Wolf Curse Logic)
    // ==========================================

    /// <summary>
    /// 定义每回合狼群诅咒的自动触发上限
    /// 可以将其设为 virtual，以便部分特殊卡牌或遗物在未来可以修改这个上限
    /// </summary>
    protected virtual int MaxWolfCursesPerTurn => 20;

    /// <summary>
    /// 获取本回合已经打出的狼群诅咒数量
    /// </summary>
    protected int GetWolfCursesTriggeredThisTurn()
    {
        if (Owner == null || CombatState == null) return 0;

        return CombatManager.Instance.History.CardPlaysStarted
            .Count(entry => 
                entry.HappenedThisTurn(CombatState) &&
                entry.CardPlay.Card.Owner == Owner &&
                entry.CardPlay.Card.Tags.Contains(PenanceCardTags.CurseOfWolves));
    }

    /// <summary>
    /// 触发狼群自动打出逻辑 (附带上限检测)
    /// </summary>
    protected async Task TriggerWolfAutoplay(PlayerChoiceContext choiceContext, CardModel card, Creature? target = null)
    {
        if (card == null || card.Owner == null || card.Owner.Creature == null || CombatState == null) return;
        if (CombatManager.Instance.IsOverOrEnding || card.Owner.Creature.IsDead) return;

        var player = card.Owner.Creature.Player;
        if (player != null)
        {
            var chapterRelic = player.GetRelic<ChapterOfPenance>();
            
            // 🌟 挑战 4：狼群诅咒 - 自动释放时消耗 1 点能量
            if (chapterRelic != null && chapterRelic.HasChallenge(4))
            {
                await PlayerCmd.LoseEnergy(1, player);
            }
        }

        await CreatureCmd.TriggerAnim(card.Owner.Creature, "Cast", 0.2f);

        var carnivalPower = card.Owner.Creature.GetPower<CarnivalMomentPower>();
        if (carnivalPower != null)
        {
            string wolfSfx = Rng.Chaotic.NextInt(100) == 0 ? OWWWWWW : WolfCurseSfx;

            await AudioManager.PlayCustomSfx(wolfSfx);
            if (PenanceConfig.EnableWolfCurseSpeak)
            {
                string audioPath = PenanceConfig.CharacterVoice switch
                {
                    VoiceLanguage.EN => "res://PenanceMod/scenes/audio/carnivalmoment_en.wav",
                    VoiceLanguage.JP => "res://PenanceMod/scenes/audio/carnivalmoment_jp.wav",
                    VoiceLanguage.KR => "res://PenanceMod/scenes/audio/carnivalmoment_kr.wav",
                    VoiceLanguage.IT => "res://PenanceMod/scenes/audio/carnivalmoment_it.wav",
                    _ => "res://PenanceMod/scenes/audio/carnivalmoment_cn.wav",
                };     
                await AudioManager.PlayCustomSfx(audioPath);       
            }
            await CardCmd.Exhaust(choiceContext, card);
            await carnivalPower.TriggerCarnivalEffect(choiceContext, CombatState);
            return;
        }

        int triggeredCount = GetWolfCursesTriggeredThisTurn();
        if (triggeredCount >= MaxWolfCursesPerTurn)
        {
            await CarnivalVfxHelper.PlayCarnivalMomentVfx(choiceContext, CombatState, card.Owner.Creature);
            await PowerCmd.Apply<CarnivalMomentPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);
            carnivalPower = card.Owner.Creature.GetPower<CarnivalMomentPower>();
            
            if (carnivalPower != null)
            {
                await CardCmd.Exhaust(choiceContext, card);
                await carnivalPower.TriggerCarnivalEffect(choiceContext, CombatState);
            }
            return;
        }

        await CardCmd.AutoPlay(
            choiceContext,
            card,
            target
        );
    }

    /// <summary>
    /// 狐狸专用自动释放。
    /// 与普通狼群诅咒不同，狐狸通过真正的 PlayCardAction 进入同步队列，
    /// 从而让结束回合发生在正常的出牌 Action 内。
    /// </summary>
    protected async Task<bool> TriggerForFox(PlayerChoiceContext choiceContext, CardModel card, Creature? target = null)
    {
        if (card == null || card.Owner == null || card.Owner.Creature == null || CombatState == null) return false;
        if (CombatManager.Instance.IsOverOrEnding || card.Owner.Creature.IsDead ||
            card.Pile?.Type != PileType.Hand ||
            CombatManager.Instance.IsPlayerReadyToEndTurn(card.Owner)) return false;

        var player = card.Owner.Creature.Player;
        if (player != null)
        {
            var chapterRelic = player.GetRelic<ChapterOfPenance>();

            // 挑战 4：狼群诅咒自动释放时额外消耗 1 点能量。
            if (chapterRelic != null && chapterRelic.HasChallenge(4))
                await PlayerCmd.LoseEnergy(1, player);
        }

        await CreatureCmd.TriggerAnim(card.Owner.Creature, "Cast", 0.2f);

        var carnivalPower = card.Owner.Creature.GetPower<CarnivalMomentPower>();
        if (carnivalPower != null)
        {
            string wolfSfx = Rng.Chaotic.NextInt(100) == 0 ? OWWWWWW : WolfCurseSfx;

            await AudioManager.PlayCustomSfx(wolfSfx);

            if (PenanceConfig.EnableWolfCurseSpeak)
            {
                string audioPath = PenanceConfig.CharacterVoice switch
                {
                    VoiceLanguage.EN => "res://PenanceMod/scenes/audio/carnivalmoment_en.wav",
                    VoiceLanguage.JP => "res://PenanceMod/scenes/audio/carnivalmoment_jp.wav",
                    VoiceLanguage.KR => "res://PenanceMod/scenes/audio/carnivalmoment_kr.wav",
                    VoiceLanguage.IT => "res://PenanceMod/scenes/audio/carnivalmoment_it.wav",
                    _ => "res://PenanceMod/scenes/audio/carnivalmoment_cn.wav",
                };

                await AudioManager.PlayCustomSfx(audioPath);
            }

            await CardCmd.Exhaust(choiceContext, card);
            await carnivalPower.TriggerCarnivalEffect(choiceContext, CombatState);
            return false;
        }

        int triggeredCount = GetWolfCursesTriggeredThisTurn();
        if (triggeredCount >= MaxWolfCursesPerTurn)
        {
            await CarnivalVfxHelper.PlayCarnivalMomentVfx(choiceContext, CombatState, card.Owner.Creature);
            await PowerCmd.Apply<CarnivalMomentPower>(choiceContext, Owner.Creature, 1, Owner.Creature, this);

            carnivalPower = card.Owner.Creature.GetPower<CarnivalMomentPower>();
            if (carnivalPower != null)
            {
                await CardCmd.Exhaust(choiceContext, card);
                await carnivalPower.TriggerCarnivalEffect(choiceContext, CombatState);
            }

            return false;
        }

        // 前面的动画/效果会让出执行权，排队前再次确认卡牌和回合仍然有效。
        if (CombatManager.Instance.IsOverOrEnding || card.Owner.Creature.IsDead ||
            card.Pile?.Type != PileType.Hand ||
            CombatManager.Instance.IsPlayerReadyToEndTurn(card.Owner)) return false;

        // 狐狸最关键的区别：
        // 不使用 CardCmd.AutoPlay，因为它会在当前 Draw Hook 内嵌套完成整次出牌。
        //
        // 改为真正 enqueue 一个 PlayCardAction，让狐狸和手动出牌走同一套 Action 生命周期。
        // 由于这是“自动释放”，先将这次出牌费用临时设为 0。
        card.EnergyCost.SetUntilPlayed(0);

        // PlayCardAction 属于玩家驱动的网络 Action，只由卡牌 Owner 的客户端请求一次。
        if (LocalContext.IsMe(card.Owner))
            RunManager.Instance.ActionQueueSynchronizer.RequestEnqueue(new PlayCardAction(card, target));

        // 所有客户端都保留本次预约，实际网络请求只由 Owner 发起。
        return true;
    }
}
