using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using PenanceMod.PenanceModCode.Character;
using PenanceMod.PenanceModCode.Powers;

namespace PenanceMod.PenanceModCode.Relics;

[Pool(typeof(PenanceModRelicPool))]
public class JudgementTrigger : CustomRelicModel
{
    private const string AbilityIcon = "res://PenanceMod/images/powers/large/JudgementPower.png";

    private int _storedJudgement;
    private AttackCommand? _chargedAttack;

    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => AbilityIcon;
    protected override string PackedIconOutlinePath => AbilityIcon;
    protected override string BigIconPath => AbilityIcon;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<JudgementPower>()];

    public override bool ShowCounter => _storedJudgement > 0;
    public override int DisplayAmount => _storedJudgement;

    internal async Task StoreJudgement(PlayerChoiceContext choiceContext, JudgementPower judgement)
    {
        int before = judgement.Amount;
        if (before <= 0) return;

        int cost = (int)Math.Ceiling(before * 0.1m);
        int remaining = await PowerCmd.ModifyAmount(choiceContext, judgement, -cost, Owner.Creature, null);
        int spent = before - Math.Max(0, remaining);
        if (spent <= 0) return;

        _storedJudgement += spent;
        InvokeDisplayAmountChanged();
        Flash();
    }

    public override Task BeforeAttack(AttackCommand command)
    {
        if (_storedJudgement > 0 && _chargedAttack == null && command.Attacker == Owner.Creature &&
            command.DamageProps.IsPoweredAttack() && command.ModelSource is null or CardModel)
            _chargedAttack = command;

        return Task.CompletedTask;
    }

    public override decimal ModifyDamageAdditive(
        Creature? target, decimal damage, ValueProp props, Creature? dealer, CardModel? cardSource
        , CardPlay? cardPlay
    )
    {
        if (_storedJudgement == 0 || dealer != Owner.Creature || !props.IsPoweredAttack()) return 0m;
        if (_chargedAttack != null && cardSource != null && _chargedAttack.ModelSource != cardSource) return 0m;

        return _storedJudgement;
    }

    public override Task AfterAttack(PlayerChoiceContext choiceContext, AttackCommand command)
    {
        if (_chargedAttack == command)
        {
            ClearCharge();
            Flash();
        }

        return Task.CompletedTask;
    }

    public override Task AfterCombatEnd(CombatRoom room)
    {
        ClearCharge();
        return Task.CompletedTask;
    }

    private void ClearCharge()
    {
        _chargedAttack = null;
        if (_storedJudgement == 0) return;

        _storedJudgement = 0;
        InvokeDisplayAmountChanged();
    }
}
