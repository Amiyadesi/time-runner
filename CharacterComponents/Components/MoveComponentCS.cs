using Godot;
using System;

namespace Components;

/// <summary>
/// 移动组件 C# 版 - 管理角色的水平地面移动
/// 
/// 依赖 InputComponentCS 提供输入方向
/// 自动处理加速/减速
/// </summary>
[GlobalClass]
public partial class MoveComponentCS : CharacterComponentBaseCS
{
    #region 信号

    [Signal] public delegate void StartedMovingEventHandler();
    [Signal] public delegate void StoppedMovingEventHandler();

    public event Action OnStartedMoving;
    public event Action OnStoppedMoving;

    #endregion

    #region 导出属性

    [Export] public float Speed { get; set; } = 400f;
    [Export] public float Acceleration { get; set; } = 2048f;
    [Export] public float SpeedMultiplier { get; set; } = 1f;
    [Export] public float AirSpeedMultiplier { get; set; } = 0.5f;

    [ExportGroup("依赖")]
    [Export] public InputComponentCS InputComp { get; set; }

    #endregion

    #region 状态

    public bool IsMoving { get; private set; }
    private bool _prevMoving;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        InputComp ??= FindComponent<InputComponentCS>();
    }

    protected override void OnDisable()
    {
        if (IsMoving)
        {
            IsMoving = false;
            _prevMoving = false;
            EmitSignal(SignalName.StoppedMoving);
            OnStoppedMoving?.Invoke();
        }
    }

    protected override void OnEnable()
    {
        _prevMoving = false;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled || Character == null) return;

        var dir = Vector2.Zero;
        if (InputComp != null)
            dir = InputComp.GetDirection();

        float targetVx = dir.X * Speed * SpeedMultiplier;
        var vel = Character.Velocity;
        vel.X = Mathf.MoveToward(vel.X, targetVx, Acceleration * delta);
        Character.Velocity = vel;

        // 移动状态变化检测
        IsMoving = Mathf.Abs(Character.Velocity.X) > 1f;
        if (IsMoving && !_prevMoving)
        {
            EmitSignal(SignalName.StartedMoving);
            OnStartedMoving?.Invoke();
        }
        else if (!IsMoving && _prevMoving)
        {
            EmitSignal(SignalName.StoppedMoving);
            OnStoppedMoving?.Invoke();
        }
        _prevMoving = IsMoving;
    }

    #endregion

    #region API

    public void SetSpeedMultiplier(float multiplier) => SpeedMultiplier = multiplier;

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["speed"] = Speed,
            ["acceleration"] = Acceleration,
            ["speed_multiplier"] = SpeedMultiplier,
            ["is_moving"] = IsMoving,
            ["current_velocity_x"] = Character?.Velocity.X ?? 0f,
        };
    }

    #endregion

    #region GDScript 兼容

    public void set_speed_multiplier(float multiplier) => SetSpeedMultiplier(multiplier);

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "speed": Speed = value.AsSingle(); return true;
            case "acceleration": Acceleration = value.AsSingle(); return true;
            case "speed_multiplier": SpeedMultiplier = value.AsSingle(); return true;
            case "is_moving": return true; // read-only
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "speed" => Speed,
            "acceleration" => Acceleration,
            "speed_multiplier" => SpeedMultiplier,
            "is_moving" => IsMoving,
            _ => base._Get(property),
        };
    }

    #endregion
}
