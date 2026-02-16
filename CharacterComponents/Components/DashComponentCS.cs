using Godot;
using System;

namespace Components;

/// <summary>
/// 冲刺组件 C# 版 - 方向冲刺、次数、冷却
/// 
/// 冲刺时自动禁用 MoveComponentCS + 切换 GravityComponentCS 为 LOW 模式
/// </summary>
[GlobalClass]
public partial class DashComponentCS : CharacterComponentBaseCS
{
    #region 信号

    [Signal] public delegate void DashStartedEventHandler(Vector2 direction);
    [Signal] public delegate void DashEndedEventHandler();
    [Signal] public delegate void DashCountChangedEventHandler(int current, int maxCount);
    [Signal] public delegate void DashReadyEventHandler();

    public event Action<Vector2> OnDashStarted;
    public event Action OnDashEnded;
    public event Action<int, int> OnDashCountChanged;
    public event Action OnDashReady;

    #endregion

    #region 导出属性

    [ExportGroup("冲刺参数")]
    [Export] public float DashSpeed { get; set; } = 800f;
    [Export] public float DashDuration { get; set; } = 0.1f;
    [Export] public int MaxDashCount { get; set; } = 1;
    [Export] public float CooldownTime { get; set; } = 1f;

    [ExportGroup("依赖")]
    [Export] public InputComponentCS InputComp { get; set; }
    [Export] public MoveComponentCS MoveComp { get; set; }
    [Export] public GravityComponentCS GravityComp { get; set; }

    #endregion

    #region 状态

    public bool IsDashing { get; private set; }
    public int CurrentDashCount { get; private set; }
    public bool CanDash { get; private set; } = true;

    private float _dashTimer;
    private float _cooldownTimer;
    private Vector2 _dashDirection;
    private bool _cooldownActive;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        InputComp ??= FindComponent<InputComponentCS>();
        MoveComp ??= FindComponent<MoveComponentCS>();
        GravityComp ??= FindComponent<GravityComponentCS>();

        if (InputComp != null)
            InputComp.OnDashPressed += OnDashPressedHandler;

        CurrentDashCount = MaxDashCount;
    }

    protected override void OnDisable()
    {
        if (IsDashing)
        {
            IsDashing = false;
            _dashTimer = 0f;
            if (MoveComp != null) MoveComp.Enabled = true;
            if (GravityComp != null) GravityComp.SetMode(GravityComponentCS.GravityMode.Normal);
            EmitSignal(SignalName.DashEnded);
            OnDashEnded?.Invoke();
        }
        _cooldownActive = false;
        _cooldownTimer = 0f;
    }

    protected override void OnEnable()
    {
        CanDash = true;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled || Character == null) return;

        // 冷却计时
        if (_cooldownActive)
        {
            _cooldownTimer -= delta;
            if (_cooldownTimer <= 0f)
            {
                _cooldownActive = false;
                CanDash = true;
                EmitSignal(SignalName.DashReady);
                OnDashReady?.Invoke();
            }
        }

        // 冲刺进行中
        if (IsDashing)
        {
            Character.Velocity = _dashDirection * DashSpeed;
            _dashTimer -= delta;
            if (_dashTimer <= 0f)
                EndDash();
        }

        // 着地恢复冲刺次数
        if (Character.IsOnFloor() && CurrentDashCount < MaxDashCount)
            RestoreDash(MaxDashCount - CurrentDashCount);
    }

    #endregion

    #region API

    public void StartDash(Vector2 overrideDirection = default)
    {
        if (overrideDirection != Vector2.Zero)
            _dashDirection = overrideDirection.Normalized();
        else
            DetermineDirection();

        IsDashing = true;
        _dashTimer = DashDuration;

        // 消耗冲刺次数
        CurrentDashCount--;
        EmitSignal(SignalName.DashCountChanged, CurrentDashCount, MaxDashCount);
        OnDashCountChanged?.Invoke(CurrentDashCount, MaxDashCount);

        // 禁用移动和重力
        if (MoveComp != null) MoveComp.Enabled = false;
        if (GravityComp != null) GravityComp.SetMode(GravityComponentCS.GravityMode.Low);

        Character.Velocity = _dashDirection * DashSpeed;
        EmitSignal(SignalName.DashStarted, _dashDirection);
        OnDashStarted?.Invoke(_dashDirection);
    }

    public void RestoreDash(int amount = 1)
    {
        CurrentDashCount = Math.Min(CurrentDashCount + amount, MaxDashCount);
        EmitSignal(SignalName.DashCountChanged, CurrentDashCount, MaxDashCount);
        OnDashCountChanged?.Invoke(CurrentDashCount, MaxDashCount);
    }

    #endregion

    #region 内部

    private void OnDashPressedHandler()
    {
        if (!Enabled || !CanDashNow()) return;
        StartDash();
    }

    private void EndDash()
    {
        IsDashing = false;

        // 恢复移动和重力
        if (MoveComp != null) MoveComp.Enabled = true;
        if (GravityComp != null) GravityComp.SetMode(GravityComponentCS.GravityMode.Normal);

        // 减少向上冲刺后的滞空
        if (Character.Velocity.Y < 0)
        {
            var vel = Character.Velocity;
            vel.Y *= 0.6f;
            Character.Velocity = vel;
        }

        // 冷却开始
        _cooldownActive = true;
        _cooldownTimer = CooldownTime;
        CanDash = false;

        EmitSignal(SignalName.DashEnded);
        OnDashEnded?.Invoke();
    }

    private void DetermineDirection()
    {
        if (InputComp != null)
        {
            var inputDir = InputComp.GetDirection();
            if (inputDir.LengthSquared() > 0.1f)
            {
                _dashDirection = inputDir.Normalized();
                return;
            }
        }

        // 无输入时使用角色朝向
        if (Character != null)
        {
            var heading = Character.Get("heading");
            if (heading.VariantType == Variant.Type.Vector2)
            {
                _dashDirection = heading.AsVector2();
                return;
            }
        }
        _dashDirection = Vector2.Right;
    }

    private bool CanDashNow() => CanDash && CurrentDashCount > 0 && !IsDashing;

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["is_dashing"] = IsDashing,
            ["can_dash"] = CanDashNow(),
            ["current_dash_count"] = CurrentDashCount,
            ["max_dash_count"] = MaxDashCount,
            ["dash_speed"] = DashSpeed,
            ["dash_duration"] = DashDuration,
            ["cooldown_time"] = CooldownTime,
            ["cooldown_remaining"] = _cooldownActive ? _cooldownTimer : 0f,
            ["dash_direction"] = _dashDirection,
        };
    }

    #endregion

    #region GDScript 兼容

    public void start_dash(Vector2 overrideDir = default) => StartDash(overrideDir);
    public void restore_dash(int amount = 1) => RestoreDash(amount);

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "is_dashing": return true; // read-only
            case "current_dash_count": CurrentDashCount = value.AsInt32(); return true;
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "is_dashing" => IsDashing,
            "can_dash" => CanDashNow(),
            "current_dash_count" => CurrentDashCount,
            "max_dash_count" => MaxDashCount,
            "_dash_direction" => _dashDirection,
            _ => base._Get(property),
        };
    }

    #endregion
}
