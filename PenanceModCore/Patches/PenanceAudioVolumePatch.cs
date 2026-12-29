using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Audio;
using PenanceMod.PenanceModCode.Extensions;

namespace PenanceMod.PenanceModCode.Patches;

// 角色模型的选人、攻击和死亡音频经由游戏和 BaseLib 播放。
[HarmonyPatch(typeof(NAudioManager), nameof(NAudioManager.PlayOneShot),
    [typeof(string), typeof(Dictionary<string, float>), typeof(float)])]
internal static class PenanceAudioVolumePatch
{
    [HarmonyPriority(Priority.First)]
    private static bool Prefix(string __0, ref float __2)
    {
        if (__0?.StartsWith(AudioManager.AudioRoot, StringComparison.Ordinal) != true)
            return true;

        __2 *= AudioManager.ClipVolume(__0);
        return __2 > 0f;
    }
}
