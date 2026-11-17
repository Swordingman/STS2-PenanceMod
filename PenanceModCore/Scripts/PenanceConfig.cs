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

    // 添加这一行：干员语音开关
    // 因为在同一个 ConfigSection 下，UI 里它们会挨在一起
    [ConfigHoverTip]
    public static bool EnableWolfCurseSpeak { get; set; } = true; 
}
