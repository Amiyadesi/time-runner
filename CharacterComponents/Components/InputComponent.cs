using Godot;
using System;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 输入组件 - 统一的输入抽象层
/// 支持玩家/AI/回放三种输入源，提供 C# 事件和 Godot 信号
/// </summary>
[GlobalClass]
public partial class InputComponent : CharacterComponentBase
{
	#region 枚举

	public enum InputSource { Player, AI, Replay }

	#endregion

	#region Godot 信号

	[Signal] public delegate void MovementInputEventHandler(Vector2 direction);
	[Signal] public delegate void JumpPressedEventHandler();
	[Signal] public delegate void JumpReleasedEventHandler();
	[Signal] public delegate void DashPressedEventHandler();
	[Signal] public delegate void DashReleasedEventHandler();
	[Signal] public delegate void InteractPressedEventHandler();

	#endregion

	#region C# 事件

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

	#region 运行状态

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

		EmitSignal(SignalName.MovementInput, Direction);
		OnMovementInput?.Invoke(Direction);

		UpdateHoldTimers(delta);
		UpdateBuffer(delta);
	}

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

		if (Input.IsActionJustPressed(ActionJump))
			SimulateJump(true);
		else if (Input.IsActionJustReleased(ActionJump))
			SimulateJump(false);

		if (Input.IsActionJustPressed(ActionDash))
			SimulateDash(true);
		else if (Input.IsActionJustReleased(ActionDash))
			SimulateDash(false);

		if (Input.IsActionJustPressed(ActionInteract))
			SimulateInteract();
	}

	#endregion

	#region 输入注入

	public void SimulateMove(Vector2 dir)
	{
		Direction = dir;
	}

	public void SimulateJump(bool pressed)
	{
		if (pressed)
		{
			if (!IsJumpHeld)
			{
				IsJumpHeld = true;
				JumpHoldTime = 0f;
				Buffer("jump");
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
				Buffer("dash");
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

	#region Buffer helpers

	private void Buffer(string key)
	{
		if (BufferTime <= 0f) return;
		_inputBuffer[key] = BufferTime;
	}

	private void UpdateBuffer(float delta)
	{
		if (_inputBuffer.Count == 0) return;
		var keys = new List<string>(_inputBuffer.Keys);
		foreach (var key in keys)
		{
			float t = _inputBuffer[key] - delta;
			if (t <= 0f) _inputBuffer.Remove(key);
			else _inputBuffer[key] = t;
		}
	}

	public bool ConsumeBufferedInput(string key)
	{
		return _inputBuffer.Remove(key);
	}

	public bool HasBufferedInput(string key)
	{
		return _inputBuffer.ContainsKey(key);
	}

	#endregion

	#region 运行状态查询

	public Vector2 GetDirection() => Direction;
	public bool IsJumpBeingHeld() => IsJumpHeld;
	public bool IsDashBeingHeld() => IsDashHeld;

	#endregion

	#region 内部

	private void UpdateHoldTimers(float delta)
	{
		if (IsJumpHeld) JumpHoldTime += delta;
		if (IsDashHeld) DashHoldTime += delta;
	}

	private void ClearAll()
	{
		Direction = Vector2.Zero;
		IsJumpHeld = false;
		IsDashHeld = false;
		JumpHoldTime = 0f;
		DashHoldTime = 0f;
		_inputBuffer.Clear();
	}

	#endregion

	#region 自省

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["type"] = "InputComponent",
			["direction"] = Direction,
			["is_jump_held"] = IsJumpHeld,
			["is_dash_held"] = IsDashHeld,
			["jump_hold_time"] = JumpHoldTime,
			["dash_hold_time"] = DashHoldTime,
			["input_source"] = Source.ToString(),
		};
	}

	#endregion

	#region GDScript 兼容

	public override bool _Set(StringName property, Variant value)
	{
		switch ((string)property)
		{
			case "input_source": Source = (InputSource)value.AsInt32(); return true;
			case "buffer_time": BufferTime = value.AsSingle(); return true;
		}
		return base._Set(property, value);
	}

	public override Variant _Get(StringName property)
	{
		return (string)property switch
		{
			"direction" => Direction,
			"is_jump_held" => IsJumpHeld,
			"is_dash_held" => IsDashHeld,
			"input_source" => (int)Source,
			"buffer_time" => BufferTime,
			_ => base._Get(property),
		};
	}

	#endregion
}
