using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Runs;
using PenanceMod.PenanceModCode.Networking;
using PenanceMod.PenanceModCode.Powers;
using PenanceMod.PenanceModCode.Relics;

namespace PenanceMod.PenanceModCode.Patches;

[HarmonyPatch(typeof(NClickableControl), nameof(NClickableControl._GuiInput))]
internal static class ChallengeRelicInputPatch
{
    [HarmonyPrefix]
    private static bool Prefix(NClickableControl __instance, InputEvent __0)
    {
        if (__instance is not NRelicInventoryHolder holder ||
            __0 is not InputEventMouseButton { ButtonIndex: MouseButton.Right } mouse ||
            holder.Relic?.Model is not { IsMutable: true } relic || relic is not (ThornAuraTrigger or JudgementTrigger) ||
            relic.Owner is not { } player || !LocalContext.IsMe(player) || !CombatManager.Instance.IsInProgress)
            return true;

        var queue = RunManager.Instance.ActionQueueSynchronizer;
        if (mouse.Pressed && queue.CombatState == ActionSynchronizerCombatState.PlayPhase &&
            !CombatManager.Instance.PlayerActionsDisabled && ChallengeRelicAction.CanActivate(player) &&
            player.PlayerCombatState is { TurnNumber: var turnNumber })
        {
            GameAction? action = relic switch
            {
                ThornAuraTrigger when player.Creature.GetPower<ThornAuraPower>() is { Amount: > 0 } =>
                    new TriggerThornAuraAction(player, turnNumber),
                JudgementTrigger when player.Creature.GetPower<JudgementPower>() is { Amount: > 0 } =>
                    new TriggerJudgementAction(player, turnNumber),
                _ => null
            };
            if (action != null)
                queue.RequestEnqueue(action);
        }

        __instance.AcceptEvent();
        return false;
    }
}
