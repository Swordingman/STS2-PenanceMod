using System.Reflection;
using System.Reflection.Emit;
using BaseLib.Config;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using PenanceMod.PenanceModCode.Relics;
using PenanceCharacter = PenanceMod.PenanceModCode.Character.PenanceMod;

namespace PenanceMod.Patches;

[HarmonyPatch]
internal static class PenanceStartingRelicPreviewPatch
{
    private static readonly MethodInfo? BuildRelicRow = typeof(ModConfig).Assembly
        .GetType("BaseLib.Patches.UI.CharacterSelectStartingRelicsPatch")
        ?.GetMethod("ApplyForCharacter", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null, types: [typeof(NCharacterSelectScreen), typeof(CharacterModel), typeof(Control)],
            modifiers: null);

    private static bool Prepare() => BuildRelicRow != null;

    private static MethodBase TargetMethod() => BuildRelicRow!;

    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        var getStartingRelics = AccessTools.PropertyGetter(typeof(CharacterModel), nameof(CharacterModel.StartingRelics));
        var getPreviewRelics = AccessTools.Method(typeof(PenanceStartingRelicPreviewPatch), nameof(GetPreviewRelics));
        foreach (var instruction in instructions)
        {
            if (instruction.Calls(getStartingRelics))
            {
                instruction.opcode = OpCodes.Call;
                instruction.operand = getPreviewRelics;
            }

            yield return instruction;
        }
    }

    // BaseLib keeps the original single-relic preview when this list contains one relic.
    private static IReadOnlyList<RelicModel> GetPreviewRelics(CharacterModel character) =>
        character is PenanceCharacter ? [ModelDb.Relic<PenanceBasicRelic>()] : character.StartingRelics;
}
