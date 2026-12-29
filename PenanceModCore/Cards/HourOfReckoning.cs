using BaseLib.Abstracts;
using BaseLib.Utils;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using PenanceMod.PenanceModCode.Character;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace PenanceMod.Scripts.Cards;

[Pool(typeof(PenanceModCardPool))]
public class HourOfReckoning : PenanceBaseCard
{
    public HourOfReckoning() : base(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy, true)
    {
    }

    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Ethereal];

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new CalculationBaseVar(15m),
        new ExtraDamageVar(1m),
        new CalculatedDamageVar(ValueProp.Move)
            .WithMultiplier(static (card, _) => CombatHpLossPatch.GetTotal(card))
    ];

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (cardPlay.Target is not { } target)
            return;

        await DamageCmd.Attack(DynamicVars.CalculatedDamage)
            .FromCardCompatibility(this, cardPlay)
            .Targeting(target)
            .Execute(choiceContext);
    }

    protected override void OnUpgrade() => DynamicVars.CalculationBase.UpgradeValueBy(5);
}

[HarmonyPatch(typeof(Hook), nameof(Hook.AfterCurrentHpChanged))]
internal static class CombatHpLossPatch
{
    // Track losses even when no copy of Hour of Reckoning is in combat yet.
    private static readonly ConditionalWeakTable<ICombatState, Dictionary<Creature, decimal>> Totals = new();

    internal static decimal GetTotal(CardModel card)
    {
        if (card.CombatState is not { } combat || card.Owner?.Creature is not { } owner ||
            !Totals.TryGetValue(combat, out var losses))
            return 0m;

        return losses.GetValueOrDefault(owner);
    }

    private static void Prefix(ICombatState? combatState, Creature creature, decimal delta)
    {
        if (combatState == null || !creature.IsPlayer || delta >= 0m)
            return;

        var losses = Totals.GetOrCreateValue(combatState);
        losses[creature] = losses.GetValueOrDefault(creature) - delta;
    }
}
