using BaseLib.Config;

namespace PenanceMod.Scripts.Utils;

public enum VoiceLanguage
{
    CN,
    EN,
    JP,
    KR,
    IT
}

[ConfigHoverTipsByDefault]
public sealed class PenanceConfig : SimpleModConfig
{
    [ConfigHideInUI]
    public static int CurrentSkinIndex { get; set; } = 0;

    internal static List<int> EnabledChallengeIds { get; } = [];

    // BaseLib saves a List<int> as "(Collection)". Keep the existing key and store the IDs as text.
    [ConfigHideInUI]
    public static string EnabledChallenges
    {
        get => string.Join(",", EnabledChallengeIds);
        set
        {
            EnabledChallengeIds.Clear();
            foreach (string part in (value ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (int.TryParse(part, out int id) && id > 0 && !EnabledChallengeIds.Contains(id))
                    EnabledChallengeIds.Add(id);
            }
        }
    }

    // ===================================
    // 语音设置 (Voice Settings)
    // ===================================
    [ConfigSection("Voice Settings")] 
    [ConfigHoverTip] 
    public static VoiceLanguage CharacterVoice { get; set; } = VoiceLanguage.CN; 

    [ConfigSlider(0, 100, 1, Format = "{0:0}%")]
    public static int VoiceVolume { get; set; } = 100;

    [ConfigSlider(0, 100, 1, Format = "{0:0}%")]
    public static int SfxVolume { get; set; } = 100;

    [ConfigHoverTip]
    public static bool EnableWolfCurseSpeak { get; set; } = true; 
}
