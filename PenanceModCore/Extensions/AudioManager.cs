using Godot;
using MegaCrit.Sts2.Core.Commands;
using PenanceMod.Scripts.Utils;
using System.Threading.Tasks;

namespace PenanceMod.PenanceModCode.Extensions;

public static class AudioManager
{
    internal const string AudioRoot = "res://PenanceMod/scenes/audio/";
    internal const string WolfHowl = AudioRoot + "trigger_wolfcurse.wav";
    internal const string RareWolfHowl = AudioRoot + "OWWWW.mp3";
    internal const string Gavel = AudioRoot + "p_atk_gavel_n.wav";

    private static float SfxScale => Math.Clamp(PenanceConfig.SfxVolume, 0, 100) / 100f;

    // 选人、死亡和干员台词使用语音音量。法槌和狼嚎使用音效音量。
    internal static float ClipVolume(string path) => path switch
    {
        Gavel or WolfHowl or RareWolfHowl => SfxScale,
        _ => Math.Clamp(PenanceConfig.VoiceVolume, 0, 100) / 100f
    };

    // 只调整本模组主动调用的原版音效，其他角色使用同一音效时不受影响。
    internal static void PlayGameSfx(string path)
    {
        float volume = SfxScale;
        if (volume > 0f)
            SfxCmd.Play(path, volume);
    }

    public static Task PlayCustomSfx(string resPath, Node? parentNode = null)
    {
        float volume = ClipVolume(resPath);
        if (volume <= 0f)
            return Task.CompletedTask;

        parentNode ??= (Engine.GetMainLoop() as SceneTree)?.Root;
        if (parentNode == null)
        {
            GD.PrintErr($"[PenanceMod] 无法找到用于播放音频的节点: {resPath}");
            return Task.CompletedTask;
        }

        var stream = GD.Load<AudioStream>(resPath);
        if (stream == null) 
        {
            GD.PrintErr($"[PenanceMod] 找不到音效文件: {resPath}");
            return Task.CompletedTask;
        }

        var audioPlayer = new AudioStreamPlayer();
        audioPlayer.Stream = stream;
        audioPlayer.VolumeDb = Mathf.LinearToDb(volume);

        audioPlayer.Finished += audioPlayer.QueueFree;
        parentNode.AddChild(audioPlayer);
        audioPlayer.Play();
        return Task.CompletedTask;
    }
}
