using Godot;
using System;

namespace Components;

/// <summary>
/// 跳跃组件 —— 基于"上升距离 + 上升时间 + 下降时间"的物理参数化设计。
///
/// 物理推导（默认线性曲线时完全吻合运动学公式）：
///   InitialJumpVelocity = 2 * MaxRiseHeight / RiseTime
///   RiseGravity          = 2 * MaxRiseHeight / RiseTime²
///   FallGravity          = 2 * MaxRiseHeight / FallTime²
///
/// 曲线说明：
///   RiseCurve —— X=0 为起跳时刻，X=1 为到达顶点；Y 为当前时刻的速度倍率 [0..1]
///                留空默认线性(1→0)，等价于匀减速(常重力)完美抛物线
///   FallCurve —— X=0 为开始下落，X=1 为预计落地；Y 为重力加速度倍率 [0..1]
///                留空默认线性(0→1)，等价于匀加速下落
/// </summary>
[GlobalClass]
public partial class JumpComponent : CharacterComponentBase
{
	[Signal] public delegate void JumpedEventHandler();
	[Signal] public delegate void LandedEventHandler();

	public event Action OnJumped;
	public event Action OnLanded;

	// ─── 主要跳跃参数 ─────────────────────────────────────────────
	[ExportGroup("Jump Shape")]
	/// <summary>最大上升高度（像素，正值）</summary>
	[Export] public float MaxRiseHeight { get; set; } = 200f;
	/// <summary>最小上升高度（轻点跳跃），不应超过 MaxRiseHeight</summary>
	[Export] public float MinRiseHeight { get; set; } = 80f;
	/// <summary>从起跳到达最高点的时间（秒）</summary>
	[Export] public float RiseTime { get; set; } = 0.38f;
	/// <summary>从最高点下落到起跳平面所需时间（秒）</summary>
	[Export] public float FallTime { get; set; } = 0.28f;

	[ExportGroup("Jump Feel Curves")]
	/// <summary>
	/// 上升速度倍率曲线：X[0..1]=归一化上升时间，Y[0..1]=速度倍率
	/// 留空则等价于线性曲线（匀减速完美抛物线）
	/// </summary>
	[Export] public Curve RiseCurve { get; set; }
	/// <summary>
	/// 下降重力倍率曲线：X[0..1]=归一化下落时间，Y[0..1]=重力倍率
	/// 留空则等价于线性曲线（匀加速下落）
	/// </summary>
	[Export] public Curve FallCurve { get; set; }

	[ExportGroup("Jump Settings")]
	[Export] public int MaxJumpCount { get; set; } = 1;

	[ExportGroup("Assist")]
	[Export] public float CoyoteTime { get; set; } = 0.2f;
	[Export] public float PreJumpTime { get; set; } = 0.15f;

	[ExportGroup("Dependencies")]
	[Export] public InputComponent InputComponent { get; set; }

	// ─── 运行时状态 ────────────────────────────────────────────────
	public bool IsJumping { get; private set; }
	public JumpPhase CurrentPhase { get; private set; } = JumpPhase.Grounded;
	public int CurrentJumpCount { get; private set; }
	/// <summary>当前跳跃实际使用的目标上升高度</summary>
	public float ActiveRiseHeight { get; private set; }

	// 由参数推导出的物理量（只读，供调试/外部组件参考）
	public float ComputedInitialVelocity => 2f * MaxRiseHeight / Mathf.Max(RiseTime, 0.001f);
	public float ComputedRiseGravity     => 2f * MaxRiseHeight / Mathf.Max(RiseTime * RiseTime, 0.001f);
	public float ComputedFallGravity     => 2f * MaxRiseHeight / Mathf.Max(FallTime * FallTime, 0.001f);

	/// <summary>跳跃高度运行时倍率（由 BuffComponent 等外部系统写入，默认1）</summary>
	public float JumpHeightMultiplier { get; set; } = 1f;

	public enum JumpPhase { Grounded, Rising, Falling }

	private float _riseTimer;
	private float _fallTimer;
	private float _coyoteTimer;
	private float _preJumpTimer;
	private bool  _wasOnFloor = true;
	private bool  _minHeightReached;
	/// <summary>玩家在未到最小高度时就松开了跳跃键，到达最小高度后立即切降落</summary>
	private bool  _jumpReleasedEarly;
	private GravityComponent   _gravityComponent;
	private WallClimbComponent _wallClimbComponent;

	// ─── 初始化 ────────────────────────────────────────────────────
	protected override void CharacterComponentReady()
	{
		InputComponent      ??= FindComponent<InputComponent>();
		_gravityComponent     = FindComponent<GravityComponent>();
		_wallClimbComponent   = FindComponent<WallClimbComponent>();

		if (InputComponent != null)
		{
			InputComponent.OnJumpPressed  += OnJumpPressedHandler;
			InputComponent.OnJumpReleased += OnJumpReleasedHandler;
		}
	}

	protected override void OnDisable()
	{
		IsJumping     = false;
		CurrentPhase  = JumpPhase.Grounded;
		_riseTimer    = 0f;
		_fallTimer    = 0f;
		_coyoteTimer  = 0f;
		_preJumpTimer = 0f;
		RestoreGravity();
	}

	protected override void OnEnable()
	{
		if (Character != null && Character.IsOnFloor())
		{
			_wasOnFloor  = true;
			_coyoteTimer = CoyoteTime;
		}
		else
		{
			_wasOnFloor  = false;
			_coyoteTimer = 0f;
		}
	}

	// ─── 物理帧更新 ────────────────────────────────────────────────
	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float delta)
	{
		if (!Enabled || Character == null) return;

		bool onFloor = Character.IsOnFloor();

		// 接地缓冲 & 跳跃计数
		if (onFloor)
		{
			_coyoteTimer     = CoyoteTime;
			CurrentJumpCount = 0;
		}
		else
		{
			_coyoteTimer = Mathf.Max(0f, _coyoteTimer - delta);
			if (_coyoteTimer <= 0f && CurrentJumpCount == 0)
				CurrentJumpCount = 1;
		}

		// 落地检测
		if (!_wasOnFloor && onFloor)
			HandleLanded();
		_wasOnFloor = onFloor;

		// 预输入缓冲
		if (_preJumpTimer > 0f)
		{
			_preJumpTimer -= delta;
			if (onFloor)
			{
				ExecuteJump();
				return;
			}
		}

		// ── 上升阶段：通过曲线直接驱动垂直速度 ──────────────────
		if (CurrentPhase == JumpPhase.Rising)
		{
			_riseTimer += delta;
			float t       = Mathf.Clamp(_riseTimer / Mathf.Max(RiseTime, 0.001f), 0f, 1f);
			float curveVal = SampleRiseCurve(1f - t);   // t=0→curve(1.0), t=end→curve(0.0)
			float v0      = 2f * ActiveRiseHeight / Mathf.Max(RiseTime, 0.001f);
			var   vel     = Character.Velocity;
			vel.Y = -v0 * curveVal;
			Character.Velocity = vel;

			// 已经过最小高度对应的时间节点，允许提前松手切换到下降
			float minRatio = Mathf.Clamp(GetEffectiveMinRiseHeight() / Mathf.Max(MaxRiseHeight, 0.001f), 0f, 1f);
			if (t >= minRatio)
			{
				_minHeightReached = true;
				// 若玩家在到达最小高度前就松开了跳跃键，现在立即切换到下降阶段（小跳）
				if (_jumpReleasedEarly)
				{
					TransitionToFall();
					return;
				}
			}

			// 时间耗尽 → 自动进入下降
			if (t >= 1f)
				TransitionToFall();
		}
		// ── 下降阶段：通过曲线驱动重力加速度 ────────────────────
		else if (CurrentPhase == JumpPhase.Falling && !onFloor)
		{
			_fallTimer += delta;
			float t       = Mathf.Clamp(_fallTimer / Mathf.Max(FallTime, 0.001f), 0f, 1f);
			float gravMul = SampleFallCurve(t);
			float fallG   = ComputedFallGravity * gravMul;

			var vel = Character.Velocity;
			vel.Y += fallG * delta;

			// 复用 GravityComponent 的最大下落速度限制
			if (_gravityComponent != null)
				vel.Y = Mathf.Min(vel.Y, _gravityComponent.MaxFallSpeed);

			Character.Velocity = vel;
		}
	}

	// ─── 曲线采样（null 时退回线性默认） ──────────────────────────
	private float SampleRiseCurve(float x)
	{
		if (RiseCurve == null)
			return Mathf.Clamp(x, 0f, 1f);
		return Mathf.Clamp(RiseCurve.Sample(Mathf.Clamp(x, 0f, 1f)), 0f, 1f);
	}

	private float SampleFallCurve(float x)
	{
		if (FallCurve == null)
			return Mathf.Clamp(x, 0f, 1f);
		return Mathf.Clamp(FallCurve.Sample(Mathf.Clamp(x, 0f, 1f)), 0f, 1f);
	}

	private float GetEffectiveMinRiseHeight()
	{
		float maxHeight = Mathf.Max(MaxRiseHeight, 1f);
		return Mathf.Clamp(MinRiseHeight, 1f, maxHeight - 1f);
	}

	// ─── 跳跃控制 ─────────────────────────────────────────────────
	private void OnJumpPressedHandler()
	{
		if (!Enabled) return;

		// 贴墙离地时，跳跃输入由 WallClimbComponent 优先处理，防止与普通跳跃叠加
		if (Character != null && Character.IsOnWall() && !Character.IsOnFloor()) return;
		if (_wallClimbComponent != null && _wallClimbComponent.IsWallSliding) return;

		if (CurrentJumpCount < MaxJumpCount)
			ExecuteJump();
		else
			_preJumpTimer = PreJumpTime;
	}

	private void OnJumpReleasedHandler()
	{
		if (!Enabled || Character == null) return;
		if (CurrentPhase != JumpPhase.Rising) return;

		// 墙上状态由 WallClimbComponent 处理，避免切落逻辑污染墙跳弧线
		if (Character.IsOnWall() && !Character.IsOnFloor()) return;

		if (_minHeightReached)
			// 已到达最小高度 → 立即切到下降（小跳）
			TransitionToFall();
		else
			// 未到最小高度 → 标记等待，PhysicsTick 到达最小高度后立即切换
			_jumpReleasedEarly = true;
	}

	private void ExecuteJump()
	{
		IsJumping          = true;
		CurrentPhase       = JumpPhase.Rising;
		_riseTimer         = 0f;
		_fallTimer         = 0f;
		_coyoteTimer       = 0f;
		_preJumpTimer      = 0f;
		_minHeightReached  = false;
		_jumpReleasedEarly = false;
		ActiveRiseHeight   = MaxRiseHeight * Mathf.Max(JumpHeightMultiplier, 0.01f);
		CurrentJumpCount++;

		// 接管垂直物理，关闭外部重力
		_gravityComponent?.SetMode(GravityComponent.GravityMode.None);

		var vel = Character.Velocity;
		vel.Y = -ComputedInitialVelocity;
		Character.Velocity = vel;

		EmitSignal(SignalName.Jumped);
		OnJumped?.Invoke();
		InputComponent?.ConsumeBufferedInput("jump");
	}

	private void TransitionToFall()
	{
		CurrentPhase = JumpPhase.Falling;
		_fallTimer   = 0f;

		var vel = Character.Velocity;
		vel.Y = 0f;
		Character.Velocity = vel;
	}

	private void HandleLanded()
	{
		if (IsJumping)
			IsJumping = false;
		CurrentPhase = JumpPhase.Grounded;
		_riseTimer   = 0f;
		_fallTimer   = 0f;
		RestoreGravity();
		EmitSignal(SignalName.Landed);
		OnLanded?.Invoke();
	}

	private void RestoreGravity()
	{
		_gravityComponent?.SetMode(GravityComponent.GravityMode.Normal);
	}

	// ─── 调试数据 ──────────────────────────────────────────────────
	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"]                   = Enabled,
			["phase"]                     = CurrentPhase.ToString(),
			["is_jumping"]                = IsJumping,
			["rise_timer"]                = _riseTimer,
			["fall_timer"]                = _fallTimer,
			["coyote_timer"]              = _coyoteTimer,
			["active_rise_height"]        = ActiveRiseHeight,
			["max_rise_height"]           = MaxRiseHeight,
			["min_rise_height"]           = MinRiseHeight,
			["rise_time"]                 = RiseTime,
			["fall_time"]                 = FallTime,
			["jump_height_multiplier"]    = JumpHeightMultiplier,
			["computed_initial_velocity"] = ComputedInitialVelocity,
			["computed_rise_gravity"]     = ComputedRiseGravity,
			["computed_fall_gravity"]     = ComputedFallGravity,
			["is_on_floor"]               = Character?.IsOnFloor() ?? false,
		};
	}
}
