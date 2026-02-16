using Godot;
using System;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 输入组件 C# 版 - 统一的输入抽象层
/// 
/// 支持三种输入源：玩家(PLAYER)、AI、回放(REPLAY)
/// 其他组件通过 C# event 或 Godot Signal 监听输入
/// 外部（AI/回放）通过 SimulateMove/SimulateJump/SimulateDash 注入输入
/// </summary>
[GlobalClass]
public partial class InputComponentCS : CharacterComponentBaseCS
{
    #region 枚举

    public enum InputSource { Player, AI, Replay }

    #endregion

    #region Godot 信号（供 GDScript 监听）

    [Signal] public delegate void MovementInputEventHandler(Vector2 direction);
    [Signal] public delegate void JumpPressedEventHandler();
    [Signal] public delegate void JumpReleasedEventHandler();
    [Signal] public delegate void DashPressedEventHandler();
    [Signal] public delegate void DashReleasedEventHandler();
    [Signal] public delegate void InteractPressedEventHandler();

    #endregion

    #region C# 事件（供 C# 组件监听 - 零开销）

    public event Action<Vector2> OnMovementInput;
    public event Action OnJumpPressed;
    public event Action OnJumpReleased;
    public event Action OnDashPressed;
    public event Action OnDashReleased;
    public event Action OnInteractPressed;

    #endregion

    #region 导出属性

    [Export] public InputSource Source { get; set; } = InputSource.Player;
    [Export] public float BufferTime { get; set; } = 0.1f;

    [ExportGroup("输入映射")]
    [Export] public StringName ActionLeft { get; set; } = "left";
    [Export] public StringName ActionRight { get; set; } = "right";
    [Export] public StringName ActionUp { get; set; } = "up";
    [Export] public StringName ActionDown { get; set; } = "down";
    [Export] public StringName ActionJump { get; set; } = "jump";
    [Export] public StringName ActionDash { get; set; } = "dash";
    [Export] public StringName ActionInteract { get; set; } = "interact";

    #endregion

    #region 运行状态（只读）

    public Vector2 Direction { get; private set; }
    public bool IsJumpHeld { get; private set; }
    public bool IsDashHeld { get; private set; }
    public float JumpHoldTime { get; private set; }
    public float DashHoldTime { get; private set; }

    #endregion

    #region 输入缓冲

    private readonly Dictionary<string, float> _inputBuffer = new();

    #endregion

    #region 生命周期

    protected override void OnDisable() => ClearAll();
    protected override void OnEnable() => ClearAll();

    public override void Tick(float delta)
    {
        if (!Enabled) return;

        if (Source == InputSource.Player)
            ProcessPlayerInput();

        // 发射信号 + 事件
        EmitSignal(SignalName.MovementInput, Direction);
        OnMovementInput?.Invoke(Direction);

        UpdateHoldTimers(delta);
        UpdateBuffer(delta);
    }

    // InputComponent 在 _Process 中运行（与 GDS 版一致）
    public override void _Process(double delta)
    {
        if (!SelfDriven) return;
        Tick((float)delta);
    }

    #endregion

    #region 玩家输入处理

    private void ProcessPlayerInput()
    {
        var dir = Vector2.Zero;
        dir.X = Input.GetActionStrength(ActionRight) - Input.GetActionStrength(ActionLeft);
        dir.Y = Input.GetActionStrength(ActionDown) - Input.GetActionStrength(ActionUp);
        SimulateMove(dir);

        // 跳跃
        if (Input.IsActionJustPressed(ActionJump))
            SimulateJump(true);
        else if (Input.IsActionJustReleased(ActionJump))
            SimulateJump(false);

        // 冲刺
        if (Input.IsActionJustPressed(ActionDash))
            SimulateDash(true);
        else if (Input.IsActionJustReleased(ActionDash))
            SimulateDash(false);

        // 交互
        if (Input.IsActionJustPressed(ActionInteract))
            SimulateInteract();
    }

    #endregion

    #region 外部模拟接口（AI/回放注入输入）

    public void SimulateMove(Vector2 dir) => Direction = dir;

    public void SimulateJump(bool pressed)
    {
        if (pressed)
        {
            if (!IsJumpHeld)
            {
                IsJumpHeld = true;
                JumpHoldTime = 0f;
                BufferInput("jump");
                EmitSignal(SignalName.JumpPressed);
                OnJumpPressed?.Invoke();
            }
        }
        else
        {
            if (IsJumpHeld)
            {
                IsJumpHeld = false;
                EmitSignal(SignalName.JumpReleased);
                OnJumpReleased?.Invoke();
            }
        }
    }

    public void SimulateDash(bool pressed)
    {
        if (pressed)
        {
            if (!IsDashHeld)
            {
                IsDashHeld = true;
                DashHoldTime = 0f;
                BufferInput("dash");
                EmitSignal(SignalName.DashPressed);
                OnDashPressed?.Invoke();
            }
        }
        else
        {
            if (IsDashHeld)
            {
                IsDashHeld = false;
                EmitSignal(SignalName.DashReleased);
                OnDashReleased?.Invoke();
            }
        }
    }

    public void SimulateInteract()
    {
        EmitSignal(SignalName.InteractPressed);
        OnInteractPressed?.Invoke();
    }

    #endregion

    #region 输入查询

    public Vector2 GetDirection() => Enabled ? Direction : Vector2.Zero;

    public bool IsJumpBeingHeld() => IsJumpHeld;

    public bool HasBufferedInput(string action) => _inputBuffer.ContainsKey(action);

    public bool ConsumeBufferedInput(string action) => _inputBuffer.Remove(action);

    public void ClearAll()
    {
        Direction = Vector2.Zero;
        IsJumpHeld = false;
        IsDashHeld = false;
        JumpHoldTime = 0f;
        DashHoldTime = 0f;
        _inputBuffer.Clear();
    }

    #endregion

    #region 内部

    private void UpdateHoldTimers(float delta)
    {
        if (IsJumpHeld) JumpHoldTime += delta;
        if (IsDashHeld) DashHoldTime += delta;
    }

    private void BufferInput(string action)
    {
        _inputBuffer[action] = BufferTime;
    }

    private void UpdateBuffer(float delta)
    {
        List<string> expired = null;
        foreach (var kvp in _inputBuffer)
        {
            // Cannot modify during enumeration, collect expired
            if (kvp.Value - delta <= 0f)
            {
                expired ??= new List<string>(2);
                expired.Add(kvp.Key);
            }
        }

        if (expired != null)
        {
            foreach (var key in expired)
                _inputBuffer.Remove(key);
        }

        // Update remaining timers
        var keys = new List<string>(_inputBuffer.Keys);
        foreach (var key in keys)
            _inputBuffer[key] -= delta;
    }

    #endregion

    #region 自省

    public override Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["input_source"] = Source.ToString(),
            ["direction"] = Direction,
            ["is_jump_held"] = IsJumpHeld,
            ["is_dash_held"] = IsDashHeld,
            ["jump_hold_time"] = JumpHoldTime,
            ["dash_hold_time"] = DashHoldTime,
        };
    }

    #endregion

    #region GDScript 兼容别名

    // GDScript 代码调用 input_component.simulate_move(dir) 等
    public void simulate_move(Vector2 dir) => SimulateMove(dir);
    public void simulate_jump(bool pressed) => SimulateJump(pressed);
    public void simulate_dash(bool pressed) => SimulateDash(pressed);
    public void simulate_interact() => SimulateInteract();
    public Vector2 get_direction() => GetDirection();
    public bool is_jump_being_held() => IsJumpBeingHeld();
    public bool has_buffered_input(string action) => HasBufferedInput(action);
    public bool consume_buffered_input(string action) => ConsumeBufferedInput(action);
    public void clear_all() => ClearAll();

    public override bool _Set(StringName property, Variant value)
    {
        switch ((string)property)
        {
            case "input_source":
                Source = (InputSource)value.AsInt32();
                return true;
            case "direction":
                Direction = value.AsVector2();
                return true;
            case "is_jump_held":
                IsJumpHeld = value.AsBool();
                return true;
            case "is_dash_held":
                IsDashHeld = value.AsBool();
                return true;
        }
        return base._Set(property, value);
    }

    public override Variant _Get(StringName property)
    {
        return (string)property switch
        {
            "input_source" => (int)Source,
            "direction" => Direction,
            "is_jump_held" => IsJumpHeld,
            "is_dash_held" => IsDashHeld,
            "jump_hold_time" => JumpHoldTime,
            "dash_hold_time" => DashHoldTime,
            _ => base._Get(property),
        };
    }

    #endregion
}
