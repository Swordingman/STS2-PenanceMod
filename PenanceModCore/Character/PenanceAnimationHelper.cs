using Godot;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using PenanceMod.PenanceModCode.Powers;

namespace PenanceMod.PenanceModCode.Character;

internal enum PenancePose
{
    Normal,
    Skill1,
    Skill2,
    Skill3
}

internal static class PenanceAnimationHelper
{
    private const string IdleNormal = "idle_loop";
    private const string IdleSkill1 = "Skill_1_Idle";
    private const string IdleSkill2 = "Skill_2_Loop";
    private const string IdleSkill3 = "Skill_3_Idle";

    private const string BeginSkill1 = "Skill_1_Begin";
    private const string BeginSkill2 = "Skill_2_Begin";
    private const string BeginSkill3 = "Skill_3_Begin";

    private const string AttackNormal = "attack";
    private const string AttackSkill1 = "Skill_1_Attack";
    private const string AttackSkill3 = "Skill_3_Attack";

    private const string Hurt = "hurt";
    private const string Cast = "cast";
    private const string Die = "die";

    private const string TriggerPoseNormal = "PenancePoseNormal";
    private const string TriggerPoseSkill1 = "PenancePoseSkill1";
    private const string TriggerPoseSkill2 = "PenancePoseSkill2";
    private const string TriggerPoseSkill3 = "PenancePoseSkill3";

    public static CreatureAnimator CreateAnimator(MegaSprite controller)
    {
        NCreature? creatureNode = FindCreatureNode(controller);

        var tracker = new PenancePoseTracker();

        if (creatureNode != null)
            tracker.Initialize(creatureNode.Entity);

        PenancePose CurrentPose() => tracker.CurrentPose;

        // ============================================================
        // Idle
        // ============================================================

        var idleNormal = new AnimState(IdleNormal, true);
        var idleSkill1 = new AnimState(IdleSkill1, true);
        var idleSkill2 = new AnimState(IdleSkill2, true);
        var idleSkill3 = new AnimState(IdleSkill3, true);

        // ============================================================
        // Begin
        // ============================================================

        var beginSkill1 = new AnimState(BeginSkill1)
        {
            NextState = idleSkill1
        };

        var beginSkill2 = new AnimState(BeginSkill2)
        {
            NextState = idleSkill2
        };

        var beginSkill3 = new AnimState(BeginSkill3)
        {
            NextState = idleSkill3
        };

        // ============================================================
        // Attack
        // ============================================================

        var attackNormal = new AnimState(AttackNormal);
        var attackSkill1 = new AnimState(AttackSkill1);
        var attackSkill3 = new AnimState(AttackSkill3);

        // Skill2 故意没有 Attack。

        // ============================================================
        // Other
        // ============================================================

        var hurt = new AnimState(Hurt);
        var cast = new AnimState(Cast);
        var die = new AnimState(Die);

        // 战斗开始时不额外播放 Begin。
        // 如果角色一生成就已经有某种状态，直接站到对应 Idle。
        AnimState initialIdle = tracker.CurrentPose switch
        {
            PenancePose.Skill1 => idleSkill1,
            PenancePose.Skill2 => idleSkill2,
            PenancePose.Skill3 => idleSkill3,
            _ => idleNormal
        };

        var animator = new CreatureAnimator(initialIdle, controller);

        // ============================================================
        // 游戏自己的 Idle Trigger
        //
        // 四个条件互斥，因为判断的是 tracker.CurrentPose，
        // 所以这里不存在 AddAnyState 注册顺序优先级问题。
        // ============================================================

        animator.AddAnyState(
            "Idle",
            idleSkill1,
            () => CurrentPose() == PenancePose.Skill1);

        animator.AddAnyState(
            "Idle",
            idleSkill2,
            () => CurrentPose() == PenancePose.Skill2);

        animator.AddAnyState(
            "Idle",
            idleSkill3,
            () => CurrentPose() == PenancePose.Skill3);

        animator.AddAnyState(
            "Idle",
            idleNormal,
            () => CurrentPose() == PenancePose.Normal);

        // ============================================================
        // 自定义姿态切换 Trigger
        //
        // Skill1:
        // Skill_1_Begin -> Skill_1_Idle
        //
        // Skill2:
        // Skill_2_Begin -> Skill_2_Loop
        //
        // Skill3:
        // Skill_3_Begin -> Skill_3_Idle
        // ============================================================

        animator.AddAnyState(TriggerPoseNormal, idleNormal);
        animator.AddAnyState(TriggerPoseSkill1, beginSkill1);
        animator.AddAnyState(TriggerPoseSkill2, beginSkill2);
        animator.AddAnyState(TriggerPoseSkill3, beginSkill3);

        // ============================================================
        // Attack
        // ============================================================

        animator.AddAnyState(
            "Attack",
            attackSkill1,
            () => CurrentPose() == PenancePose.Skill1);

        animator.AddAnyState(
            "Attack",
            attackSkill3,
            () => CurrentPose() == PenancePose.Skill3);

        animator.AddAnyState(
            "Attack",
            attackNormal,
            () => CurrentPose() == PenancePose.Normal);

        /*
         * Skill2 不注册 Attack。
         *
         * CurrentPose == Skill2 时：
         *
         * Skill1 Attack -> false
         * Skill3 Attack -> false
         * Normal Attack -> false
         *
         * 因此 CreatureAnimator 不会切动画，
         * Skill_2_Loop 会继续正常播放。
         */

        // ============================================================
        // Hit / Cast / Dead
        // ============================================================

        animator.AddAnyState("Hit", hurt);
        animator.AddAnyState("Cast", cast);
        animator.AddAnyState("Dead", die);

        // ============================================================
        // Watcher
        // ============================================================

        if (creatureNode != null)
        {
            AttachPoseWatcher(
                creatureNode,
                controller,
                animator,
                tracker);
        }
        else
        {
            GD.PushWarning(
                "[Penance Animation] Could not find NCreature for Spine controller. " +
                "Dynamic pose switching will be disabled.");
        }

        return animator;
    }

    public static string GetIdleAnimationName(PenancePose pose)
    {
        return pose switch
        {
            PenancePose.Skill1 => IdleSkill1,
            PenancePose.Skill2 => IdleSkill2,
            PenancePose.Skill3 => IdleSkill3,
            _ => IdleNormal
        };
    }

    public static string GetPoseTrigger(PenancePose pose)
    {
        return pose switch
        {
            PenancePose.Skill1 => TriggerPoseSkill1,
            PenancePose.Skill2 => TriggerPoseSkill2,
            PenancePose.Skill3 => TriggerPoseSkill3,
            _ => TriggerPoseNormal
        };
    }

    public static bool IsPoseAnimation(string animationName)
    {
        return animationName is
            IdleNormal or
            IdleSkill1 or
            IdleSkill2 or
            IdleSkill3 or
            BeginSkill1 or
            BeginSkill2 or
            BeginSkill3;
    }

    public static bool ShouldReturnToPose(string animationName)
    {
        return animationName is
            AttackNormal or
            AttackSkill1 or
            AttackSkill3 or
            Hurt or
            Cast;
    }

    public static string? GetCurrentAnimationName(NCreature creatureNode)
    {
        if (!creatureNode.SpineAnimation.IsValid)
            return null;

#if STS2_BETA

        using MegaTrackEntry? track =
            creatureNode.SpineAnimation.GetCurrentTrack();

        return track?.GetAnimationName();

#else

        MegaTrackEntry? track =
            creatureNode.SpineAnimation.GetCurrentTrack();

        return track?.GetAnimationName();

#endif
    }

    public static string GetTrackAnimationName(GodotObject trackEntryObject)
    {
#if STS2_BETA

        using MegaTrackEntry track =
            new MegaTrackEntry(trackEntryObject);

        return track.GetAnimationName();

#else

        MegaTrackEntry track =
            new MegaTrackEntry(trackEntryObject);

        return track.GetAnimationName();

#endif
    }

    private static NCreature? FindCreatureNode(MegaSprite controller)
    {
        Node? node = controller.BoundObject as Node;

        while (node != null)
        {
            if (node is NCreature creature)
                return creature;

            node = node.GetParent();
        }

        return null;
    }

    private static void AttachPoseWatcher(
        NCreature creatureNode,
        MegaSprite controller,
        CreatureAnimator animator,
        PenancePoseTracker tracker)
    {
        const string watcherName = "PenancePoseWatcher";

        if (creatureNode.GetNodeOrNull<Node>(watcherName) != null)
            return;

        var watcher = new PenancePoseWatcher
        {
            Name = watcherName
        };

        watcher.Initialize(
            creatureNode,
            controller,
            animator,
            tracker);

        creatureNode.AddChild(watcher);
    }
}

/// <summary>
/// 记录三个特殊姿态的“最近激活时间”。
///
/// 这里没有固定 Skill2 > Skill3 > Skill1 优先级。
///
/// 某个条件只有在：
/// false -> true
///
/// 时才会获得新的 serial。
///
/// serial 最大的、目前仍然成立的姿态获胜。
/// </summary>
internal sealed class PenancePoseTracker
{
    private long _serial;

    private bool _skill1Active;
    private bool _skill2Active;
    private bool _skill3Active;

    private long _skill1Serial;
    private long _skill2Serial;
    private long _skill3Serial;

    public PenancePose CurrentPose { get; private set; } =
        PenancePose.Normal;

    public void Initialize(Creature creature)
    {
        _serial = 0;

        _skill1Active = false;
        _skill2Active = false;
        _skill3Active = false;

        _skill1Serial = 0;
        _skill2Serial = 0;
        _skill3Serial = 0;

        CurrentPose = PenancePose.Normal;

        Update(creature);
    }

    /// <summary>
    /// 返回 CurrentPose 是否发生变化。
    /// </summary>
    public bool Update(Creature creature)
    {
        bool skill1 =
            HasVigor(creature) ||
            GetStrength(creature) >= 5;

        bool skill2 =
            GetThornAura(creature) >= 20;

        bool skill3 =
            GetJudgement(creature) >= 15 &&
            GetStrength(creature) >= 8;

        /*
         * 只有 false -> true 才刷新 serial。
         *
         * 同一帧多个条件一起跨过阈值时，
         * 轮询无法知道游戏内部真正的先后顺序。
         *
         * 这里的平局处理顺序为：
         *
         * Skill1 -> Skill3 -> Skill2
         *
         * 因此同一次 Update 内同时激活时 Skill2 最后。
         *
         * 注意：
         * 这只是“同一帧同时成立”的平局规则，
         * 不是正常情况下的固定优先级。
         */

        if (skill1 && !_skill1Active)
            _skill1Serial = ++_serial;

        if (skill3 && !_skill3Active)
            _skill3Serial = ++_serial;

        if (skill2 && !_skill2Active)
            _skill2Serial = ++_serial;

        _skill1Active = skill1;
        _skill2Active = skill2;
        _skill3Active = skill3;

        PenancePose oldPose = CurrentPose;

        CurrentPose = FindLatestActivePose();

        return CurrentPose != oldPose;
    }

    private PenancePose FindLatestActivePose()
    {
        PenancePose result = PenancePose.Normal;
        long latestSerial = 0;

        if (_skill1Active && _skill1Serial > latestSerial)
        {
            latestSerial = _skill1Serial;
            result = PenancePose.Skill1;
        }

        if (_skill2Active && _skill2Serial > latestSerial)
        {
            latestSerial = _skill2Serial;
            result = PenancePose.Skill2;
        }

        if (_skill3Active && _skill3Serial > latestSerial)
        {
            result = PenancePose.Skill3;
        }

        return result;
    }

    private static bool HasVigor(Creature creature)
    {
        return (creature.GetPower<VigorPower>()?.Amount ?? 0) > 0;
    }

    private static int GetStrength(Creature creature)
    {
        return creature.GetPower<StrengthPower>()?.Amount ?? 0;
    }

    private static int GetJudgement(Creature creature)
    {
        return creature.GetPower<JudgementPower>()?.Amount ?? 0;
    }

    private static int GetThornAura(Creature creature)
    {
        return creature.GetPower<ThornAuraPower>()?.Amount ?? 0;
    }
}

/// <summary>
/// 负责：
///
/// 1. 每帧观察 Power 条件是否发生变化。
/// 2. Idle / Begin 状态允许新的姿态立即覆盖旧姿态。
/// 3. Attack / Hit / Cast 中不强切。
/// 4. 动作结束后进入当前最新姿态。
/// </summary>
internal partial class PenancePoseWatcher : Node
{
    private NCreature? _creatureNode;

    private CreatureAnimator? _animator;

    private PenancePoseTracker? _tracker;

    /// <summary>
    /// 当前视觉上已经进入的姿态。
    ///
    /// 注意它和 tracker.CurrentPose 不一定始终一样。
    /// 比如攻击过程中条件变化时，tracker 会先更新，
    /// 但视觉要等攻击播完再切。
    /// </summary>
    private PenancePose _displayedPose =
        PenancePose.Normal;

    public void Initialize(
        NCreature creatureNode,
        MegaSprite controller,
        CreatureAnimator animator,
        PenancePoseTracker tracker)
    {
        _creatureNode = creatureNode;
        _animator = animator;
        _tracker = tracker;

        _displayedPose = tracker.CurrentPose;

        controller.ConnectAnimationCompleted(
            Callable.From<GodotObject, GodotObject, GodotObject>(
                OnAnimationCompleted));
    }

    public override void _Process(double delta)
    {
        if (_creatureNode == null ||
            _animator == null ||
            _tracker == null)
        {
            return;
        }

        Creature creature = _creatureNode.Entity;

        if (creature.IsDead)
            return;

        /*
         * 先更新条件。
         *
         * 即使现在正在攻击，也必须更新 tracker，
         * 否则就无法知道攻击结束后最新应该去哪一个姿态。
         */
        _tracker.Update(creature);

        PenancePose desiredPose =
            _tracker.CurrentPose;

        bool hasPendingPoseChange =
            desiredPose != _displayedPose;

        if (!hasPendingPoseChange)
            return;

        string? currentAnimation =
            PenanceAnimationHelper
                .GetCurrentAnimationName(_creatureNode);

        if (string.IsNullOrEmpty(currentAnimation))
            return;

        string desiredIdle =
            PenanceAnimationHelper
                .GetIdleAnimationName(desiredPose);

        /*
         * 有时候游戏自己触发了 Idle，
         * 已经帮我们切到了正确姿态。
         *
         * 这种情况只同步 displayedPose，
         * 不重复播放 Begin。
         */
        if (currentAnimation == desiredIdle)
        {
            _displayedPose = desiredPose;
            return;
        }

        /*
         * 如果当前是 Idle 或 Begin，
         * 新满足的姿态可以立即覆盖旧姿态。
         *
         * 例如：
         *
         * Skill_1_Begin
         *      ↓
         * 此时 Skill3 后满足
         *      ↓
         * 立刻切 Skill_3_Begin
         */
        if (PenanceAnimationHelper
            .IsPoseAnimation(currentAnimation))
        {
            EnterPose(
                desiredPose,
                playBegin: true);

            return;
        }

        /*
         * 否则当前大概率处于：
         *
         * attack
         * Skill_1_Attack
         * Skill_3_Attack
         * hurt
         * cast
         *
         * 不打断。
         *
         * tracker 已经记住最新姿态，
         * 等 AnimationCompleted 再处理。
         */
    }

    private void OnAnimationCompleted(
        GodotObject _,
        GodotObject __,
        GodotObject trackEntryObject)
    {
        if (_creatureNode == null ||
            _animator == null ||
            _tracker == null)
        {
            return;
        }

        Creature creature = _creatureNode.Entity;

        if (creature.IsDead)
            return;

        string animationName;

        try
        {
            animationName =
                PenanceAnimationHelper
                    .GetTrackAnimationName(trackEntryObject);
        }
        catch (System.Exception e)
        {
            GD.PushWarning(
                $"[Penance Animation] Failed to read completed animation: {e.Message}");

            return;
        }

        /*
         * Begin 自己已经通过 NextState 排好了对应 Idle。
         *
         * Idle 循环完成也不需要处理。
         *
         * Dead 更不能返回。
         *
         * 所以这里只管动作类动画。
         */
        if (!PenanceAnimationHelper
            .ShouldReturnToPose(animationName))
        {
            return;
        }

        /*
         * 动画播放过程中 Power 可能发生了变化。
         *
         * 再更新一次，确保使用最新状态。
         */
        _tracker.Update(creature);

        PenancePose desiredPose =
            _tracker.CurrentPose;

        /*
         * 如果动作前后的姿态没有变化：
         *
         * Skill1 Attack
         * -> Skill1 Idle
         *
         * 不重新播放 Skill_1_Begin。
         */
        if (desiredPose == _displayedPose)
        {
            EnterPose(
                desiredPose,
                playBegin: false);

            return;
        }

        /*
         * 如果动作过程中姿态变化：
         *
         * Skill1 Attack
         * -> 条件变化
         * -> Skill3 成为最新姿态
         * -> Skill_3_Begin
         * -> Skill_3_Idle
         */
        EnterPose(
            desiredPose,
            playBegin: true);
    }

    private void EnterPose(
        PenancePose pose,
        bool playBegin)
    {
        if (_animator == null)
            return;

        _displayedPose = pose;

        if (playBegin)
        {
            /*
             * Normal 没有 Begin，
             * TriggerPoseNormal 本身直接进入 idle_loop。
             */
            string trigger =
                PenanceAnimationHelper
                    .GetPoseTrigger(pose);

            _animator.SetTrigger(trigger);
        }
        else
        {
            /*
             * 姿态没变化，只是一次性动作结束，
             * 直接回对应 Idle。
             */
            _animator.SetTrigger("Idle");
        }
    }
}