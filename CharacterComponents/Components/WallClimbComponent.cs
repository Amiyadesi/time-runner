using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class WallClimbComponent : CharacterComponentBase
{
	[Signal] public delegate void WallSlideStartedEventHandler();
	[Signal] public delegate void WallSlideEndedEventHandler();
	[Signal] public delegate void WallJumpedEventHandler(Vector2 direction);

	public event Action OnWallSlideStarted;
	public event Action OnWallSlideEnded;
	public event Action<Vector2> OnWallJumped;

	[ExportGroup("Wall Slide")]
	[Export] public float WallSlideSpeed { get; set; } = 80f;
	[Export] public float WallSlideGravity { get; set; } = 200f;
	[Export] public bool StickyWallSlide { get; set; } = true;
	[Export] public bool ExitByOppositeInput { get; set; } = true;
	[Export] public float OppositeExitThreshold { get; set; } = 0.25f;

	[ExportGroup("Wall Jump")]
	[Export] public Vector2 WallJumpSpeed { get; set; } = new Vector2(350f, 450f);
	[Export] public float WallJumpLockTime { get; set; } = 0.15f;

	[ExportGroup("Wall Dash")]
	[Export] public bool EnableWallDashCharge { get; set; } = true;
	[Export] public float WallDashChargeMaxTime { get; set; } = 0.35f;
	[Export] public bool FreezeOnWallDashCharge { get; set; } = true;
	[Export] public float WallDashVerticalBias { get; set; } = 0.6f;

	[ExportGroup("Debug")]
	[Export] public bool DebugStateLogs { get; set; } = false;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	public bool IsWallSliding { get; private set; }
	public Vector2 WallNormal { get; private set; } = Vector2.Zero;
	public bool IsWallDashCharging { get; private set; }
	private float _wallJumpLockTimer;
	private float _wallDashChargeTimer;

	private StringName WallSlideStateName => $"wall_slide_{Character?.GetInstanceId() ?? 0}";
	private StringName WallDashChargeStateName => $"wall_dash_charge_{Character?.GetInstanceId() ?? 0}";
	private StringName WallJumpLockStateName => $"wall_jump_lock_{Character?.GetInstanceId() ?? 0}";
	private StringName WallDashFireStateName => $"wall_dash_fire_{Character?.GetInstanceId() ?? 0}";

	protected override void CharacterComponentReady()
	{
		InputComponent ??= FindComponent<InputComponent>();
		if (InputComponent != null)
		{
			InputComponent.OnJumpPressed += OnJumpPressedHandler;
			InputComponent.OnDashPressed += OnDashPressedHandler;
			InputComponent.OnDashReleased += OnDashReleasedHandler;
		}
	}

	protected override void OnDisable()
	{
		if (IsWallSliding)
			EndWallSlide();

		IsWallDashCharging = false;
		_wallDashChargeTimer = 0f;
		if (_wallJumpLockTimer > 0f)
		{
			_wallJumpLockTimer = 0f;
			DeactivateState(WallJumpLockStateName);
		}

		DeactivateState(WallSlideStateName);
		DeactivateState(WallDashChargeStateName);
	}

	protected override void OnEnable()
	{
		WallNormal = Vector2.Zero;
		IsWallDashCharging = false;
		_wallDashChargeTimer = 0f;
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled || Character == null) return;

		ReconcileStates();

		if (_wallJumpLockTimer > 0f)
		{
			_wallJumpLockTimer -= delta;
			if (_wallJumpLockTimer <= 0f)
			{
				LogState("Wall jump lock expired");
				DeactivateState(WallJumpLockStateName);
			}
		}

		if (IsWallDashCharging)
		{
			_wallDashChargeTimer += delta;
			if (FreezeOnWallDashCharge)
				Character.Velocity = Vector2.Zero;

			if (_wallDashChargeTimer >= WallDashChargeMaxTime)
				ReleaseWallDash();

			if (!Character.IsOnWall() || Character.IsOnFloor())
				CancelWallDashCharge();

			return;
		}

		bool wasSliding = IsWallSliding;
		IsWallSliding = CheckWallSlide();

		if (IsWallSliding)
		{
			ApplyWallSlide(delta);
			if (!wasSliding)
			{
				LogState("Enter wall slide");
				ActivateState(WallSlideStateName);
				EmitSignal(SignalName.WallSlideStarted);
				OnWallSlideStarted?.Invoke();
			}
		}
		else if (wasSliding)
		{
			EndWallSlide();
		}

		if (IsWallSliding && ExitByOppositeInput && InputComponent != null)
		{
			var inputDir = InputComponent.GetDirection();
			if (inputDir.Dot(WallNormal) > OppositeExitThreshold)
			{
				LogState($"Exit wall slide by opposite input: dot={inputDir.Dot(WallNormal):0.00}");
				EndWallSlide();
			}
		}
	}

	private void ReconcileStates()
	{
		bool invalidSlideState = IsStateActive(WallSlideStateName) &&
			(!Character.IsOnWall() || Character.IsOnFloor() || Character.Velocity.Y < 0 || _wallJumpLockTimer > 0);

		if (invalidSlideState)
		{
			LogState($"Reconcile wall_slide: onWall={Character.IsOnWall()} onFloor={Character.IsOnFloor()} vy={Character.Velocity.Y:0.0} lock={_wallJumpLockTimer:0.00}");
			if (IsWallSliding)
			{
				IsWallSliding = false;
				EmitSignal(SignalName.WallSlideEnded);
				OnWallSlideEnded?.Invoke();
			}
			DeactivateState(WallSlideStateName);
		}

		bool invalidChargeState = IsStateActive(WallDashChargeStateName) &&
			(!Character.IsOnWall() || Character.IsOnFloor());

		if (invalidChargeState || (IsWallDashCharging && (!Character.IsOnWall() || Character.IsOnFloor())))
		{
			LogState($"Reconcile wall_dash_charge: onWall={Character.IsOnWall()} onFloor={Character.IsOnFloor()} timer={_wallDashChargeTimer:0.00}");
			IsWallDashCharging = false;
			_wallDashChargeTimer = 0f;
			DeactivateState(WallDashChargeStateName);
		}
	}

	private bool CheckWallSlide()
	{
		if (!Character.IsOnWall()) return false;
		if (Character.IsOnFloor()) return false;
		if (Character.Velocity.Y < 0) return false;
		if (_wallJumpLockTimer > 0) return false; // 墙跳锁定期间不重新进入滑墙

		if (InputComponent != null)
		{
			WallNormal = Character.GetWallNormal();
			if (StickyWallSlide)
				return true;

			var inputDir = InputComponent.GetDirection();
			return inputDir.Dot(WallNormal) < -0.1f;
		}
		return false;
	}

	private void ApplyWallSlide(float delta)
	{
		var vel = Character.Velocity;
		vel.Y = Mathf.Min(vel.Y + WallSlideGravity * delta, WallSlideSpeed);
		Character.Velocity = vel;
	}

	private void OnJumpPressedHandler()
	{
		if (!Enabled || !IsWallSliding) return;
		if (IsWallDashCharging)
			CancelWallDashCharge();
		ExecuteWallJump();
	}

	private void OnDashPressedHandler()
	{
		if (!Enabled || !EnableWallDashCharge) return;
		if (!IsWallSliding || IsWallDashCharging) return;

		IsWallDashCharging = true;
		_wallDashChargeTimer = 0f;
		LogState("Enter wall dash charge");
		ActivateState(WallDashChargeStateName);
		if (FreezeOnWallDashCharge)
			Character.Velocity = Vector2.Zero;
	}

	private void OnDashReleasedHandler()
	{
		if (!Enabled || !IsWallDashCharging) return;
		ReleaseWallDash();
	}

	private void ReleaseWallDash()
	{
		if (!IsWallDashCharging) return;
		LogState($"Release wall dash: charge={_wallDashChargeTimer:0.00}");
		IsWallDashCharging = false;
		_wallDashChargeTimer = 0f;
		DeactivateState(WallDashChargeStateName);
		EndWallSlide();
		ActivateState(WallDashFireStateName);
		DeactivateState(WallDashFireStateName);
	}

	private void CancelWallDashCharge()
	{
		LogState("Cancel wall dash charge");
		IsWallDashCharging = false;
		_wallDashChargeTimer = 0f;
		DeactivateState(WallDashChargeStateName);
	}

	private Vector2 BuildWallDashDirection()
	{
		float horizontal = Mathf.Sign(WallNormal.X);
		if (Mathf.IsZeroApprox(horizontal))
			horizontal = Character.Heading == Vector2.Left ? 1f : -1f;

		float vertical = 0f;
		if (InputComponent != null)
		{
			var input = InputComponent.GetDirection();
			if (input.Y < -0.25f) vertical = -WallDashVerticalBias;
			else if (input.Y > 0.25f) vertical = WallDashVerticalBias;
		}

		return new Vector2(horizontal, vertical).Normalized();
	}

	private void EndWallSlide()
	{
		if (!IsWallSliding) return;
		LogState("End wall slide");
		IsWallSliding = false;
		DeactivateState(WallSlideStateName);
		EmitSignal(SignalName.WallSlideEnded);
		OnWallSlideEnded?.Invoke();
	}

	private void ExecuteWallJump()
	{
		LogState("Execute wall jump");
		IsWallSliding = false;
		DeactivateState(WallSlideStateName);
		ActivateState(WallJumpLockStateName);
		_wallJumpLockTimer = WallJumpLockTime;

		EmitSignal(SignalName.WallSlideEnded);
		OnWallSlideEnded?.Invoke();

		var vel = Character.Velocity;
		vel.X = WallNormal.X * WallJumpSpeed.X;
		vel.Y = -WallJumpSpeed.Y;
		Character.Velocity = vel;

		EmitSignal(SignalName.WallJumped, WallNormal);
		OnWallJumped?.Invoke(WallNormal);

		InputComponent?.ConsumeBufferedInput("jump");
	}

	private void LogState(string message)
	{
		if (!DebugStateLogs || Character == null) return;
		GD.Print($"[WallClimb:{Character.Name}] {message}");
	}

	protected override void RegisterCoordinatorRules(StateCoordinator c)
	{
		c.AddRule(WallSlideStateName, new[] { "MoveComponent" }, StateCoordinator.StateAction.Disable, 120);
		c.AddRule(WallSlideStateName, new[] { "GravityComponent" }, StateCoordinator.StateAction.NoGravity, 120);
		c.AddRule(WallDashChargeStateName, new[] { "MoveComponent" }, StateCoordinator.StateAction.Disable, 130);
		c.AddRule(WallDashChargeStateName, new[] { "GravityComponent" }, StateCoordinator.StateAction.NoGravity, 130);
		c.AddRule(WallJumpLockStateName, new[] { "MoveComponent" }, StateCoordinator.StateAction.Disable, 125);
		c.AddCustomRule(WallDashFireStateName, "DashComponent", onApply: node =>
		{
			if (node is DashComponent dash) dash.StartDash(BuildWallDashDirection());
			else Character.Velocity = BuildWallDashDirection() * 800f;
		});
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
			["is_wall_sliding"] = IsWallSliding,
			["is_wall_dash_charging"] = IsWallDashCharging,
			["wall_normal"] = WallNormal,
			["wall_slide_speed"] = WallSlideSpeed,
			["wall_jump_speed"] = WallJumpSpeed,
			["wall_jump_lock_remaining"] = _wallJumpLockTimer,
			["wall_dash_charge_time"] = _wallDashChargeTimer,
		};
	}

	public override bool _Set(StringName property, Variant value)
	{
		switch ((string)property)
		{
			case "is_wall_sliding": return true;
		}
		return base._Set(property, value);
	}

	public override Variant _Get(StringName property)
	{
		return (string)property switch
		{
			"is_wall_sliding" => IsWallSliding,
			_ => base._Get(property),
		};
	}
}
