using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using PenanceCharacter = PenanceMod.PenanceModCode.Character.PenanceMod;

namespace PenanceMod.Patches;

[HarmonyPatch(typeof(NRunHistoryPlayerIcon), nameof(NRunHistoryPlayerIcon.LoadRun))]
public static class PenanceRunHistoryIconPatch
{
    [HarmonyPostfix]
    private static void Postfix(RunHistoryPlayer player, TextureRect ____icon)
    {
        if (SaveUtil.CharacterOrDeprecated(player.Character) is not PenanceCharacter)
            return;

        // 历史记录只给头像预留了一个小槽位，不能让 533px 的纹理撑大控件。
        ____icon.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        ____icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;

        // LoadRun 设置纹理时可能已经撑大了控件，重新贴合父节点以恢复尺寸。
        ____icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
    }
}
