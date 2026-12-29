using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using PenanceMod.PenanceModCode.Relics;
using PenanceMod.Scripts.Utils;

namespace PenanceMod.PenanceModCode.Patches;

[HarmonyPatch(typeof(Creature), "HealInternal")]
public static class PenanceHealingPatch
{
    [HarmonyPrefix]
    public static bool Prefix(Creature __instance, decimal amount)
    {
        // 排除非玩家和无意义的数值
        if (!__instance.IsPlayer || amount <= 0 || __instance.Player is not { } player) return true;

        // 🌟 濒死抢救豁免：绝对不能把救命血转成屏障
        if (__instance.CurrentHp <= 0) return true;
        if (player.GetRelic<ChapterOfPenance>()?.HasChallenge(PenanceChallenges.HealingAndBarrierDecay) == true) return true;

        // 条件：玩家当前是否在篝火房间
        bool isAtCampfire = player.RunState.CurrentRoom is RestSiteRoom;

        // --- 检查 1：基础遗物 ---
        var basicRelic = player.GetRelic<PenanceBasicRelic>();
        if (basicRelic != null)
        {
            if (basicRelic.IsPotionActive || isAtCampfire)
            {
                basicRelic.TriggerHealingConversion((int)amount);
                return false; // 阻断原版回血
            }
        }

        // --- 检查 2：升级版遗物 ---
        var upgradedRelic = player.GetRelic<ThornyRoad>();
        if (upgradedRelic != null)
        {
            if (upgradedRelic.IsPotionActive || isAtCampfire)
            {
                upgradedRelic.TriggerHealingConversion((int)amount);
                return false; // 阻断原版回血
            }
        }

        return true;
    }
}

[HarmonyPatch(typeof(RelicModel), "get_Description")]
internal static class PenanceHealingDescriptionPatch
{
    [HarmonyPostfix]
    private static void AddHealingRule(RelicModel __instance, LocString __result)
    {
        if (__instance is not (PenanceBasicRelic or ThornyRoad)) return;

        var chapter = __instance.IsMutable ? __instance.Owner?.GetRelic<ChapterOfPenance>() : null;
        bool allowsHealing = chapter?.HasChallenge(PenanceChallenges.HealingAndBarrierDecay) == true;
        string key = allowsHealing ? "PENANCEMOD-PENANCE_HEALING.normal" : "PENANCEMOD-PENANCE_HEALING.conversion";
        __result.Add("healingRule", new LocString("relics", key).GetFormattedText());
        bool empowered = chapter?.HasChallenge(PenanceChallenges.EmpowerStarter) == true;
        string killRule = "";
        if (empowered || __instance is ThornyRoad)
        {
            var rule = new LocString("relics", "PENANCEMOD-PENANCE_KILL_STORAGE");
            rule.Add("percent", empowered && __instance is ThornyRoad ? 20 : 10);
            killRule = "\n" + rule.GetFormattedText();
        }
        __result.Add("killRule", killRule);
    }
}
