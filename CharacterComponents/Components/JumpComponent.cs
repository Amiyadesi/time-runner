using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class JumpComponent : CharacterComponentBase
{
	[Signal] public delegate void JumpedEventHandler();
	[Signal] public delegate void LandedEventHandler();

	public event Action OnJumped;
	public event Action OnLanded;

	[ExportGroup("Jump")]
	[Export] public float MinJumpSpeed { get; set; } = 200f;
	[Export] public float MaxJumpSpeed { get; set; } = 600f;
	[Export] public float BaseMinJumpSpeed { get; set; } = 200f;
	[Export] public float BaseMaxJumpSpeed { get; set; } = 600f;
	[Export] public int MaxJumpCount { get; set; } = 1;
	[Export] public float HoldTimeMax { get; set; } = 0.1f;
	[Export] public float EarlyReleaseDamping { get; set; } = 0.5f;

	[ExportGroup("Assist")]
	[Export] public float CoyoteTime { get; set; } = 0.2f;
	[Export] public float PreJumpTime { get; set; } = 0.15f;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	public bool IsJumping { get; private set; }
	public int CurrentJumpCount { get; private set; }
	public float JumpHoldTimer { get; private set; }
	private float _coyoteTimer;
	private float _preJumpTimer;
	private bool _preJumpHeld;
	private bool _wasOnFloor = true;

	protected override void CharacterComponentReady()
	{
		InputComponent ??= FindComponent<InputComponent>();

		if (InputComponent != null)
		{
			InputComponent.OnJumpPressed += OnJumpPressedHandler;
			InputComponent.OnJumpReleased += OnJumpReleasedHandler;
		}
	}

	public override void _Ready()
	{
		if (BaseMinJumpSpeed <= 0f)
			BaseMinJumpSpeed = MinJumpSpeed;
		if (BaseMaxJumpSpeed <= 0f)
			BaseMaxJumpSpeed = MaxJumpSpeed;
		base._Ready();
	}

	protected override void OnDisable()
	{
		IsJumping = false;
		JumpHoldTimer = 0f;
		_coyoteTimer = 0f;
		_preJumpTimer = 0f;
		_preJumpHeld = false;
	}

	protected override void OnEnable()
	{
		if (Character != null && Character.IsOnFloor())
		{
			_wasOnFloor = true;
			_coyoteTimer = CoyoteTime;
		}
		else
		{
			_wasOnFloor = false;
			_coyoteTimer = 0f;
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled || Character == null) return;

		bool onFloor = Character.IsOnFloor();

		if (onFloor)
		{
			_coyoteTimer = CoyoteTime;
			CurrentJumpCount = 0;
		}
		else
		{
			_coyoteTimer = Mathf.Max(0f, _coyoteTimer - delta);
			if (_coyoteTimer <= 0f && CurrentJumpCount == 0)
				CurrentJumpCount = 1;
		}

		if (!_wasOnFloor && onFloor)
			HandleLanded();
		_wasOnFloor = onFloor;

		if (_preJumpTimer > 0f)
		{
			_preJumpTimer -= delta;
			if (onFloor)
			{
				ExecuteJump();
				return;
			}
		}

		if (IsJumping && !IsReleased())
		{
			JumpHoldTimer += delta;
			if (JumpHoldTimer < HoldTimeMax)
			{
				float t = Mathf.Clamp(JumpHoldTimer / HoldTimeMax, 0f, 1f);
				float targetSpeed = Mathf.Lerp(MinJumpSpeed, MaxJumpSpeed, t);
				var vel = Character.Velocity;
				if (vel.Y < 0 && Mathf.Abs(vel.Y) < targetSpeed)
				{
					vel.Y = -targetSpeed;
					Character.Velocity = vel;
				}
			}
		}
	}

	private void OnJumpPressedHandler()
	{
		if (!Enabled) return;

		if (CurrentJumpCount < MaxJumpCount && _coyoteTimer > 0)
			ExecuteJump();
		else
		{
			_preJumpTimer = PreJumpTime;
			_preJumpHeld = true;
		}
	}

	private void OnJumpReleasedHandler()
	{
		if (IsJumping && Character != null && Character.Velocity.Y < 0)
		{
			var vel = Character.Velocity;
			vel.Y *= EarlyReleaseDamping;
			Character.Velocity = vel;
		}
		_preJumpHeld = false;
	}

	private void ExecuteJump()
	{
		IsJumping = true;
		JumpHoldTimer = 0f;
		_coyoteTimer = 0f;
		_preJumpTimer = 0f;
		CurrentJumpCount++;

		var vel = Character.Velocity;
		vel.Y = -MinJumpSpeed;
		Character.Velocity = vel;

		EmitSignal(SignalName.Jumped);
		OnJumped?.Invoke();

		InputComponent?.ConsumeBufferedInput("jump");
	}

	private void HandleLanded()
	{
		if (IsJumping)
			IsJumping = false;
		EmitSignal(SignalName.Landed);
		OnLanded?.Invoke();
	}

	private bool IsReleased()
	{
		if (InputComponent != null)
			return !InputComponent.IsJumpBeingHeld();
		return true;
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
			["is_jumping"] = IsJumping,
			["jump_hold_timer"] = JumpHoldTimer,
			["coyote_timer"] = _coyoteTimer,
			["pre_jump_timer"] = _preJumpTimer,
			["min_jump_speed"] = MinJumpSpeed,
			["max_jump_speed"] = MaxJumpSpeed,
			["hold_time_max"] = HoldTimeMax,
			["is_on_floor"] = Character?.IsOnFloor() ?? false,
		};
	}

	public override bool _Set(StringName property, Variant value)
	{
		switch ((string)property)
		{
			case "is_jumping": return true;
		}
		return base._Set(property, value);
	}

	public override Variant _Get(StringName property)
	{
		return (string)property switch
		{
			"is_jumping" => IsJumping,
			"jump_hold_timer" => JumpHoldTimer,
			_ => base._Get(property),
		};
	}
}
