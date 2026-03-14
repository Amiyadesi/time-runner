using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class AnimationComponent : CharacterComponentBase
{
	[Signal] public delegate void AnimationStartedEventHandler(StringName animName, int priority);
	[Signal] public delegate void AnimationFinishedEventHandler(StringName animName);

	public enum Priority
	{
		None = -1,
		Idle = 0,
		Move = 10,
		Fall = 20,
		Land = 25,
		Jump = 30,
		Wall = 35,
		Dash = 40,
		Hit = 50,
		Death = 100,
	}

	[Export] public AnimationConfig Config { get; set; }
	[Export] public AnimationPlayer AnimationPlayer { get; set; }
	[Export] public AnimatedSprite2D AnimatedSprite { get; set; }

	[ExportGroup("Behavior")]
	[Export] public bool AutoConnect { get; set; } = true;
	[Export] public float TransitionTime { get; set; } = 0.05f;

	public StringName CurrentAnimation { get; private set; } = "";
	public int CurrentPriority { get; private set; } = (int)Priority.None;

	private readonly Queue<(StringName anim, int priority)> _queue = new();
	private bool _hasPlayer;
	private bool _hasSprite;

	private JumpComponent _jumpComp;
	private DashComponent _dashComp;
	private MoveComponent _moveComp;
	private GravityComponent _gravityComp;
	private WallClimbComponent _wallComp;

	protected override void CharacterComponentReady()
	{
		if (Config == null)
			Config = new AnimationConfig();

		DiscoverPlayer();
		NormalizeConfig();

		if (AutoConnect)
			AutoConnectComponents();
	}

	private void NormalizeConfig()
	{
		Config.Idle = ResolveAnimationName(Config.Idle, "idle");
		Config.Move = ResolveAnimationName(Config.Move, "run", "walk", Config.Idle);
		Config.JumpStart = ResolveAnimationName(Config.JumpStart, "jump_start", "jump", Config.JumpRise, Config.Idle);
		Config.JumpRise = ResolveAnimationName(Config.JumpRise, "jump_rise", "jump", Config.Fall, Config.Idle);
		Config.JumpApex = ResolveAnimationName(Config.JumpApex, "jump_apex", Config.Fall, Config.JumpRise, Config.Idle);
		Config.Fall = ResolveAnimationName(Config.Fall, "fall", "jump_fall", Config.JumpRise, Config.Idle);
		Config.Land = ResolveAnimationName(Config.Land, "land", "jump_land", Config.Idle);
		Config.DashBegin = ResolveAnimationName(Config.DashBegin, "dash_begin", "dash", Config.Move);
		Config.Dash = ResolveAnimationName(Config.Dash, "dash", Config.Move);
		Config.DashEnd = ResolveAnimationName(Config.DashEnd, "dash_end", Config.Move, Config.Idle);
		Config.WallSlide = ResolveAnimationName(Config.WallSlide, "wall_slide", Config.Fall, Config.Idle);
		Config.WallJump = ResolveAnimationName(Config.WallJump, "wall_jump", Config.JumpStart, Config.JumpRise, Config.Idle);
		Config.Hit = ResolveAnimationName(Config.Hit, "hit", Config.Idle);
		Config.Death = ResolveAnimationName(Config.Death, "death", Config.Idle);
	}

	private void DiscoverPlayer()
	{
		if (AnimationPlayer != null)
		{
			_hasPlayer = true;
		}
		else if (AnimatedSprite != null)
		{
			_hasSprite = true;
		}
		else if (Character != null)
		{
			var roots = new List<Node>();
			var body = Character.GetNodeOrNull<Node>("%Body");
			if (body != null) roots.Add(body);
			roots.Add(Character);

			foreach (var root in roots)
			{
				foreach (Node child in root.GetChildren())
				{
					if (child is AnimationPlayer ap && !_hasPlayer)
					{
						AnimationPlayer = ap;
						_hasPlayer = true;
					}
					else if (child is AnimatedSprite2D asp && !_hasSprite)
					{
						AnimatedSprite = asp;
						_hasSprite = true;
					}
				}
			}
		}

		if (_hasPlayer)
			AnimationPlayer.AnimationFinished += OnAnimationPlayerFinished;
		else if (_hasSprite)
			AnimatedSprite.AnimationFinished += OnAnimationSpriteFinished;
	}

	private void AutoConnectComponents()
	{
		if (Character == null) return;

		_moveComp = FindComponent<MoveComponent>();
		if (_moveComp != null)
		{
			_moveComp.OnStartedMoving += OnStartedMoving;
			_moveComp.OnStoppedMoving += OnStoppedMoving;
		}

		_jumpComp = FindComponent<JumpComponent>();
		if (_jumpComp != null)
		{
			_jumpComp.OnJumped += OnJumped;
			_jumpComp.OnLanded += OnLanded;
		}

		_gravityComp = FindComponent<GravityComponent>();
		if (_gravityComp != null)
			_gravityComp.OnStartedFalling += OnStartedFalling;

		_dashComp = FindComponent<DashComponent>();
		if (_dashComp != null)
		{
			_dashComp.OnDashStarted += OnDashStarted;
			_dashComp.OnDashEnded += OnDashEnded;
		}

		_wallComp = FindComponent<WallClimbComponent>();
		if (_wallComp != null)
		{
			_wallComp.OnWallSlideStarted += OnWallSlideStarted;
			_wallComp.OnWallSlideEnded += OnWallSlideEnded;
			_wallComp.OnWallJumped += OnWallJumped;
		}

		Play(Config.Idle, (int)Priority.Idle);
	}

	protected override void OnDisable()
	{
		CurrentPriority = (int)Priority.None;
		_queue.Clear();
	}

	protected override void OnEnable()
	{
		CurrentPriority = (int)Priority.None;
		CurrentAnimation = "";
		_queue.Clear();
		ResolveDefaultAnimation();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (!SelfDriven) return;
		PhysicsTick((float)delta);
	}

	public override void PhysicsTick(float _delta)
	{
		if (!Enabled) return;
		ReconcileAnimationState();
		UpdateAirborneTransition();
		MaintainLocomotionAnimation();
	}

	public void ForceResyncAfterRewind()
	{
		if (_hasPlayer && AnimationPlayer != null)
			AnimationPlayer.SpeedScale = 1f;

		CurrentPriority = (int)Priority.None;
		CurrentAnimation = "";
		_queue.Clear();

		if (Enabled)
			ResolveDefaultAnimation();
	}

	private void ReconcileAnimationState()
	{
		if (Character == null) return;
		if (CurrentPriority >= (int)Priority.Death) return;

		if (!HasAnim(CurrentAnimation))
		{
			CurrentPriority = (int)Priority.None;
			ResolveDefaultAnimation();
			return;
		}

		if (ShouldReleaseGroundedLock() || ShouldReleaseDashLock() || ShouldReleaseWallLock())
		{
			CurrentPriority = (int)Priority.None;
			CurrentAnimation = "";
			_queue.Clear();
			ResolveDefaultAnimation();
			return;
		}

		if (_queue.Count > 0 || IsPlaying()) return;

		if (_dashComp != null && _dashComp.IsDashing)
		{
			var dashAnim = Config.GetDashAnim(Character.Velocity);
			if (HasAnim(dashAnim))
			{
				Play(dashAnim, (int)Priority.Dash, true);
				return;
			}
		}

		if (_wallComp != null && _wallComp.IsWallSliding && HasAnim(Config.WallSlide))
		{
			Play(Config.WallSlide, (int)Priority.Wall, true);
			return;
		}

		CurrentPriority = (int)Priority.None;
		CurrentAnimation = "";
		ResolveDefaultAnimation();
	}

	private bool ShouldReleaseGroundedLock()
	{
		if (!Character.IsOnFloor()) return false;
		if (CurrentAnimation == Config.Land) return false;

		return CurrentPriority == (int)Priority.Jump
			|| CurrentPriority == (int)Priority.Fall
			|| CurrentAnimation == Config.JumpStart
			|| CurrentAnimation == Config.JumpRise
			|| CurrentAnimation == Config.JumpApex
			|| CurrentAnimation == Config.Fall
			|| CurrentAnimation == Config.WallSlide;
	}

	private bool ShouldReleaseDashLock()
	{
		if (CurrentPriority != (int)Priority.Dash) return false;
		if (_dashComp != null && _dashComp.IsDashing) return false;
		return CurrentAnimation != Config.DashEnd;
	}

	private bool ShouldReleaseWallLock()
	{
		if (CurrentPriority != (int)Priority.Wall) return false;
		if (_wallComp != null && _wallComp.IsWallSliding) return false;
		return CurrentAnimation != Config.WallJump;
	}

	private void MaintainLocomotionAnimation()
	{
		if (Character == null) return;
		if (CurrentPriority > (int)Priority.Move) return;

		StringName targetAnimation;
		int priority;

		if (!Character.IsOnFloor())
		{
			return;
		}

		if (IsGroundMoving())
		{
			targetAnimation = Config.Move;
			priority = (int)Priority.Move;
		}
		else
		{
			targetAnimation = Config.Idle;
			priority = (int)Priority.Idle;
		}

		if (!HasAnim(targetAnimation)) return;
		if (CurrentAnimation == targetAnimation && IsPlaying()) return;

		Play(targetAnimation, priority, true);
	}

	public bool Play(StringName animName, int priority = (int)Priority.Idle, bool force = false)
	{
		if (!Enabled) return false;
		if (animName == "" || animName == "<empty>") return false;

		if (!force && priority < CurrentPriority) return false;

		if (animName == CurrentAnimation && IsPlaying())
		{
			if (!force) return false;
		}

		if (!AnimationExists(animName)) return false;

		PlayInternal(animName, priority);
		return true;
	}

	public bool PlayChain(StringName[] animNames, int priority)
	{
		if (animNames == null || animNames.Length == 0) return false;

		var valid = new List<StringName>();
		foreach (var anim in animNames)
		{
			if (anim != "" && AnimationExists(anim))
				valid.Add(anim);
		}
		if (valid.Count == 0) return false;

		_queue.Clear();
		if (!Play(valid[0], priority)) return false;

		for (int i = 1; i < valid.Count; i++)
			_queue.Enqueue((valid[i], priority));

		return true;
	}

	public void ReleasePriority(int releasedPriority = -1)
	{
		if (releasedPriority < 0)
			releasedPriority = CurrentPriority;
		if (CurrentPriority <= releasedPriority)
		{
			CurrentPriority = (int)Priority.None;
			ResolveDefaultAnimation();
		}
	}

	public void Stop()
	{
		CurrentPriority = (int)Priority.None;
		CurrentAnimation = "";
		_queue.Clear();
		if (_hasPlayer) AnimationPlayer.Stop();
		else if (_hasSprite) AnimatedSprite.Stop();
	}

	private void OnStartedMoving()
	{
		// don't switch to move anim if we're in the air
		if (Character != null && !Character.IsOnFloor())
			return;
		Play(Config.Move, (int)Priority.Move);
	}
	private void OnStoppedMoving()
	{
		if (Character != null && !Character.IsOnFloor())
			return;
		if (CurrentPriority <= (int)Priority.Move)
			Play(Config.Idle, (int)Priority.Idle, true);
	}

	private void OnJumped()
	{
		if (Config.HasAnim(Config.JumpStart))
			PlayChain(new[] { Config.JumpStart, Config.JumpRise }, (int)Priority.Jump);
		else
			Play(Config.JumpRise, (int)Priority.Jump);
	}

	private void OnLanded()
	{
		if (Config.HasAnim(Config.Land))
			Play(Config.Land, (int)Priority.Land, true);
		else
			ReleasePriority((int)Priority.Jump);
	}

	private void OnStartedFalling()
	{
		if (CurrentPriority <= (int)Priority.Fall)
			Play(Config.Fall, (int)Priority.Fall);
	}

	private void OnDashStarted(Vector2 direction)
	{
		var dashAnim = Config.GetDashAnim(direction);
		if (Config.HasAnim(Config.DashBegin))
			PlayChain(new[] { Config.DashBegin, dashAnim }, (int)Priority.Dash);
		else
			Play(dashAnim, (int)Priority.Dash);
	}

	private void OnDashEnded()
	{
		if (Config.HasAnim(Config.DashEnd))
			Play(Config.DashEnd, (int)Priority.Dash);
		else
			ReleasePriority((int)Priority.Dash);
	}

	private void OnWallSlideStarted() => Play(Config.WallSlide, (int)Priority.Wall);
	private void OnWallSlideEnded() => ReleasePriority((int)Priority.Wall);

	private void OnWallJumped(Vector2 _direction)
	{
		var anim = Config.HasAnim(Config.WallJump) ? Config.WallJump : Config.JumpStart;
		Play(anim, (int)Priority.Wall, true);
	}

	private void UpdateAirborneTransition()
	{
		if (Character == null) return;

		if (CurrentPriority == (int)Priority.Jump && CurrentAnimation == Config.JumpRise)
		{
			if (Character.Velocity.Y >= 0)
			{
				if (Config.HasAnim(Config.JumpApex))
					Play(Config.JumpApex, (int)Priority.Jump, true);
				else
					Play(Config.Fall, (int)Priority.Fall, true);
			}
		}

		if (CurrentAnimation == Config.JumpApex)
		{
			if (Character.Velocity.Y > 50)
				Play(Config.Fall, (int)Priority.Fall, true);
		}
	}

	private void OnAnimationPlayerFinished(StringName animName) => HandleAnimationFinished(animName);
	private void OnAnimationSpriteFinished() => HandleAnimationFinished(CurrentAnimation);

	private void HandleAnimationFinished(StringName animName)
	{
		EmitSignal(SignalName.AnimationFinished, animName);

		if (_queue.Count > 0)
		{
			var next = _queue.Dequeue();
			PlayInternal(next.anim, next.priority);
			return;
		}

		if (animName == Config.Land)
			ReleasePriority((int)Priority.Land);
		else if (animName == Config.DashEnd)
			ReleasePriority((int)Priority.Dash);
		else if (animName == Config.Hit)
			ReleasePriority((int)Priority.Hit);
		else if (animName == Config.WallJump)
			ReleasePriority((int)Priority.Wall);
	}

	private void PlayInternal(StringName animName, int priority)
	{
		CurrentAnimation = animName;
		CurrentPriority = priority;

		if (_hasPlayer)
		{
			if (TransitionTime > 0 && AnimationPlayer.IsPlaying())
				AnimationPlayer.Play(animName, TransitionTime);
			else
				AnimationPlayer.Play(animName);
		}
		else if (_hasSprite)
		{
			AnimatedSprite.Play(animName);
		}

		EmitSignal(SignalName.AnimationStarted, animName, priority);
	}

	private bool AnimationExists(StringName animName)
	{
		if (_hasPlayer)
			return AnimationPlayer.HasAnimation(animName);
		if (_hasSprite)
			return AnimatedSprite.SpriteFrames != null && AnimatedSprite.SpriteFrames.HasAnimation(animName);
		return false;
	}

	private bool IsPlaying()
	{
		if (_hasPlayer) return AnimationPlayer.IsPlaying();
		if (_hasSprite) return AnimatedSprite.IsPlaying();
		return false;
	}

	private void ResolveDefaultAnimation()
	{
		if (Character == null) return;

		if (!Character.IsOnFloor())
		{
			if (Character.Velocity.Y < 0)
				Play(Config.JumpRise, (int)Priority.Jump);
			else
				Play(Config.Fall, (int)Priority.Fall);
			return;
		}

		if (IsGroundMoving())
			Play(Config.Move, (int)Priority.Move);
		else
			Play(Config.Idle, (int)Priority.Idle);
	}

	private bool IsGroundMoving()
	{
		if (Character == null || !Character.IsOnFloor()) return false;
		return Mathf.Abs(Character.Velocity.X) > 1f;
	}

	private StringName ResolveAnimationName(params StringName[] candidates)
	{
		foreach (var candidate in candidates)
		{
			if (HasAnim(candidate) && AnimationExists(candidate))
				return candidate;
		}

		return "";
	}

	private static bool HasAnim(StringName animName)
	{
		return animName != null && (string)animName != "" && (string)animName != "<empty>";
	}

	public void PlayHit() => Play(Config.Hit, (int)Priority.Hit, true);
	public void PlayDeath() => Play(Config.Death, (int)Priority.Death, true);
	public bool PlayCustom(StringName animName, int priority = (int)Priority.Hit) => Play(animName, priority, true);

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
			["current_animation"] = CurrentAnimation,
			["current_priority"] = CurrentPriority,
			["is_playing"] = IsPlaying(),
			["queue_size"] = _queue.Count,
			["has_animation_player"] = _hasPlayer,
			["has_animated_sprite"] = _hasSprite,
			["auto_connect"] = AutoConnect,
			["connected_components"] = GetConnectedComponentNames(),
		};
	}

	private Godot.Collections.Array<string> GetConnectedComponentNames()
	{
		var names = new Godot.Collections.Array<string>();
		if (_moveComp != null) names.Add("MoveComponent");
		if (_jumpComp != null) names.Add("JumpComponent");
		if (_gravityComp != null) names.Add("GravityComponent");
		if (_dashComp != null) names.Add("DashComponent");
		if (_wallComp != null) names.Add("WallClimbComponent");
		return names;
	}
}
