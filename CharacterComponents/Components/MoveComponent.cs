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

	[Export] public float BaseSpeed { get; set; } = 400f;
	[Export] public float Acceleration { get; set; } = 2048f;
	[Export] public float SpeedMultiplier { get; set; } = 1f;
	[Export] public float AirSpeedMultiplier { get; set; } = 0.5f;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	public bool IsMoving { get; private set; }
	public float Speed { get; set; }
	private bool _prevMoving;

	protected override void CharacterComponentReady()
	{
		InputComponent ??= FindComponent<InputComponent>();
	}

	public override void _Ready()
	{
		Speed = BaseSpeed;
		base._Ready();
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

		float effectiveSpeed = Speed * SpeedMultiplier;
		float targetVx = dir.X * effectiveSpeed;
		var vel = Character.Velocity;
		vel.X = Mathf.MoveToward(vel.X, targetVx, Acceleration * delta);
		Character.Velocity = vel;

		bool onFloor = Character.IsOnFloor();
		IsMoving = onFloor && Mathf.Abs(Character.Velocity.X) > 1f;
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
