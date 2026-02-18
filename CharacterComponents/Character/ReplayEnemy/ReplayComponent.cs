using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class ReplayComponent : ComponentBase
{
	[Signal] public delegate void ReplayStartedEventHandler();
	[Signal] public delegate void ReplayFrameConsumedEventHandler(Variant frameData);
	[Signal] public delegate void ReplayEndedEventHandler();

	[Signal] public delegate void ActionDashStartedEventHandler(Vector2 direction);
	[Signal] public delegate void ActionDashEndedEventHandler();
	[Signal] public delegate void ActionJumpStartedEventHandler();
	[Signal] public delegate void ActionJumpEndedEventHandler();
	[Signal] public delegate void AboutToAppearEventHandler();

	public event Action OnReplayStarted;
	public event Action OnReplayEnded;
	public event Action OnAboutToAppear;
	public event Action<Vector2> OnActionDashStarted;
	public event Action OnActionDashEnded;

	public enum ReplayMode
	{
		Input,
		Path,
	}

	[Export] public RecordComponent RecordComponent { get; set; }
	[Export] public float DelaySeconds { get; set; } = 2f;
	[Export] public ReplayMode Mode { get; set; } = ReplayMode.Input;
	[Export] public bool AutoStart { get; set; } = true;

	[ExportGroup("路径模式参数")]
	[Export] public float PathCorrectionStrength { get; set; } = 0.15f;
	[Export] public float PathSnapThreshold { get; set; } = 600f;

	[ExportGroup("外观")]
	[Export] public float AppearFadeTime { get; set; } = 0.15f;

	[ExportGroup("依赖")]
	[Export] public CharacterBody2D Character { get; set; }
	[Export] public InputComponent InputComponent { get; set; }
	[Export] public AnimationPlayer AnimPlayer { get; set; }

	private GravityComponent _gravityComp;

	public bool IsReplaying { get; private set; }
	private bool _hasAppeared;
	private float _localTime;
	private bool _prevReplayDashing;
	private bool _prevReplayJumping;
	private bool _pausedByGlobalRewind;
	private readonly System.Collections.Generic.Queue<ReplayFrame> _fallbackFrames = new();
	private bool _usingFallbackFrames;

	public override void _EnterTree()
	{
		base._EnterTree();
		GameEvents.TimeRewindStarted += OnGlobalRewindStarted;
		GameEvents.TimeRewindEnded += OnGlobalRewindEnded;
	}

	public override void _ExitTree()
	{
		GameEvents.TimeRewindStarted -= OnGlobalRewindStarted;
		GameEvents.TimeRewindEnded -= OnGlobalRewindEnded;
		base._ExitTree();
	}

	protected override void ComponentReady()
	{
		ProcessPhysicsPriority = -1;

		if (Character == null)
		{
			if (Owner is CharacterBody2D ownerCharacter) Character = ownerCharacter;
			else if (GetParent() is CharacterBody2D parentCharacter) Character = parentCharacter;
		}

		if (Character != null)
		{
			InputComponent ??= FindComponentByType<InputComponent>(Character);
			_gravityComp = FindComponentByType<GravityComponent>(Character);
			AnimPlayer ??= FindAnimationPlayer(Character);
			Character.Visible = false;
		}

		if (AutoStart)
		{
			IsReplaying = false;
			_localTime = 0f;
		}
	}

	protected override void OnDisable()
	{
		IsReplaying = false;
		ForceEndReplayActions();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_pausedByGlobalRewind) return;
		if (!Enabled || RecordComponent == null) return;

		_localTime += (float)delta;
		var frame = TryConsumeFrame();
		if (frame == null) return;

		if (!IsReplaying)
		{
			IsReplaying = true;
			GD.Print("Replay");
			EmitSignal(SignalName.ReplayStarted);
			OnReplayStarted?.Invoke();
		}

		if (!_hasAppeared)
			Appear();

		if (Mode == ReplayMode.Input)
			ReplayInput(frame.Value, (float)delta);
		else
			ReplayPath(frame.Value, (float)delta);

		EmitActionSignals(frame.Value);
		SyncAnimation(frame.Value);

		if (Character != null)
		{
			var heading = frame.Value.Heading >= 0 ? Vector2.Right : Vector2.Left;
			if (Character.HasMethod("set_heading"))
				Character.Call("set_heading", heading);
			else if (Character.Get("heading").VariantType != Variant.Type.Nil)
				Character.Set("heading", heading);
		}

		EmitSignal(SignalName.ReplayFrameConsumed, frame.Value.ToGodotDict());

		if (RecordComponent.GetBufferSize() == 0)
		{
			IsReplaying = false;
			EmitSignal(SignalName.ReplayEnded);
			OnReplayEnded?.Invoke();
		}
	}

	private void OnGlobalRewindStarted()
	{
		if (_pausedByGlobalRewind) return;
		BackupFallbackFrames();
		_pausedByGlobalRewind = true;
		IsReplaying = false;
		ForceEndReplayActions();
		if (_gravityComp != null)
			_gravityComp.Enabled = true;
	}

	private void OnGlobalRewindEnded()
	{
		if (!_pausedByGlobalRewind) return;
		_pausedByGlobalRewind = false;
		float rewoundSeconds = Mathf.Max(0f, TimeRewindComponent.LastRewoundSeconds);
		if (rewoundSeconds > 0f)
			_localTime = Mathf.Max(0f, _localTime - rewoundSeconds);

		if (RecordComponent != null && RecordComponent.GetBufferSize() == 0 && _fallbackFrames.Count > 0)
			_usingFallbackFrames = true;

		_prevReplayDashing = false;
		_prevReplayJumping = false;
	}

	private void BackupFallbackFrames()
	{
		if (RecordComponent == null) return;
		_fallbackFrames.Clear();
		var snapshot = RecordComponent.GetBufferSnapshot();
		for (int i = 0; i < snapshot.Length; i++)
			_fallbackFrames.Enqueue(snapshot[i]);
		_usingFallbackFrames = false;
	}

	private void ForceEndReplayActions()
	{
		if (_prevReplayDashing)
		{
			EmitSignal(SignalName.ActionDashEnded);
			OnActionDashEnded?.Invoke();
		}
		if (_prevReplayJumping)
			EmitSignal(SignalName.ActionJumpEnded);
		_prevReplayDashing = false;
		_prevReplayJumping = false;
	}

	private ReplayFrame? TryConsumeFrame()
	{
		if (RecordComponent != null && RecordComponent.GetBufferSize() > 0)
		{
			_usingFallbackFrames = false;
			var peek = RecordComponent.PeekFrame();
			if (peek == null) return null;

			float elapsed = _localTime - peek.Value.Time;
			if (elapsed < DelaySeconds) return null;

			return RecordComponent.ConsumeFrame();
		}

		if (_usingFallbackFrames && _fallbackFrames.Count > 0)
			return _fallbackFrames.Dequeue();

		if (_fallbackFrames.Count > 0)
		{
			_usingFallbackFrames = true;
			return _fallbackFrames.Dequeue();
		}

		return null;
	}

	private void ReplayInput(ReplayFrame frame, float delta)
	{
		if (InputComponent == null) return;

		InputComponent.SimulateMove(frame.InputDirection);

		bool jumpNow = frame.HasAction(ReplayFrame.FrameActions.Jump);
		bool dashNow = frame.HasAction(ReplayFrame.FrameActions.Dash);

		if (jumpNow != _prevReplayJumping)
			InputComponent.SimulateJump(jumpNow);
		if (dashNow != _prevReplayDashing)
			InputComponent.SimulateDash(dashNow);

		_prevReplayJumping = jumpNow;
		_prevReplayDashing = dashNow;
	}

	private void EmitActionSignals(ReplayFrame frame)
	{
		bool curDashing = frame.HasAction(ReplayFrame.FrameActions.Dash);
		bool curJumping = frame.HasAction(ReplayFrame.FrameActions.Jump);

		if (curDashing && !_prevReplayDashing)
		{
			Vector2 dashDir = frame.Heading >= 0 ? Vector2.Right : Vector2.Left;
			if (frame.Extra != null && frame.Extra.TryGetValue("dash_direction", out var dirVar) && dirVar.VariantType == Variant.Type.Vector2)
				dashDir = dirVar.AsVector2();
			EmitSignal(SignalName.ActionDashStarted, dashDir);
			OnActionDashStarted?.Invoke(dashDir);
		}
		else if (!curDashing && _prevReplayDashing)
		{
			EmitSignal(SignalName.ActionDashEnded);
			OnActionDashEnded?.Invoke();
		}

		if (curJumping && !_prevReplayJumping)
			EmitSignal(SignalName.ActionJumpStarted);
		else if (!curJumping && _prevReplayJumping)
			EmitSignal(SignalName.ActionJumpEnded);

		_prevReplayDashing = curDashing;
		_prevReplayJumping = curJumping;
	}

	private void ReplayPath(ReplayFrame frame, float delta)
	{
		if (Character == null) return;

		var diff = frame.Position - Character.GlobalPosition;
		if (diff.Length() > PathSnapThreshold)
		{
			Character.GlobalPosition = frame.Position;
			Character.Velocity = frame.Velocity;
			return;
		}

		float smoothT = Mathf.Clamp(PathCorrectionStrength, 0.01f, 1f);
		var nextPos = Character.GlobalPosition.Lerp(frame.Position, smoothT);
		Character.Velocity = (nextPos - Character.GlobalPosition) / Mathf.Max(delta, 0.0001f);
		Character.GlobalPosition = nextPos;

		if (_gravityComp != null)
			_gravityComp.Enabled = false;
	}

	private void SyncAnimation(ReplayFrame frame)
	{
		if (AnimPlayer == null || string.IsNullOrEmpty(frame.AnimationName)) return;
		if (AnimPlayer.CurrentAnimation != frame.AnimationName)
			AnimPlayer.Play(frame.AnimationName);
	}

	private void Appear()
	{
		_hasAppeared = true;
		if (Character == null) return;

		EmitSignal(SignalName.AboutToAppear);
		OnAboutToAppear?.Invoke();
		Character.Visible = true;

		CanvasItem sprite = Character.GetNodeOrNull<CanvasItem>("Body/Sprite2D") ?? Character.GetNodeOrNull<CanvasItem>("%Body");
		if (sprite == null) return;

		var oldModulate = sprite.Modulate;
		sprite.Modulate = new Color(oldModulate.R, oldModulate.G, oldModulate.B, 0f);
		var tween = Character.CreateTween();
		tween.TweenProperty(sprite, "modulate:a", oldModulate.A, AppearFadeTime);
	}

	private static T FindComponentByType<T>(Node node) where T : Node
	{
		foreach (Node child in node.GetChildren())
		{
			if (child is T typed) return typed;
			var found = FindComponentByType<T>(child);
			if (found != null) return found;
		}
		return null;
	}

	private static AnimationPlayer FindAnimationPlayer(Node node)
	{
		if (node is AnimationPlayer selfAnim) return selfAnim;
		foreach (Node child in node.GetChildren())
		{
			var found = FindAnimationPlayer(child);
			if (found != null) return found;
		}
		return null;
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
			["is_replaying"] = IsReplaying,
			["replay_mode"] = Mode.ToString(),
			["delay_seconds"] = DelaySeconds,
			["local_time"] = _localTime,
			["has_appeared"] = _hasAppeared,
			["has_record_source"] = RecordComponent != null,
			["has_input_component"] = InputComponent != null,
			["has_gravity_component"] = _gravityComp != null,
			["buffer_available"] = RecordComponent?.GetBufferSize() ?? 0,
		};
	}
}
