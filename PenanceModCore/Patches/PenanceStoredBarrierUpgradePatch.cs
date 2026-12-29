using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models;
using PenanceMod.PenanceModCode.Relics;
using PenanceMod.Scripts.Utils;

namespace PenanceMod.Patches;

[HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Replace))]
internal static class PenanceStoredBarrierUpgradePatch
{
    private static void Prefix(RelicModel __0, RelicModel __1)
    {
        if (__0 is PenanceBasicRelic starter && __1 is ThornyRoad ancient &&
            starter.Owner.GetRelic<ChapterOfPenance>()?.HasChallenge(PenanceChallenges.EmpowerStarter) == true)
            ancient.PenanceMod_StoredHeal = starter.PenanceMod_StoredHeal;
    }
}
