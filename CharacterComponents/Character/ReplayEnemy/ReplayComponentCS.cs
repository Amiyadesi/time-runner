using Godot;
using System;

namespace Components;

/// <summary>
/// 回放组件 C# 版 - 消费录制帧驱动角色行为
/// 
/// 两种回放模式：
///   INPUT - 将录制的输入注入 InputComponentCS，由角色组件驱动物理
///   PATH  - 直接操控 velocity 追踪录制的位置
/// 
/// 使用 C# ReplayFrame struct（零 GC）
/// </summary>
[GlobalClass]
public partial class ReplayComponentCS : ComponentBaseCS
{
    #region 枚举

    public enum ReplayMode { Input, Path }

    #endregion

    #region 信号

    [Signal] public delegate void ReplayStartedEventHandler();
    [Signal] public delegate void ReplayEndedEventHandler();
    [Signal] public delegate void ReplayFrameConsumedEventHandler();
    [Signal] public delegate void AboutToAppearEventHandler();

    // 动作信号 — VFX 连接用
    [Signal] public delegate void ActionDashStartedEventHandler(Vector2 direction);
    [Signal] public delegate void ActionDashEndedEventHandler();
    [Signal] public delegate void ActionJumpStartedEventHandler();
    [Signal] public delegate void ActionJumpEndedEventHandler();

    public event Action OnReplayStarted;
    public event Action OnReplayEnded;
    public event Action<ReplayFrame> OnFrameConsumed;
    public event Action OnAboutToAppear;
    public event Action<Vector2> OnActionDashStarted;
    public event Action OnActionDashEnded;
    public event Action OnActionJumpStarted;
    public event Action OnActionJumpEnded;

    #endregion

    #region 导出属性

    [Export] public RecordComponentCS RecordComp { get; set; }
    [Export] public float DelaySeconds { get; set; } = 2f;
    [Export] public ReplayMode Mode { get; set; } = ReplayMode.Input;
    [Export] public bool AutoStart { get; set; } = true;

    [ExportGroup("路径模式参数")]
    [Export] public float PathCorrectionStrength { get; set; } = 0.15f;
    [Export] public float PathSnapThreshold { get; set; } = 600f;

    [ExportGroup("外观")]
    [Export] public float AppearFadeTime { get; set; } = 0.15f;

    [ExportGroup("依赖")]
    [Export] public CharacterBody2D TargetCharacter { get; set; }
    [Export] public InputComponentCS InputComp { get; set; }
    [Export] public GravityComponentCS GravityComp { get; set; }

    #endregion

    #region 状态

    public bool IsReplaying { get; private set; }
    private bool _hasAppeared;
    private float _localTime;
    private AnimationPlayer _animPlayer;

    // 动作边沿检测
    private bool _prevReplayDashing;
    private bool _prevReplayJumping;

    #endregion

    #region 生命周期

    protected override void ComponentReady()
    {
        // 确保在 CharacterComponent 驱动能力组件之前注入输入
        ProcessPhysicsPriority = -1;

        // 绑定角色
        if (Owner is CharacterBody2D cb)
            TargetCharacter = cb;
        else if (GetParent() is CharacterBody2D pcb)
            TargetCharacter = pcb;

        if (TargetCharacter != null)
        {
            // 查找同级组件
            InputComp ??= FindChildRecursive<InputComponentCS>(TargetCharacter);
            GravityComp ??= FindChildRecursive<GravityComponentCS>(TargetCharacter);

            // AnimationPlayer 搜索
            _animPlayer = TargetCharacter.GetNodeOrNull<AnimationPlayer>("AnimationPlayer")
                       ?? TargetCharacter.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
            if (_animPlayer == null)
            {
                int count = TargetCharacter.GetChildCount();
                for (int i = 0; i < count && _animPlayer == null; i++)
                {
                    var child = TargetCharacter.GetChild(i);
                    if (child is AnimationPlayer ap) { _animPlayer = ap; break; }
                    int gc = child.GetChildCount();
                    for (int j = 0; j < gc; j++)
                    {
                        if (child.GetChild(j) is AnimationPlayer gap) { _animPlayer = gap; break; }
                    }
                }
            }

            TargetCharacter.Visible = false;
        }
    }

    protected override void OnDisable()
    {
        IsReplaying = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!Enabled || RecordComp == null) return;

        float dt = (float)delta;
        _localTime += dt;

        // 检查是否有成熟的帧可以消费
        var frame = TryConsumeFrame();
        if (!frame.HasValue) return;

        var f = frame.Value;

        if (!IsReplaying)
        {
            IsReplaying = true;
            EmitSignal(SignalName.ReplayStarted);
            OnReplayStarted?.Invoke();
        }

        if (!_hasAppeared)
            Appear();

        // 根据模式处理帧
        switch (Mode)
        {
            case ReplayMode.Input:
                ReplayInput(in f, dt);
                break;
            case ReplayMode.Path:
                ReplayPath(in f, dt);
                break;
        }

        // 动作信号
        EmitActionSignals(in f);

        // 同步动画
        SyncAnimation(in f);

        // 同步朝向
        if (TargetCharacter != null)
        {
            var headingVec = f.Heading >= 0 ? Vector2.Right : Vector2.Left;
            TargetCharacter.Set("heading", headingVec);
        }

        EmitSignal(SignalName.ReplayFrameConsumed);
        OnFrameConsumed?.Invoke(f);
    }

    #endregion

    #region 帧消费

    private ReplayFrame? TryConsumeFrame()
    {
        var peek = RecordComp.PeekFrame();
        if (!peek.HasValue) return null;

        // 检查延迟是否足够
        float elapsed = _localTime - peek.Value.Time;
        if (elapsed < DelaySeconds) return null;

        return RecordComp.ConsumeFrame();
    }

    #endregion

    #region INPUT 模式

    private void ReplayInput(in ReplayFrame frame, float delta)
    {
        if (InputComp == null) return;

        InputComp.SimulateMove(frame.InputDirection);

        if (frame.HasAction(ReplayFrame.FrameActions.Jump))
            InputComp.SimulateJump(true);
        // 注意：FrameActions 只记录 just_pressed 边沿
        // 如果帧没有 Jump 标记且上一帧有，说明已松开
        if (frame.HasAction(ReplayFrame.FrameActions.Dash))
            InputComp.SimulateDash(true);
    }

    #endregion

    #region 动作信号发射

    private void EmitActionSignals(in ReplayFrame frame)
    {
        bool curDashing = frame.HasAction(ReplayFrame.FrameActions.Dash);
        bool curJumping = frame.HasAction(ReplayFrame.FrameActions.Jump);

        if (curDashing && !_prevReplayDashing)
        {
            var dir = frame.InputDirection.LengthSquared() > 0.01f
                ? frame.InputDirection.Normalized()
                : new Vector2(frame.Heading >= 0 ? 1 : -1, 0);
            EmitSignal(SignalName.ActionDashStarted, dir);
            OnActionDashStarted?.Invoke(dir);
        }
        else if (!curDashing && _prevReplayDashing)
        {
            EmitSignal(SignalName.ActionDashEnded);
            OnActionDashEnded?.Invoke();
        }

        if (curJumping && !_prevReplayJumping)
        {
            EmitSignal(SignalName.ActionJumpStarted);
            OnActionJumpStarted?.Invoke();
        }
        else if (!curJumping && _prevReplayJumping)
        {
            EmitSignal(SignalName.ActionJumpEnded);
            OnActionJumpEnded?.Invoke();
        }

        _prevReplayDashing = curDashing;
        _prevReplayJumping = curJumping;
    }

    #endregion

    #region PATH 模式

    private void ReplayPath(in ReplayFrame frame, float delta)
    {
        if (TargetCharacter == null) return;

        var targetPos = frame.Position;
        var diff = targetPos - TargetCharacter.GlobalPosition;

        // 超远距离 → 直接瞬移
        if (diff.Length() > PathSnapThreshold)
        {
            TargetCharacter.GlobalPosition = targetPos;
            TargetCharacter.Velocity = frame.Velocity;
            return;
        }

        // 使用录制的速度为基础
        TargetCharacter.Velocity = frame.Velocity;

        // 位置校正
        if (diff.Length() > 2f)
        {
            float safeDelta = Mathf.Max(delta, 0.0001f);
            TargetCharacter.Velocity += diff * PathCorrectionStrength / safeDelta;
        }

        // PATH 模式下禁用重力组件
        if (GravityComp != null)
            GravityComp.Enabled = false;
    }

    #endregion

    #region 动画同步

    private void SyncAnimation(in ReplayFrame frame)
    {
        if (_animPlayer == null) return;
        if (string.IsNullOrEmpty(frame.AnimationName)) return;
        if (_animPlayer.CurrentAnimation != frame.AnimationName)
            _animPlayer.Play(frame.AnimationName);
    }

    #endregion

    #region 外观

    private void Appear()
    {
        _hasAppeared = true;
        if (TargetCharacter == null) return;

        EmitSignal(SignalName.AboutToAppear);
        OnAboutToAppear?.Invoke();

        TargetCharacter.Visible = true;

        // 淡入效果
        var sprite = TargetCharacter.GetNodeOrNull("Body/Sprite2D")
                  ?? TargetCharacter.GetNodeOrNull("%Body");
        if (sprite is CanvasItem ci)
        {
            float oldAlpha = ci.Modulate.A;
            ci.Modulate = new Color(ci.Modulate.R, ci.Modulate.G, ci.Modulate.B, 0f);
            var tw = TargetCharacter.CreateTween();
            tw.TweenProperty(ci, "modulate:a", oldAlpha, AppearFadeTime);
        }
    }

    #endregion

    #region 节点查找工具

    private static T FindChildRecursive<T>(Node node) where T : class
    {
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            var child = node.GetChild(i);
            if (child is T typed) return typed;
            var found = FindChildRecursive<T>(child);
            if (found != null) return found;
        }
        return null;
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["is_replaying"] = IsReplaying,
            ["replay_mode"] = Mode.ToString(),
            ["delay_seconds"] = DelaySeconds,
            ["local_time"] = _localTime,
            ["has_appeared"] = _hasAppeared,
            ["has_record_source"] = RecordComp != null,
            ["has_input_component"] = InputComp != null,
            ["has_gravity_component"] = GravityComp != null,
            ["buffer_available"] = RecordComp?.GetBufferSize() ?? 0,
        };
    }

    #endregion

    #region GDScript 兼容

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "record_component":
                RecordComp = value.As<RecordComponentCS>();
                return true;
            case "delay_seconds":
                DelaySeconds = value.AsSingle();
                return true;
            case "is_replaying": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "is_replaying" => IsReplaying,
            "delay_seconds" => DelaySeconds,
            "record_component" => RecordComp != null ? Variant.From(RecordComp) : default,
            _ => base._Get(property),
        };
    }

    #endregion
}
