using System.Collections.Generic;
using System.Threading.Tasks;
using System.Linq;
using BaseLib.Abstracts;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Entities.Creatures;
using PenanceMod.PenanceModCode.Relics;
using PenanceMod.Scripts.Utils;

namespace PenanceMod.PenanceModCode.Powers;

public class ThornAuraPower : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Counter;
    
    public override string? CustomPackedIconPath => $"res://PenanceMod/images/powers/{nameof(ThornAuraPower)}.png";
    public override string? CustomBigIconPath => $"res://PenanceMod/images/powers/large/{nameof(ThornAuraPower)}.png";
    public override Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext, CombatSide side, IEnumerable<Creature> participants) =>
        Owner?.Side == side ? TriggerAsync(choiceContext) : Task.CompletedTask;

    internal async Task TriggerAsync(PlayerChoiceContext choiceContext, bool manual = false)
    {
        var owner = Owner;
        if (owner?.CombatState is not { } combatState || Amount <= 0) return;

        Flash();
        var enemies = combatState.GetOpponentsOf(owner).ToList();
        VfxCmd.PlayOnSide(CombatSide.Enemy, VfxCmd.giantHorizontalSlashPath, combatState);

        await CreatureCmd.Damage(choiceContext, enemies, Amount, ValueProp.Unpowered, owner, null, null);

        int weakAmount = owner.GetPower<InTheNameOfTheLawPower>()?.Amount ?? 0;
        if (weakAmount > 0)
        {
            foreach (var enemy in enemies.Where(enemy => !enemy.IsDead))
                await PowerCmd.Apply<WeakPower>(choiceContext, enemy, weakAmount, owner, null);
        }

        var chapterRelic = owner.Player?.GetRelic<ChapterOfPenance>();
        if (Amount <= 0 || (!manual && chapterRelic?.HasChallenge(PenanceChallenges.ThornAura) != true)) return;

        int reduction = manual ? System.Math.Max(1, Amount / 2) : Amount / 2;
        if (reduction == 0) return;

        SetAmount(Amount - reduction);
        if (!manual)
            chapterRelic?.Flash();
        if (Amount == 0)
            await PowerCmd.Remove(this);
    }
}
