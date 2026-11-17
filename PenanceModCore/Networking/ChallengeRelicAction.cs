using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;

namespace PenanceMod.PenanceModCode.Networking;

internal abstract class ChallengeRelicAction(Player player, int turnNumber) : GameAction
{
    protected Player Player { get; } = player;
    protected int TurnNumber { get; } = turnNumber;

    public override ulong OwnerId => Player.NetId;
    public override GameActionType ActionType => GameActionType.CombatPlayPhaseOnly;

    protected bool CanExecuteThisTurn => Player.PlayerCombatState?.TurnNumber == TurnNumber && CanActivate(Player);

    internal static bool CanActivate(Player player)
    {
        var manager = CombatManager.Instance;
        var creature = player.Creature;
        return !manager.IsOverOrEnding && creature.CombatState?.CurrentSide == CombatSide.Player &&
               creature.IsAlive && manager.IsPartOfPlayerTurn(player) && !manager.IsPlayerReadyToEndTurn(player);
    }
}
