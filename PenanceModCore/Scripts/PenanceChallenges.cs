using PenanceMod.Scripts.Cards;

namespace PenanceMod.Scripts.Utils;

internal static class PenanceChallenges
{
    // These IDs are stored in the mod settings and in Chapter of Penance. Keep them stable.
    public const int BarrierCap = 1;
    public const int HealingAndBarrierDecay = 2;
    public const int ThornAura = 3;
    public const int WolfpackCurse = 4;
    public const int RehearsalDay = 5;
    public const int BeautyAndTheWolf = 6;
    public const int Bonk = 7;
    public const int Banhammer = 8;
    public const int AnAppleADay = 9;
    public const int Judgement = 10;
    public const int EmpowerStarter = 11;

    public static IReadOnlyList<(int Id, int TextNumber)> Options { get; } =
    [
        (BarrierCap, 1),
        (HealingAndBarrierDecay, 2),
        (ThornAura, 3),
        (WolfpackCurse, 4),
        (Judgement, 5),
        (EmpowerStarter, 6)
    ];

    public static IReadOnlyList<(int Id, int TextNumber, string Portrait)> Presets { get; } =
    [
        (RehearsalDay, 1, nameof(CourtRehearsal)),
        (BeautyAndTheWolf, 2, nameof(SyracusanWolves)),
        (Bonk, 3, nameof(Quell)),
        (Banhammer, 4, nameof(TheTrial)),
        (AnAppleADay, 5, nameof(FinalVerdict))
    ];

    public static string OptionDescriptionKey(int number) =>
        $"PENANCEMOD-CHAPTER_OF_PENANCE.challenge.option.description.{number}";

    public static string PresetDescriptionKey(int number) =>
        $"PENANCEMOD-CHAPTER_OF_PENANCE.challenge.preset.description.{number}";
}
