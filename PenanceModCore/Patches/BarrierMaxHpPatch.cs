using System.Threading.Tasks;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using PenanceMod.PenanceModCode.Powers;

namespace PenanceMod.PenanceModCode.Patches;

[HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.SetMaxHp))]
internal static class BarrierMaxHpPatch
{
    [HarmonyPostfix]
    private static async Task<decimal> ClampBarrier(Task<decimal> __result, Creature creature)
    {
        decimal maxHpChange = await __result;
        if (creature.GetPower<BarrierPower>() is { } barrier)
            await barrier.ConvertOverflowToBlock();

        return maxHpChange;
    }
}
