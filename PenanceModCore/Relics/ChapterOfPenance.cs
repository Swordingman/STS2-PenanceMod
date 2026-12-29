using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using PenanceMod.PenanceModCode.Character;
using PenanceMod.Scripts.Utils;
using System.Collections.Generic;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;

namespace PenanceMod.PenanceModCode.Relics;

[Pool(typeof(PenanceModRelicPool))]
public class ChapterOfPenance : CustomRelicModel
{
    public override RelicRarity Rarity => RelicRarity.Event; 

    public override string PackedIconPath => $"res://PenanceMod/images/relics/large/{nameof(ChapterOfPenance)}.png";
    protected override string PackedIconOutlinePath => $"res://PenanceMod/images/relics/large/{nameof(ChapterOfPenance)}.png";
    protected override string BigIconPath => $"res://PenanceMod/images/relics/large/{nameof(ChapterOfPenance)}.png";

    // 🌟 修复：改用 string 来完美兼容 STS2 的联机与存档序列化
    [SavedProperty(SerializationCondition.SaveIfNotTypeDefault)]
    public string SavedChallenges { get; set; } = "";

    private HashSet<Creature>? _lethalHits;

    public override Task AfterDamageGiven(PlayerChoiceContext choiceContext, Creature? dealer,
        DamageResult result, ValueProp props, Creature target, CardModel? cardSource)
    {
        if (result.WasTargetKilled && result.Receiver.Side == CombatSide.Enemy &&
            HasChallenge(PenanceChallenges.EmpowerStarter) &&
            (dealer == Owner.Creature || dealer?.PetOwner == Owner || cardSource?.Owner == Owner))
            (_lethalHits ??= []).Add(result.Receiver);

        return Task.CompletedTask;
    }

    public override Task AfterDeath(PlayerChoiceContext choiceContext, Creature target,
#if STS2_BETA
        CardModel? cardSource,
#endif
        bool wasRemovalPrevented, float deathAnimLength)
    {
        bool ownerKill = _lethalHits?.Remove(target) == true;
        if (wasRemovalPrevented || target.Side != CombatSide.Enemy || !HasChallenge(PenanceChallenges.EmpowerStarter))
            return Task.CompletedTask;
#if STS2_BETA
        ownerKill |= cardSource?.Owner == Owner;
#endif
        if (!ownerKill) return Task.CompletedTask;

        if (Owner.GetRelic<ThornyRoad>() is { } ancient)
        {
            ancient.Flash();
            ancient.AddStoredHeal(Owner.Creature.MaxHp / 5);
        }
        else if (Owner.GetRelic<PenanceBasicRelic>() is { } starter)
        {
            starter.Flash();
            starter.AddStoredHeal(Owner.Creature.MaxHp / 10);
        }
        return Task.CompletedTask;
    }

    internal void GrantChallengeRelics()
    {
        var player = Owner;
        if (HasChallenge(PenanceChallenges.ThornAura) && player.GetRelic<ThornAuraTrigger>() == null)
            player.AddRelicInternal(ModelDb.Relic<ThornAuraTrigger>().ToMutable(), -1, true);
        if (HasChallenge(PenanceChallenges.Judgement) && player.GetRelic<JudgementTrigger>() == null)
            player.AddRelicInternal(ModelDb.Relic<JudgementTrigger>().ToMutable(), -1, true);
    }

    // 辅助方法 1：用于战斗中判断是否包含某个挑战
    public bool HasChallenge(int challengeId)
    {
        if (string.IsNullOrEmpty(SavedChallenges)) return false;
        
        // 分割字符串并比对
        string[] parts = SavedChallenges.Split(',');
        foreach (string part in parts)
        {
            if (part == challengeId.ToString()) return true;
        }
        return false;
    }

    // 辅助方法 2：用于 UI 界面获取完整的挑战列表
    public List<int> GetChallengeList()
    {
        List<int> list = new List<int>();
        if (string.IsNullOrEmpty(SavedChallenges)) return list;

        string[] parts = SavedChallenges.Split(',');
        foreach (string part in parts)
        {
            if (int.TryParse(part, out int val))
            {
                list.Add(val);
            }
        }
        return list;
    }
}
