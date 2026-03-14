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

	private GravityMode _savedMode = GravityMode.Normal;

	public enum GravityMode { Normal, Low, None }

	public GravityMode Mode { get; private set; } = GravityMode.Normal;
	[Export] public float BaseGravityForce { get; set; } = 980f;
	private bool _wasOnFloor;

	protected override void CharacterComponentReady()
	{
		_wasOnFloor = true;
	}

	public override void _Ready()
	{
		if (BaseGravityForce <= 0f)
			BaseGravityForce = GravityForce;
		base._Ready();

		// Keep gravity frozen during death and restore on respawn.
		GameEvents.PlayerDied += OnPlayerDied;
		GameEvents.PlayerRespawned += OnPlayerRespawned;
	}

	public override void _ExitTree()
	{
		GameEvents.PlayerDied -= OnPlayerDied;
		GameEvents.PlayerRespawned -= OnPlayerRespawned;
		base._ExitTree();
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

	private void OnPlayerDied(Godot.Collections.Dictionary _)
	{
		// Freeze gravity on death so the body does not continue accelerating.
		_savedMode = Mode;
		Mode = GravityMode.None;
	}

	private void OnPlayerRespawned(Godot.Collections.Dictionary _)
	{
		// Restore the gravity mode the player had prior to dying.
		Mode = _savedMode;
	}

	public void Reset()
	{
		Mode = GravityMode.Normal;
		_wasOnFloor = true;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled || Character == null) return;

		switch (Mode)
		{
			case GravityMode.Normal:
				Character.Velocity += new Vector2(0, GravityForce * delta);
				break;
			case GravityMode.Low:
				Character.Velocity += new Vector2(0, GravityForce * LowGravityMultiplier * delta);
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
