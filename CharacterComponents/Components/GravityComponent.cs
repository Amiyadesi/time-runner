using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class GravityComponent : CharacterComponentBase
{
	[Signal] public delegate void StartedFallingEventHandler();
	[Signal] public delegate void LandedEventHandler();

	public event Action OnStartedFalling;
	public event Action OnLanded;

	[Export] public float GravityForce { get; set; } = 980f;
	[Export] public float LowGravityMultiplier { get; set; } = 0.1f;
	[Export] public float MaxFallSpeed { get; set; } = 1200f;

	public enum GravityMode { Normal, Low, None }

	public GravityMode Mode { get; private set; } = GravityMode.Normal;
	private bool _wasOnFloor;
	private BuffComponent _buff;

	protected override void CharacterComponentReady()
	{
		_buff ??= FindComponent<BuffComponent>();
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

		float gravityMultiplier = 1f;
		if (_buff != null)
			gravityMultiplier = _buff.GetGravityMultiplier();

		switch (Mode)
		{
			case GravityMode.Normal:
				Character.Velocity += new Vector2(0, GravityForce * gravityMultiplier * delta);
				break;
			case GravityMode.Low:
				Character.Velocity += new Vector2(0, GravityForce * LowGravityMultiplier * gravityMultiplier * delta);
				break;
			case GravityMode.None:
				break;
		}

		if (Character.Velocity.Y > MaxFallSpeed)
		{
			var vel = Character.Velocity;
			vel.Y = MaxFallSpeed;
			Character.Velocity = vel;
		}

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

	public void SetMode(GravityMode mode)
	{
		Mode = mode;
	}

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
}
