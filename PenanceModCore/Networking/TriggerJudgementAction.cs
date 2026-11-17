using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using PenanceMod.PenanceModCode.Powers;
using PenanceMod.PenanceModCode.Relics;

namespace PenanceMod.PenanceModCode.Networking;

internal sealed class TriggerJudgementAction(Player player, int turnNumber) : ChallengeRelicAction(player, turnNumber)
{
    protected override Task ExecuteAction()
    {
        if (!CanExecuteThisTurn || Player.GetRelic<JudgementTrigger>() is not { } relic ||
            Player.Creature.GetPower<JudgementPower>() is not { Amount: > 0 } judgement)
            return Task.CompletedTask;

        return relic.StoreJudgement(new GameActionPlayerChoiceContext(this), judgement);
    }

    public override INetAction ToNetAction() => new NetTriggerJudgementAction { TurnNumber = TurnNumber };
}

internal struct NetTriggerJudgementAction : INetAction
{
    public int TurnNumber;

    public GameAction ToGameAction(Player player) => new TriggerJudgementAction(player, TurnNumber);
    public void Serialize(PacketWriter writer) => writer.WriteInt(TurnNumber, 16);
    public void Deserialize(PacketReader reader) => TurnNumber = reader.ReadInt(16);
}
