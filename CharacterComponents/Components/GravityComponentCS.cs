using Godot;
using System;

namespace Components;

/// <summary>
/// 重力组件 C# 版 - 管理角色的重力和下落行为
/// 
/// 支持正常重力、低重力、无重力三种模式
/// DashComponent 冲刺时切换为 LOW 模式
/// </summary>
[GlobalClass]
public partial class GravityComponentCS : CharacterComponentBaseCS
{
    #region 枚举

    public enum GravityMode { Normal, Low, None }

    #endregion

    #region 信号

    [Signal] public delegate void StartedFallingEventHandler();
    [Signal] public delegate void LandedEventHandler();

    public event Action OnStartedFalling;
    public event Action OnLanded;

    #endregion

    #region 导出属性

    [Export] public float GravityForce { get; set; } = 980f;
    [Export] public float LowGravityMultiplier { get; set; } = 0.1f;
    [Export] public float MaxFallSpeed { get; set; } = 1200f;

    #endregion

    #region 状态

    public GravityMode Mode { get; private set; } = GravityMode.Normal;
    private bool _wasOnFloor;

    #endregion

    #region 生命周期

    protected override void CharacterComponentReady()
    {
        _wasOnFloor = true;
    }

    protected override void OnDisable()
    {
        if (Character != null)
            _wasOnFloor = Character.IsOnFloor();
    }

    protected override void OnEnable()
    {
        if (Character != null)
            _wasOnFloor = Character.IsOnFloor();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!SelfDriven) return;
        PhysicsTick((float)delta);
    }

    public override void PhysicsTick(float delta)
    {
        if (!Enabled || Character == null) return;

        var vel = Character.Velocity;

        switch (Mode)
        {
            case GravityMode.Normal:
                vel.Y += GravityForce * delta;
                break;
            case GravityMode.Low:
                vel.Y += GravityForce * LowGravityMultiplier * delta;
                break;
            case GravityMode.None:
                break;
        }

        // 限制最大下落速度
        if (vel.Y > MaxFallSpeed)
            vel.Y = MaxFallSpeed;

        Character.Velocity = vel;

        // 着地/离地检测
        bool onFloor = Character.IsOnFloor();
        if (!_wasOnFloor && onFloor)
        {
            EmitSignal(SignalName.Landed);
            OnLanded?.Invoke();
        }
        else if (_wasOnFloor && !onFloor && Character.Velocity.Y > 0)
        {
            EmitSignal(SignalName.StartedFalling);
            OnStartedFalling?.Invoke();
        }
        _wasOnFloor = onFloor;
    }

    #endregion

    #region API

    public void SetMode(GravityMode mode) => Mode = mode;

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["gravity_force"] = GravityForce,
            ["gravity_mode"] = Mode.ToString(),
            ["low_gravity_multiplier"] = LowGravityMultiplier,
            ["max_fall_speed"] = MaxFallSpeed,
            ["is_on_floor"] = Character?.IsOnFloor() ?? false,
        };
    }

    #endregion

    #region GDScript 兼容

    /// <summary>
    /// GDScript 调用: gravity_component.set_mode(mode_int)
    /// GDS GravityMode enum: NORMAL=0, LOW=1, NONE=2 (与 C# 枚举值一致)
    /// </summary>
    public void set_mode(int mode) => SetMode((GravityMode)mode);
    public void set_mode(GravityMode mode) => SetMode(mode);

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "gravity_mode":
                Mode = (GravityMode)value.AsInt32();
                return true;
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "gravity_mode" => (int)Mode,
            "gravity_force" => GravityForce,
            "max_fall_speed" => MaxFallSpeed,
            _ => base._Get(property),
        };
    }

    #endregion
}
