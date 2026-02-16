using Godot;
using System;

namespace Components;

/// <summary>
/// 跳跃组件 C# 版 - 可变高度跳跃、土狼时间、预输入
/// 
/// 依赖 InputComponentCS (跳跃输入) + GravityComponentCS (可选)
/// </summary>
[GlobalClass]
public partial class JumpComponentCS : CharacterComponentBaseCS
{
    #region 信号

    [Signal] public delegate void JumpedEventHandler();
    [Signal] public delegate void LandedEventHandler();

    public event Action OnJumped;
    public event Action OnLanded;

    #endregion

    #region 导出属性

    [ExportGroup("跳跃参数")]
    [Export] public float MinJumpSpeed { get; set; } = 200f;
    [Export] public float MaxJumpSpeed { get; set; } = 600f;
    [Export] public float HoldTimeMax { get; set; } = 0.1f;
    [Export] public float EarlyReleaseDamping { get; set; } = 0.5f;

    [ExportGroup("辅助机制")]
    [Export] public float CoyoteTime { get; set; } = 0.2f;
    [Export] public float PreJumpTime { get; set; } = 0.15f;

    [ExportGroup("依赖")]
    [Export] public InputComponentCS InputComp { get; set; }
    [Export] public GravityComponentCS GravityComp { get; set; }

    #endregion

    #region 状态

    public bool IsJumping { get; private set; }
    public float JumpHoldTimer { get; private set; }
    private float _coyoteTimer;
    private float _preJumpTimer;
    private bool _preJumpHeld;
    private bool _wasOnFloor = true;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        InputComp ??= FindComponent<InputComponentCS>();
        GravityComp ??= FindComponent<GravityComponentCS>();

        if (InputComp != null)
        {
            InputComp.OnJumpPressed += OnJumpPressedHandler;
            InputComp.OnJumpReleased += OnJumpReleasedHandler;
        }
    }

    protected override void OnDisable()
    {
        IsJumping = false;
        JumpHoldTimer = 0f;
        _coyoteTimer = 0f;
        _preJumpTimer = 0f;
        _preJumpHeld = false;
    }

    protected override void OnEnable()
    {
        if (Character != null && Character.IsOnFloor())
        {
            _wasOnFloor = true;
            _coyoteTimer = CoyoteTime;
        }
        else
        {
            _wasOnFloor = false;
            _coyoteTimer = 0f;
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled || Character == null) return;

        bool onFloor = Character.IsOnFloor();

        // 土狼时间管理
        if (onFloor)
            _coyoteTimer = CoyoteTime;
        else
            _coyoteTimer = Mathf.Max(0f, _coyoteTimer - delta);

        // 着地检测
        if (!_wasOnFloor && onFloor)
            HandleLanded();
        _wasOnFloor = onFloor;

        // 预输入检测
        if (_preJumpTimer > 0f)
        {
            _preJumpTimer -= delta;
            if (onFloor)
            {
                ExecuteJump();
                return;
            }
        }

        // 跳跃持续阶段：按住时增加速度
        if (IsJumping && !IsReleased())
        {
            JumpHoldTimer += delta;
            if (JumpHoldTimer < HoldTimeMax)
            {
                float t = Mathf.Clamp(JumpHoldTimer / HoldTimeMax, 0f, 1f);
                float targetSpeed = Mathf.Lerp(MinJumpSpeed, MaxJumpSpeed, t);
                var vel = Character.Velocity;
                if (vel.Y < 0 && Mathf.Abs(vel.Y) < targetSpeed)
                {
                    vel.Y = -targetSpeed;
                    Character.Velocity = vel;
                }
            }
        }
    }

    #endregion

    #region 输入回调

    private void OnJumpPressedHandler()
    {
        if (!Enabled) return;

        if (_coyoteTimer > 0f)
            ExecuteJump();
        else
        {
            _preJumpTimer = PreJumpTime;
            _preJumpHeld = true;
        }
    }

    private void OnJumpReleasedHandler()
    {
        if (IsJumping && Character != null && Character.Velocity.Y < 0)
        {
            // 提前松手，衰减上升速度 → 短跳
            var vel = Character.Velocity;
            vel.Y *= EarlyReleaseDamping;
            Character.Velocity = vel;
        }
        _preJumpHeld = false;
    }

    #endregion

    #region 内部

    private void ExecuteJump()
    {
        IsJumping = true;
        JumpHoldTimer = 0f;
        _coyoteTimer = 0f;
        _preJumpTimer = 0f;

        var vel = Character.Velocity;
        vel.Y = -MinJumpSpeed;
        Character.Velocity = vel;

        EmitSignal(SignalName.Jumped);
        OnJumped?.Invoke();

        InputComp?.ConsumeBufferedInput("jump");
    }

    private void HandleLanded()
    {
        if (IsJumping)
            IsJumping = false;
        EmitSignal(SignalName.Landed);
        OnLanded?.Invoke();
    }

    private bool IsReleased()
    {
        if (InputComp != null)
            return !InputComp.IsJumpBeingHeld();
        return true;
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["is_jumping"] = IsJumping,
            ["jump_hold_timer"] = JumpHoldTimer,
            ["coyote_timer"] = _coyoteTimer,
            ["pre_jump_timer"] = _preJumpTimer,
            ["min_jump_speed"] = MinJumpSpeed,
            ["max_jump_speed"] = MaxJumpSpeed,
            ["hold_time_max"] = HoldTimeMax,
            ["is_on_floor"] = Character?.IsOnFloor() ?? false,
        };
    }

    #endregion

    #region GDScript 兼容

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "is_jumping": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "is_jumping" => IsJumping,
            "jump_hold_timer" => JumpHoldTimer,
            _ => base._Get(property),
        };
    }

    #endregion
}
