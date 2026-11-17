using BaseLib.Abstracts;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.HoverTips;
using PenanceMod.PenanceModCode.Character;
using PenanceMod.PenanceModCode.Powers;

namespace PenanceMod.PenanceModCode.Relics;

[Pool(typeof(PenanceModRelicPool))]
public class ThornAuraTrigger : CustomRelicModel
{
    private const string AbilityIcon = "res://PenanceMod/images/powers/large/ThornAuraPower.png";

    public override RelicRarity Rarity => RelicRarity.Event;
    public override string PackedIconPath => AbilityIcon;
    protected override string PackedIconOutlinePath => AbilityIcon;
    protected override string BigIconPath => AbilityIcon;
    protected override IEnumerable<IHoverTip> ExtraHoverTips => [HoverTipFactory.FromPower<ThornAuraPower>()];
}
