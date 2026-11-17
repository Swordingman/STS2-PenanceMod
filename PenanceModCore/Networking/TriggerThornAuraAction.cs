using System.Threading.Tasks;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using PenanceMod.PenanceModCode.Powers;
using PenanceMod.PenanceModCode.Relics;

namespace PenanceMod.PenanceModCode.Networking;

internal sealed class TriggerThornAuraAction(Player player, int turnNumber) : ChallengeRelicAction(player, turnNumber)
{
    protected override async Task ExecuteAction()
    {
        if (!CanExecuteThisTurn || Player.GetRelic<ThornAuraTrigger>() is not { } relic ||
            Player.Creature.GetPower<ThornAuraPower>() is not { Amount: > 0 } aura)
            return;

        relic.Flash();
        var choiceContext = new GameActionPlayerChoiceContext(this);
        choiceContext.PushModel(aura);
        try
        {
            await aura.TriggerAsync(choiceContext, manual: true);
        }
        finally
        {
            choiceContext.PopModel(aura);
            aura.InvokeExecutionFinished();
        }
    }

    public override INetAction ToNetAction() => new NetTriggerThornAuraAction { TurnNumber = TurnNumber };
}

internal struct NetTriggerThornAuraAction : INetAction
{
    public int TurnNumber;

    public GameAction ToGameAction(Player player) => new TriggerThornAuraAction(player, TurnNumber);
    public void Serialize(PacketWriter writer) => writer.WriteInt(TurnNumber, 16);
    public void Deserialize(PacketReader reader) => TurnNumber = reader.ReadInt(16);
}
