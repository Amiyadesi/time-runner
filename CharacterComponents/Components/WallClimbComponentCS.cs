using Godot;
using System;

namespace Components;

/// <summary>
/// 爬墙/滑墙组件 C# 版 - 贴墙滑行和蹬墙跳
/// 
/// 依赖 InputComponentCS + GravityComponentCS + MoveComponentCS
/// </summary>
[GlobalClass]
public partial class WallClimbComponentCS : CharacterComponentBaseCS
{
    #region 信号

    [Signal] public delegate void WallSlideStartedEventHandler();
    [Signal] public delegate void WallSlideEndedEventHandler();
    [Signal] public delegate void WallJumpedEventHandler(Vector2 direction);

    public event Action OnWallSlideStarted;
    public event Action OnWallSlideEnded;
    public event Action<Vector2> OnWallJumped;

    #endregion

    #region 导出属性

    [ExportGroup("滑墙参数")]
    [Export] public float WallSlideSpeed { get; set; } = 80f;
    [Export] public float WallSlideGravity { get; set; } = 200f;

    [ExportGroup("蹬墙跳参数")]
    [Export] public Vector2 WallJumpSpeed { get; set; } = new(350f, 450f);
    [Export] public float WallJumpLockTime { get; set; } = 0.15f;

    [ExportGroup("依赖")]
    [Export] public InputComponentCS InputComp { get; set; }
    [Export] public GravityComponentCS GravityComp { get; set; }
    [Export] public MoveComponentCS MoveComp { get; set; }

    #endregion

    #region 状态

    public bool IsWallSliding { get; private set; }
    public Vector2 WallNormal { get; private set; }
    private float _wallJumpLockTimer;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        InputComp ??= FindComponent<InputComponentCS>();
        GravityComp ??= FindComponent<GravityComponentCS>();
        MoveComp ??= FindComponent<MoveComponentCS>();

        if (InputComp != null)
            InputComp.OnJumpPressed += OnJumpPressedHandler;
    }

    protected override void OnDisable()
    {
        if (IsWallSliding)
        {
            IsWallSliding = false;
            EmitSignal(SignalName.WallSlideEnded);
            OnWallSlideEnded?.Invoke();
        }
        if (_wallJumpLockTimer > 0f)
        {
            _wallJumpLockTimer = 0f;
            if (MoveComp != null) MoveComp.Enabled = true;
        }
    }

    protected override void OnEnable()
    {
        WallNormal = Vector2.Zero;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled || Character == null) return;

        // 蹬墙跳输入锁定倒计时
        if (_wallJumpLockTimer > 0f)
        {
            _wallJumpLockTimer -= delta;
            if (_wallJumpLockTimer <= 0f && MoveComp != null)
                MoveComp.Enabled = true;
        }

        bool wasSliding = IsWallSliding;
        IsWallSliding = CheckWallSlide();

        if (IsWallSliding)
        {
            ApplyWallSlide(delta);
            if (!wasSliding)
            {
                EmitSignal(SignalName.WallSlideStarted);
                OnWallSlideStarted?.Invoke();
            }
        }
        else if (wasSliding)
        {
            EmitSignal(SignalName.WallSlideEnded);
            OnWallSlideEnded?.Invoke();
        }
    }

    #endregion

    #region 内部

    private bool CheckWallSlide()
    {
        if (!Character.IsOnWall()) return false;
        if (Character.IsOnFloor()) return false;
        if (Character.Velocity.Y < 0) return false; // 上升中不贴墙

        if (InputComp != null)
        {
            WallNormal = Character.GetWallNormal();
            var inputDir = InputComp.GetDirection();
            // 输入方向与墙壁法线相反（朝墙推）才触发
            if (inputDir.Dot(WallNormal) < -0.1f)
                return true;
        }
        return false;
    }

    private void ApplyWallSlide(float delta)
    {
        var vel = Character.Velocity;
        vel.Y = Mathf.Min(vel.Y + WallSlideGravity * delta, WallSlideSpeed);
        Character.Velocity = vel;
    }

    private void OnJumpPressedHandler()
    {
        if (!Enabled || !IsWallSliding) return;
        ExecuteWallJump();
    }

    private void ExecuteWallJump()
    {
        IsWallSliding = false;
        EmitSignal(SignalName.WallSlideEnded);
        OnWallSlideEnded?.Invoke();

        // 蹬墙跳：沿墙壁法线方向弹出
        var vel = Character.Velocity;
        vel.X = WallNormal.X * WallJumpSpeed.X;
        vel.Y = -WallJumpSpeed.Y;
        Character.Velocity = vel;

        // 锁定移动输入
        if (MoveComp != null)
            MoveComp.Enabled = false;
        _wallJumpLockTimer = WallJumpLockTime;

        EmitSignal(SignalName.WallJumped, WallNormal);
        OnWallJumped?.Invoke(WallNormal);

        InputComp?.ConsumeBufferedInput("jump");
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["is_wall_sliding"] = IsWallSliding,
            ["wall_normal"] = WallNormal,
            ["wall_slide_speed"] = WallSlideSpeed,
            ["wall_jump_speed"] = WallJumpSpeed,
            ["wall_jump_lock_remaining"] = _wallJumpLockTimer,
        };
    }

    #endregion

    #region GDScript 兼容

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "is_wall_sliding": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "is_wall_sliding" => IsWallSliding,
            "wall_normal" => WallNormal,
            _ => base._Get(property),
        };
    }

    #endregion
}
