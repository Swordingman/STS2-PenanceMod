using HarmonyLib;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using PenanceMod.PenanceModCode.Relics;
using PenanceMod.Scripts.Utils;

namespace PenanceMod.Patches;

[HarmonyPatch(typeof(RelicModel), "get_DynamicDescription")]
public static class ChapterOfPenance_Description_Patch
{
    static void Postfix(RelicModel __instance, LocString __result)
    {
        if (__instance is not ChapterOfPenance chapter) return;

        var enabledIds = chapter.IsMutable ? chapter.GetChallengeList() : PenanceConfig.EnabledChallengeIds;
        var descriptions = PenanceChallenges.Options
            .Where(option => enabledIds.Contains(option.Id))
            .Select(option => "- " + new LocString("relics", PenanceChallenges.OptionDescriptionKey(option.TextNumber)).GetFormattedText());
        __result.Add("challenges", string.Join("\n", descriptions));
    }
}
