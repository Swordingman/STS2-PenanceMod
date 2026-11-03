using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using PenanceMod.PenanceModCode.Scripts;

namespace PenanceMod.PenanceModCode.Patches;

[HarmonyPatch(typeof(NCreature), nameof(NCreature._Ready))]
internal static class BarrierVfxPatch
{
    private static void Postfix(NCreature __instance)
    {
        if (__instance.Entity == null ||
            __instance.GetNodeOrNull<BarrierVfxController>(BarrierVfxController.NodeName) != null)
            return;

        var controller = new BarrierVfxController { Name = BarrierVfxController.NodeName };
        controller.Initialize(__instance);
        __instance.AddChildSafely(controller);
    }
}
