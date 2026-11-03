using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using PenanceMod.PenanceModCode.Powers;
using PenanceMod.Scripts.Utils;
using PenanceCharacter = PenanceMod.PenanceModCode.Character.PenanceMod;

namespace PenanceMod.PenanceModCode.Scripts;

/// <summary>Owns one shield per combat creature; never changes gameplay state.</summary>
public partial class BarrierVfxController : Node
{
    public const string NodeName = "Penance_BarrierVfxController";
    private static readonly string[] ScenePaths =
    [
        "res://PenanceMod/effects/barriers/BarrierDefault2D.tscn",
        // Character skin indices differ from the order of the VFX preview.
        "res://PenanceMod/effects/barriers/BarrierSnow2D.tscn",
        "res://PenanceMod/effects/barriers/BarrierEpoque2D.tscn"
    ];
    private static readonly PackedScene?[] Scenes = new PackedScene?[3];
    private static readonly bool[] MissingScenes = new bool[3];

    private NCreature? _creatureNode;
    private Creature? _creature;
    private NCreatureVisuals? _effectParent;
    private AnimatedSprite2D? _effect;
    private int _skin = -1;
    private bool _hasBarrier;

    public void Initialize(NCreature creatureNode)
    {
        _creatureNode = creatureNode;
        _creature = creatureNode.Entity;
    }

    public override void _Ready()
    {
        if (_creature == null) return;
        _creature.PowerApplied += OnPowerChanged;
        _creature.PowerIncreased += OnPowerIncreased;
        _creature.PowerDecreased += OnPowerDecreased;
        _creature.PowerRemoved += OnPowerChanged;
        _creature.Died += OnLifeChanged;
        _creature.Revived += OnLifeChanged;
        Synchronize();
    }

    public override void _Process(double delta)
    {
        // Also catches visual replacement, late skin synchronization and restored combat state.
        Synchronize();
    }

    public override void _ExitTree()
    {
        if (_creature != null)
        {
            _creature.PowerApplied -= OnPowerChanged;
            _creature.PowerIncreased -= OnPowerIncreased;
            _creature.PowerDecreased -= OnPowerDecreased;
            _creature.PowerRemoved -= OnPowerChanged;
            _creature.Died -= OnLifeChanged;
            _creature.Revived -= OnLifeChanged;
        }
        FreeEffect();
        _hasBarrier = false;
        _creature = null;
        _creatureNode = null;
    }

    /// <summary>Only called after real damage has consumed barrier, never by forecasts.</summary>
    public static void PlayHit(Creature creature)
    {
        var controller = creature.GetCreatureNode()?.GetNodeOrNull<BarrierVfxController>(NodeName);
        if (controller == null) return;
        controller.Synchronize();
        // A fully depleted shield is already playing break; do not replace that with hit.
        if (controller._hasBarrier && GodotObject.IsInstanceValid(controller._effect))
            controller._effect!.Call("play_hit");
    }

    private void OnPowerChanged(PowerModel power)
    {
        if (power is BarrierPower) Synchronize();
    }

    private void OnPowerIncreased(PowerModel power, int amount, bool silent) => OnPowerChanged(power);
    private void OnPowerDecreased(PowerModel power, bool silent) => OnPowerChanged(power);
    private void OnLifeChanged(Creature creature) => Synchronize();

    private void Synchronize()
    {
        if (_creature == null || !GodotObject.IsInstanceValid(_creatureNode)) return;
        if (_creature.IsDead || _creature.CombatState == null)
        {
            FreeEffect();
            _hasBarrier = false;
            return;
        }

        bool hasBarrier = (_creature.GetPower<BarrierPower>()?.Amount ?? 0) > 0;
        if (!hasBarrier)
        {
            if (_hasBarrier && GodotObject.IsInstanceValid(_effect))
                _effect!.Call("play_break");
            _hasBarrier = false;
            return;
        }

        var visuals = _creatureNode!.Visuals;
        if (!GodotObject.IsInstanceValid(visuals) || !visuals.IsInsideTree()) return;

        int skin = ResolveSkin(visuals);
        bool replaced = !GodotObject.IsInstanceValid(_effect) || _effectParent != visuals || _skin != skin;
        if (replaced && !CreateEffect(visuals, skin)) return;

        FitToVisuals(visuals);
        if (replaced || !_hasBarrier) _effect!.Call("play_start");
        _hasBarrier = true;
    }

    private int ResolveSkin(NCreatureVisuals visuals)
    {
        if (_creature?.Player?.Character is not PenanceCharacter) return 0;
        // Prefer the displayed model, with the per-player network state as a fallback.
        for (int i = 0; i < ScenePaths.Length; i++)
            if (visuals.SceneFilePath == PenanceCharacter.GetVisualPath(i)) return i;
        return PenanceSkinState.GetSkin(_creature.Player);
    }

    private bool CreateEffect(NCreatureVisuals visuals, int skin)
    {
        FreeEffect();
        if (MissingScenes[skin]) return false;
        var scene = Scenes[skin] ??= GD.Load<PackedScene>(ScenePaths[skin]);
        if (scene == null)
        {
            MissingScenes[skin] = true;
            GD.PushWarning($"[PenanceMod] Barrier scene missing: {ScenePaths[skin]}");
            return false;
        }

        _effect = scene.Instantiate<AnimatedSprite2D>();
        _effect.Name = "Penance_BarrierVfx";
        _effect.Set("start_visible", false);
        // Keep the translucent shield above the body, below separate creature UI.
        _effect.ZIndex = 1;
        _effectParent = visuals;
        _skin = skin;
        visuals.AddChild(_effect);
        return true;
    }

    private void FitToVisuals(NCreatureVisuals visuals)
    {
        if (_effect == null || !GodotObject.IsInstanceValid(visuals.Bounds)) return;
        var bounds = visuals.Bounds.GetRect();
        float diameter = Mathf.Max(bounds.Size.X, bounds.Size.Y);
        if (diameter <= 0f) return;
        // The baked shell is approximately 210 px across, centred 90 px above its foot anchor.
        float scale = Mathf.Clamp(diameter * 1.12f / 210f, 0.5f, 4f);
        _effect.Scale = Vector2.One * scale;
        _effect.Position = bounds.GetCenter() + new Vector2(0f, 90f * scale);
    }

    private void FreeEffect()
    {
        if (GodotObject.IsInstanceValid(_effect))
        {
            _effect!.Hide();
            // QueueFree runs at frame end. Release the stable name before a
            // same-frame skin change/revival installs the replacement node.
            _effect.Name = $"Penance_BarrierVfx_Retired_{_effect.GetInstanceId()}";
            _effect.QueueFree();
        }
        _effect = null;
        _effectParent = null;
        _skin = -1;
    }
}
