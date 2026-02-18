using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class DashComponent : CharacterComponentBase
{
	[Signal] public delegate void DashStartedEventHandler(Vector2 direction);
	[Signal] public delegate void DashEndedEventHandler();
	[Signal] public delegate void DashCountChangedEventHandler(int current, int maxCount);
	[Signal] public delegate void DashReadyEventHandler();

	public event Action<Vector2> OnDashStarted;
	public event Action OnDashEnded;
	public event Action<int, int> OnDashCountChanged;
	public event Action OnDashReady;

	[ExportGroup("Dash")]
	[Export] public float DashSpeed { get; set; } = 800f;
	[Export] public float DashDuration { get; set; } = 0.1f;
	[Export] public int MaxDashCount { get; set; } = 1;
	[Export] public float CooldownTime { get; set; } = 1f;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	public bool IsDashing { get; private set; }
	public int CurrentDashCount { get; private set; }
	public bool CanDash { get; private set; } = true;

	private float _dashTimer;
	private float _cooldownTimer;
	private Vector2 _dashDirection;
	private bool _cooldownActive;
	private BuffComponent _buff;

	private StringName DashStateName => $"dash_{Character?.GetInstanceId() ?? 0}";
	private StringName WallSlideStateName => $"wall_slide_{Character?.GetInstanceId() ?? 0}";
	private StringName WallDashChargeStateName => $"wall_dash_charge_{Character?.GetInstanceId() ?? 0}";

	protected override void CharacterComponentReady()
	{
		InputComponent ??= FindComponent<InputComponent>();
		_buff ??= FindComponent<BuffComponent>();
		if (InputComponent != null)
			InputComponent.OnDashPressed += OnDashPressedHandler;
		CurrentDashCount = MaxDashCount;
	}

	protected override void OnDisable()
	{
		if (IsDashing)
		{
			IsDashing = false;
			_dashTimer = 0f;
			DeactivateState(DashStateName);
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

		if (IsDashing)
		{
			float dashSpeed = GetDashSpeed();
			Character.Velocity = _dashDirection * dashSpeed;
			_dashTimer -= delta;
			if (_dashTimer <= 0f)
				EndDash();
		}

		if (Character.IsOnFloor() && CurrentDashCount < MaxDashCount)
			RestoreDash(MaxDashCount - CurrentDashCount);
	}

	public void StartDash(Vector2 overrideDirection = default)
	{
		if (overrideDirection != Vector2.Zero)
			_dashDirection = overrideDirection.Normalized();
		else
			DetermineDirection();

		IsDashing = true;
		_dashTimer = DashDuration;

		CurrentDashCount--;
		EmitSignal(SignalName.DashCountChanged, CurrentDashCount, MaxDashCount);
		OnDashCountChanged?.Invoke(CurrentDashCount, MaxDashCount);

		ActivateState(DashStateName);

		float dashSpeed = GetDashSpeed();
		Character.Velocity = _dashDirection * dashSpeed;
		EmitSignal(SignalName.DashStarted, _dashDirection);
		OnDashStarted?.Invoke(_dashDirection);
	}

	public void RestoreDash(int amount = 1)
	{
		CurrentDashCount = Math.Min(CurrentDashCount + amount, MaxDashCount);
		EmitSignal(SignalName.DashCountChanged, CurrentDashCount, MaxDashCount);
		OnDashCountChanged?.Invoke(CurrentDashCount, MaxDashCount);
	}

	private void OnDashPressedHandler()
	{
		if (IsStateActive(WallSlideStateName) || IsStateActive(WallDashChargeStateName))
			return;
		if (!Enabled || !CanDashNow()) return;
		StartDash();
	}

	private void EndDash()
	{
		IsDashing = false;
		DeactivateState(DashStateName);

		if (Character.Velocity.Y < 0)
		{
			var vel = Character.Velocity;
			vel.Y *= 0.6f;
			Character.Velocity = vel;
		}

		_cooldownActive = true;
		_cooldownTimer = CooldownTime;
		CanDash = false;

		EmitSignal(SignalName.DashEnded);
		OnDashEnded?.Invoke();
	}

	private void DetermineDirection()
	{
		if (InputComponent != null)
		{
			var inputDir = InputComponent.GetDirection();
			if (inputDir.LengthSquared() > 0.1f)
			{
				_dashDirection = inputDir.Normalized();
				return;
			}
		}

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

	private float GetDashSpeed()
	{
		float speed = DashSpeed;
		if (_buff != null)
			speed *= _buff.GetSpeedMultiplier();
		return speed;
	}

	protected override void RegisterCoordinatorRules(StateCoordinator c)
	{
		c.AddRule(DashStateName, new[] { "MoveComponent" }, StateCoordinator.StateAction.Disable, 100);
		c.AddRule(DashStateName, new[] { "GravityComponent" }, StateCoordinator.StateAction.LowGravity, 100);
	}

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

	public void start_dash(Vector2 overrideDir = default) => StartDash(overrideDir);
	public void restore_dash(int amount = 1) => RestoreDash(amount);

	public override bool _Set(StringName property, Variant value)
	{
		switch ((string)property)
		{
			case "is_dashing": return true;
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
}
