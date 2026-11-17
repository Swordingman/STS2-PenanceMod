using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Unlocks;
using PenanceMod.PenanceModCode.Relics;
using PenanceMod.Scripts.Utils;
using System;
using PenanceCharacter = PenanceMod.PenanceModCode.Character.PenanceMod;

namespace PenanceMod.Patches;

[HarmonyPatch(typeof(Player), nameof(Player.CreateForNewRun), new Type[] { typeof(CharacterModel), typeof(UnlockState), typeof(ulong) })]
public static class Player_CreateForNewRun_Patch
{
    public static void Postfix(Player __result)
    {
        if (__result.Character is not PenanceCharacter) return;
        string challenges = PenanceConfig.EnabledChallenges;
        if (challenges.Length == 0) return;

        var chapter = __result.GetRelic<ChapterOfPenance>();
        if (chapter == null)
        {
            chapter = (ChapterOfPenance)ModelDb.Relic<ChapterOfPenance>().ToMutable();
            __result.AddRelicInternal(chapter, -1, true);
        }

        chapter.SavedChallenges = challenges;
        chapter.GrantChallengeRelics();
    }
}

[HarmonyPatch(typeof(Player), nameof(Player.FromSerializable))]
internal static class PlayerChallengeRelicsLoadPatch
{
    [HarmonyPostfix]
    private static void GrantChallengeRelics(Player __result) =>
        __result.GetRelic<ChapterOfPenance>()?.GrantChallengeRelics();
}
