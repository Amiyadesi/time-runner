using Godot;
using System;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class RecordComponent : ComponentBase
{
	[Signal] public delegate void RecordingStartedEventHandler();
	[Signal] public delegate void RecordingStoppedEventHandler();

	public event Action OnRecordingStarted;
	public event Action OnRecordingStopped;

	public enum RecordMode { Input, Path, Both }

	[Export] public CharacterBody2D Target { get; set; }
	[Export] public RecordMode Mode { get; set; } = RecordMode.Both;
	[Export] public bool AutoStart { get; set; }
	[Export] public float MaxBufferSeconds { get; set; } = 30f;

	private readonly Queue<ReplayFrame> _buffer = new();
	public bool IsRecording { get; private set; }
	private float _localTime;
	private bool _pausedByGlobalRewind;

	private bool _prevJumpHeld;
	private bool _prevDashHeld;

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

	public override void _Ready()
	{
		base._Ready();
		if (AutoStart && Target != null)
			StartRecording();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_pausedByGlobalRewind) return;
		if (!Enabled || !IsRecording || Target == null) return;

		// Guard against Target being freed/disposed during runtime
		if (!IsInstanceValid(Target) || !Target.IsInsideTree())
		{
			// Stop recording safely if target no longer valid
			StopRecording();
			return;
		}

		float dt = (float)delta;
		_localTime += dt;

		var frame = CaptureFrame();
		_buffer.Enqueue(frame);

		int maxFrames = (int)(MaxBufferSeconds * Engine.PhysicsTicksPerSecond);
		while (_buffer.Count > maxFrames)
			_buffer.Dequeue();
	}

	public void StartRecording()
	{
		if (IsRecording) return;
		IsRecording = true;
		_localTime = 0f;
		EmitSignal(SignalName.RecordingStarted);
		OnRecordingStarted?.Invoke();
	}

	public void StopRecording()
	{
		if (!IsRecording) return;
		IsRecording = false;
		EmitSignal(SignalName.RecordingStopped);
		OnRecordingStopped?.Invoke();
	}

	public void ClearBuffer()
	{
		_buffer.Clear();
		_localTime = 0f;
		_prevJumpHeld = false;
		_prevDashHeld = false;
	}

	private void OnGlobalRewindStarted()
	{
		if (_pausedByGlobalRewind) return;
		_pausedByGlobalRewind = true;
	}

	private void OnGlobalRewindEnded()
	{
		if (!_pausedByGlobalRewind) return;
		_pausedByGlobalRewind = false;

		float rewoundSeconds = Mathf.Max(0f, TimeRewindComponent.LastRewoundSeconds);
		if (rewoundSeconds <= 0f) return;

		_localTime = Mathf.Max(0f, _localTime - rewoundSeconds);
		TrimTailByTime(_localTime);
	}

	private void TrimTailByTime(float keepUntilTime)
	{
		if (_buffer.Count == 0) return;
		var kept = new Queue<ReplayFrame>(_buffer.Count);
		foreach (var frame in _buffer)
		{
			if (frame.Time <= keepUntilTime)
				kept.Enqueue(frame);
		}

		_buffer.Clear();
		foreach (var frame in kept)
			_buffer.Enqueue(frame);
	}

	public ReplayFrame? ConsumeFrame()
	{
		if (_buffer.Count == 0) return null;
		return _buffer.Dequeue();
	}

	public ReplayFrame? PeekFrame()
	{
		if (_buffer.Count == 0) return null;
		return _buffer.Peek();
	}

	public float GetBufferDuration()
	{
		if (_buffer.Count == 0) return 0f;
		var first = _buffer.Peek();
		var last = first;
		foreach (var f in _buffer) last = f;
		return last.Time - first.Time;
	}

	public int GetBufferSize() => _buffer.Count;

	public ReplayFrame[] GetBufferSnapshot()
	{
		if (_buffer.Count == 0) return System.Array.Empty<ReplayFrame>();
		return _buffer.ToArray();
	}

	private ReplayFrame CaptureFrame()
	{
		var frame = new ReplayFrame
		{
			Time = _localTime,
			Position = Target.GlobalPosition,
			Velocity = Target.Velocity,
			Heading = 1,
			InputDirection = Vector2.Zero,
			AnimationName = "",
			Actions = ReplayFrame.FrameActions.None,
			Extra = new Dictionary<string, Variant>()
		};

		var headingVar = Target.Get("heading");
		if (headingVar.VariantType == Variant.Type.Vector2)
			frame.Heading = headingVar.AsVector2().X >= 0 ? 1 : -1;

		if (Mode != RecordMode.Path)
			CaptureInput(ref frame);

		CaptureStates(ref frame);
		CaptureAnimation(ref frame);

		return frame;
	}

	private void CaptureInput(ref ReplayFrame frame)
	{
		var inputComp = FindChildOfType(Target, "InputComponent");
		if (inputComp != null)
		{
			var dirVar = inputComp.Get("direction");
			frame.InputDirection = dirVar.VariantType == Variant.Type.Vector2 ? dirVar.AsVector2() : Vector2.Zero;

			bool curJump = inputComp.Get("is_jump_held").AsBool();
			bool curDash = inputComp.Get("is_dash_held").AsBool();

			frame.Actions = ReplayFrame.FrameActions.None;
			if (curJump && !_prevJumpHeld) frame.Actions |= ReplayFrame.FrameActions.Jump;
			if (curDash && !_prevDashHeld) frame.Actions |= ReplayFrame.FrameActions.Dash;

			_prevJumpHeld = curJump;
			_prevDashHeld = curDash;
		}
		else
		{
			var dir = Vector2.Zero;
			dir.X = Input.GetActionStrength("right") - Input.GetActionStrength("left");
			dir.Y = Input.GetActionStrength("down") - Input.GetActionStrength("up");
			frame.InputDirection = dir;

			if (Input.IsActionJustPressed("jump")) frame.Actions |= ReplayFrame.FrameActions.Jump;
			if (Input.IsActionJustPressed("dash")) frame.Actions |= ReplayFrame.FrameActions.Dash;
		}
	}

	private void CaptureStates(ref ReplayFrame frame)
	{
		var dashComp = FindChildOfType(Target, "DashComponent");
		if (dashComp != null && dashComp.Get("is_dashing").AsBool())
		{
			frame.Actions |= ReplayFrame.FrameActions.Dash;
			var dirVar = dashComp.Get("_dash_direction");
			if (dirVar.VariantType == Variant.Type.Vector2)
				frame.Extra["dash_direction"] = dirVar.AsVector2();
		}

		var jumpComp = FindChildOfType(Target, "JumpComponent");
		if (jumpComp != null && jumpComp.Get("is_jumping").AsBool())
		{
			frame.Actions |= ReplayFrame.FrameActions.Jump;
		}
	}

	private void CaptureAnimation(ref ReplayFrame frame)
	{
		var animPlayer = FindAnimationPlayer(Target);
		if (animPlayer != null)
			frame.AnimationName = animPlayer.CurrentAnimation;
	}

	private static Node FindChildOfType(Node node, string typeName)
	{
		foreach (Node child in node.GetChildren())
		{
			if (child.GetType().Name == typeName || child.GetClass() == typeName)
				return child;
			var found = FindChildOfType(child, typeName);
			if (found != null) return found;
		}
		return null;
	}

	private static AnimationPlayer FindAnimationPlayer(Node node)
	{
		foreach (var path in new[] { "AnimationPlayer", "Body/AnimationPlayer" })
		{
			var ap = node.GetNodeOrNull<AnimationPlayer>(path);
			if (ap != null) return ap;
		}
		foreach (Node child in node.GetChildren())
		{
			if (child is AnimationPlayer ap) return ap;
			foreach (Node grandchild in child.GetChildren())
			{
				if (grandchild is AnimationPlayer gap) return gap;
			}
		}
		return null;
	}

	protected override void OnDisable()
	{
		if (IsRecording)
			StopRecording();
	}

	public override Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["enabled"] = Enabled,
			["is_recording"] = IsRecording,
			["record_mode"] = Mode.ToString(),
			["buffer_size"] = _buffer.Count,
			["buffer_duration"] = GetBufferDuration(),
			["local_time"] = _localTime,
			["has_target"] = Target != null,
		};
	}
}
