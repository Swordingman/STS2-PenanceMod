using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading.Tasks;
using BaseLib.Utils.NodeFactories;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Events.Custom;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Random;
using PenanceMod.Scripts.Utils;

using PenanceCharacter =
    PenanceMod.PenanceModCode.Character.PenanceMod;

namespace PenanceMod.PenanceModCode.Patches;

internal static class PlayerSkinSceneHelper
{
    public static int GetSkin(Player player)
    {
        return PenanceSkinState.GetSkin(player.NetId);
    }

    public static NCreatureVisuals CreateCombatVisuals(Player player)
    {
        if (player.Character is not PenanceCharacter)
            return player.Character.CreateVisuals();

        int skinIndex = GetSkin(player);
        string path = PenanceCharacter.GetVisualPath(skinIndex);

        GD.Print(
            $"[PenanceMod Skin] 创建角色模型：" +
            $"NetId={player.NetId}, Skin={skinIndex}, Path={path}");

        return NodeFactory<NCreatureVisuals>.CreateFromScene(path);
    }

    public static void PlayMerchantLoop(Node root)
    {
        Node? spineSprite = FindSpineSprite(root);

        if (spineSprite == null)
        {
            GD.PushWarning(
                "[PenanceMod Skin] 商店模型中没有找到 SpineSprite。");

            return;
        }

        try
        {
            var sprite = new MegaSprite(spineSprite);
            var animationState = sprite.GetAnimationState();

#if STS2_BETA
            animationState.SetAnimation("relaxed_loop", true);
#else
            animationState.SetAnimation("relaxed_loop", true);
            using MegaTrackEntry? entry = animationState.GetCurrent(0);

            if (entry != null)
            {
                float animationEnd = entry.GetAnimationEnd();

                if (animationEnd > 0f)
                {
                    entry.SetTrackTime(
                        animationEnd * Rng.Chaotic.NextFloat());
                }
            }
#endif

            GD.Print(
                "[PenanceMod Skin] 已播放真实商店动画 relaxed_loop。");
        }
        catch (Exception e)
        {
            GD.PushWarning(
                $"[PenanceMod Skin] 播放真实商店动画失败：{e.Message}");
        }
    }

    private static Node? FindSpineSprite(Node root)
    {
        Queue<Node> nodes = new();
        nodes.Enqueue(root);

        while (nodes.Count > 0)
        {
            Node current = nodes.Dequeue();

            if (current.GetClass() == "SpineSprite")
                return current;

            foreach (Node child in current.GetChildren())
                nodes.Enqueue(child);
        }

        return null;
    }
}

internal static class FakeMerchantAnimationHelper
{
    public static void Play(NCreatureVisuals visuals)
    {
        using MegaTrackEntry? entry = TrySetAnimation(visuals, "relaxed_loop")
            ?? TrySetAnimation(visuals, "idle_loop");

        if (entry == null)
            return;

        entry.SetLoop(loop: true);
        entry.SetTimeScale(
            Rng.Chaotic.NextFloat(0.9f, 1.1f));

        float animationEnd = entry.GetAnimationEnd();

        if (animationEnd <= 0f)
            return;

        float trackTime =
            (animationEnd +
             Rng.Chaotic.NextFloat(-0.5f, 0.5f))
            % animationEnd;

        if (trackTime < 0f)
            trackTime += animationEnd;

        entry.SetTrackTime(trackTime);
    }

    private static MegaTrackEntry? TrySetAnimation(
        NCreatureVisuals visuals,
        string animationName)
    {
        try
        {
#if STS2_BETA
            visuals.SpineAnimation.SetAnimation(animationName);
            return null;
#else
            visuals.SpineAnimation.SetAnimation(animationName);
            MegaTrackEntry? entry = visuals.SpineAnimation.GetCurrentTrack();
            if (entry?.GetAnimationName() == animationName)
                return entry;

            entry?.Dispose();
            return null;
#endif
        }
        catch (Exception e)
        {
            GD.PushWarning(
                $"[PenanceMod] 设置假商人动画失败 " +
                $"'{animationName}'：{e.Message}");

            return null;
        }
    }
}

[HarmonyPatch(
    typeof(Creature),
    nameof(Creature.CreateVisuals))]
internal static class CombatPlayerSkinPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        Creature __instance,
        ref NCreatureVisuals? __result)
    {
        Player? player = __instance.Player;

        if (player?.Character is not PenanceCharacter)
            return true;

        __result =
            PlayerSkinSceneHelper.CreateCombatVisuals(player);

        return false;
    }
}

[HarmonyPatch(
    typeof(NRestSiteCharacter),
    nameof(NRestSiteCharacter.Create))]
internal static class RestSitePlayerSkinPatch
{
    private static readonly MethodInfo? PlayerSetter =
        AccessTools.PropertySetter(
            typeof(NRestSiteCharacter),
            nameof(NRestSiteCharacter.Player));

    private static readonly FieldInfo? CharacterIndexField =
        AccessTools.Field(
            typeof(NRestSiteCharacter),
            "_characterIndex");

    [HarmonyPrefix]
    private static bool Prefix(
        Player player,
        int characterIndex,
        ref NRestSiteCharacter? __result)
    {
        if (player.Character is not PenanceCharacter)
            return true;

        if (PlayerSetter == null ||
            CharacterIndexField == null)
        {
            GD.PushWarning(
                "[PenanceMod Skin] 无法访问篝火角色内部字段，" +
                "使用原版加载逻辑。");

            return true;
        }

        int skinIndex =
            PlayerSkinSceneHelper.GetSkin(player);

        string path =
            PenanceCharacter.GetRestSiteAnimPath(skinIndex);

        NRestSiteCharacter character =
            NodeFactory<NRestSiteCharacter>
                .CreateFromScene(path);

        PlayerSetter.Invoke(
            character,
            new object?[] { player });

        CharacterIndexField.SetValue(
            character,
            characterIndex);

        __result = character;

        GD.Print(
            $"[PenanceMod Skin] 篝火模型：" +
            $"NetId={player.NetId}, Skin={skinIndex}, Path={path}");

        return false;
    }
}

[HarmonyPatch(
    typeof(NMerchantRoom),
    "AfterRoomIsLoaded")]
internal static class MerchantPlayerSkinPatch
{
    [HarmonyTranspiler]
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        // Keep the game's placement and room initialization, replacing only model creation.
        var matcher = new CodeMatcher(instructions).MatchStartForward(
            CodeMatch.Calls(AccessTools.PropertyGetter(typeof(Player), nameof(Player.Character))),
            CodeMatch.Calls(AccessTools.PropertyGetter(typeof(CharacterModel), nameof(CharacterModel.MerchantAnimPath))),
            CodeMatch.Calls(AccessTools.Method(typeof(AssetCache), nameof(AssetCache.GetScene))),
            new CodeMatch(OpCodes.Ldc_I4_0),
            new CodeMatch(OpCodes.Conv_I8),
            CodeMatch.Calls(() => default(PackedScene)!.Instantiate<NMerchantCharacter>(PackedScene.GenEditState.Disabled)));

        if (matcher.IsInvalid)
        {
            GD.PushWarning("[PenanceMod Skin] 未找到商店角色加载指令，使用游戏的加载逻辑。");
            return matcher.InstructionEnumeration();
        }

        return matcher
            .Set(OpCodes.Call, AccessTools.Method(typeof(MerchantPlayerSkinPatch), nameof(CreateMerchantCharacter)))
            .Advance(1)
            .RemoveInstructions(5)
            .InstructionEnumeration();
    }

    private static NMerchantCharacter CreateMerchantCharacter(AssetCache cache, Player player)
    {
        if (player.Character is PenanceCharacter)
        {
            int skinIndex = PlayerSkinSceneHelper.GetSkin(player);
            string skinPath = PenanceCharacter.GetMerchantAnimPath(skinIndex);
            GD.Print($"[PenanceMod Skin] 商店模型：NetId={player.NetId}, Skin={skinIndex}, Path={skinPath}");
            var character = NodeFactory<NMerchantCharacter>.CreateFromScene(skinPath);
            character.Ready += () => PlayerSkinSceneHelper.PlayMerchantLoop(character);
            return character;
        }

        string path = player.Character.MerchantAnimPath;
        Resource asset = cache.GetAsset<Resource>(path);
        return asset switch
        {
            PackedScene scene => scene.Instantiate<NMerchantCharacter>(PackedScene.GenEditState.Disabled),
            Texture2D texture => NodeFactory<NMerchantCharacter>.CreateFromResource(texture),
            _ => throw new InvalidOperationException($"Unsupported merchant character resource at '{path}'.")
        };
    }
}

[HarmonyPatch(
    typeof(NFakeMerchant),
    "AfterRoomIsLoaded")]
internal static class FakeMerchantPlayerSkinPatch
{
    private static readonly MethodInfo?
        ShowWelcomeDialogueMethod =
            AccessTools.Method(
                typeof(NFakeMerchant),
                "ShowWelcomeDialogue");

    [HarmonyPrefix]
    private static bool Prefix(
        NFakeMerchant __instance,
        List<Player> ____players,
        Control ____characterContainer,
        FakeMerchant ____event)
    {
        Player? localPlayer =
            LocalContext.GetMe(____players);

        if (localPlayer == null)
        {
            GD.PushWarning(
                "[PenanceMod Skin] 假商人中未找到本地玩家，" +
                "使用原版加载逻辑。");

            return true;
        }

        ____players.Remove(localPlayer);
        ____players.Insert(0, localPlayer);

        int rowCount =
            Mathf.CeilToInt(
                Mathf.Sqrt(____players.Count));

        for (int row = 0; row < rowCount; row++)
        {
            float x = -75f * row;

            for (int column = 0;
                 column < rowCount;
                 column++)
            {
                int playerIndex =
                    row * rowCount + column;

                if (playerIndex >= ____players.Count)
                    break;

                Player player =
                    ____players[playerIndex];

                NCreatureVisuals visuals =
                    PlayerSkinSceneHelper
                        .CreateCombatVisuals(player);

                ____characterContainer
                    .AddChildSafely(visuals);

                FakeMerchantAnimationHelper
                    .Play(visuals);

                ____characterContainer
                    .MoveChild(visuals, 0);

                visuals.Position =
                    new Vector2(x, -50f * row);

                if (row > 0)
                {
                    visuals.Modulate =
                        new Color(0.5f, 0.5f, 0.5f);
                }

                x -=
                    visuals.Bounds.Size.X * 0.5f
                    + 25f;
            }
        }

        if (!____event.StartedFight)
            StartWelcomeDialogue(__instance);

        return false;
    }

    private static void StartWelcomeDialogue(
        NFakeMerchant instance)
    {
        if (ShowWelcomeDialogueMethod == null)
        {
            GD.PushWarning(
                "[PenanceMod Skin] 无法找到假商人欢迎对白方法。");

            return;
        }

        try
        {
            if (ShowWelcomeDialogueMethod
                    .Invoke(instance, null)
                is Task dialogueTask)
            {
                TaskHelper.RunSafely(dialogueTask);
            }
        }
        catch (Exception e)
        {
            GD.PushWarning(
                $"[PenanceMod Skin] 启动假商人对白失败：{e.Message}");
        }
    }
}

[HarmonyPatch(
    typeof(NFakeMerchant),
    "StartCharacterAnimation")]
internal static class FakeMerchantAnimationPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        NCreatureVisuals visuals)
    {
        if (visuals != null)
            FakeMerchantAnimationHelper.Play(visuals);

        return false;
    }
}
