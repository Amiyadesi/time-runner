using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class MoveComponent : CharacterComponentBase
{
	[Signal] public delegate void StartedMovingEventHandler();
	[Signal] public delegate void StoppedMovingEventHandler();

	public event Action OnStartedMoving;
	public event Action OnStoppedMoving;

	[Export] public float Speed { get; set; } = 400f;
	[Export] public float Acceleration { get; set; } = 2048f;
	[Export] public float SpeedMultiplier { get; set; } = 1f;
	[Export] public float AirSpeedMultiplier { get; set; } = 0.5f;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	public bool IsMoving { get; private set; }
	private bool _prevMoving;
	private BuffComponent _buff;

	protected override void CharacterComponentReady()
	{
		InputComponent ??= FindComponent<InputComponent>();
		_buff ??= FindComponent<BuffComponent>();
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

		Vector2 dir = Vector2.Zero;
		if (InputComponent != null)
			dir = InputComponent.GetDirection();

		float speedMultiplier = SpeedMultiplier;
		float speedAdd = 0f;
		if (_buff != null)
		{
			speedMultiplier *= _buff.GetSpeedMultiplier();
			speedAdd += _buff.GetSpeedAdd();
		}

		float baseSpeed = Speed * speedMultiplier + speedAdd;
		float targetVx = dir.X * baseSpeed;
		var vel = Character.Velocity;
		vel.X = Mathf.MoveToward(vel.X, targetVx, Acceleration * delta);
		Character.Velocity = vel;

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

	public void SetSpeedMultiplier(float multiplier) => SpeedMultiplier = multiplier;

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

	public void set_speed_multiplier(float multiplier) => SetSpeedMultiplier(multiplier);

	public override bool _Set(StringName property, Variant value)
	{
		switch ((string)property)
		{
			case "speed": Speed = value.AsSingle(); return true;
			case "acceleration": Acceleration = value.AsSingle(); return true;
			case "speed_multiplier": SpeedMultiplier = value.AsSingle(); return true;
			case "is_moving": return true;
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
}
