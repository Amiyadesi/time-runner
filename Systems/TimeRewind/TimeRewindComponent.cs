using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class TimeRewindComponent : Node
{
	public static bool GlobalIsRewinding { get; private set; }
	public static float LastRewoundSeconds { get; private set; }

	[Signal] public delegate void RewindStartedEventHandler();
	[Signal] public delegate void RewindEndedEventHandler();
	[Signal] public delegate void RewindEnergyChangedEventHandler(float ratio);

	[Export] public float MaxRewindSeconds { get; set; } = 5f;
	[Export] public int RecordFps { get; set; } = 30;
	[Export] public float RewindSpeed { get; set; } = 1.5f;
	[Export] public StringName RewindAction { get; set; } = "rewind";
	[Export] public bool HandleInput { get; set; } = true;
	[Export] public bool UseEnergy { get; set; } = true;
	[Export] public float EnergyRegenRate { get; set; } = 0.2f;
	[Export] public bool DisableControlWhileRewinding { get; set; } = true;

	private class Snapshot
	{
		public Vector2 Position;
		public Vector2 Velocity;
		public int Heading = 1;
		public StringName Animation = "";
		public bool DashActive;
	}

	private Snapshot[] _buffer = System.Array.Empty<Snapshot>();
	private int _bufferSize;
	private int _writeIndex;
	private int _count;
	private float _recordInterval;
	private float _recordTimer;
	private float _rewindIndex;
	private bool _rewindRulesInitialized;

	public bool IsRewinding { get; private set; }
	public float Energy { get; private set; } = 1f;
	private CharacterBody2D _character;
	private Node _canyingComponent;
	private DashComponent _dashComponent;

	private StringName RewindLockStateName => $"rewind_lock_{_character?.GetInstanceId() ?? 0}";

	public override void _Ready()
	{
		if (Owner is CharacterBody2D ownerCharacter) _character = ownerCharacter;
		else if (GetParent() is CharacterBody2D parentCharacter) _character = parentCharacter;

		if (_character == null)
		{
			GD.PushWarning("[TimeRewindComponent] 未找到 CharacterBody2D");
			return;
		}

		_bufferSize = Mathf.Max(1, Mathf.RoundToInt(MaxRewindSeconds * RecordFps));
		_buffer = new Snapshot[_bufferSize];
		for (int i = 0; i < _bufferSize; i++) _buffer[i] = new Snapshot();
		_recordInterval = 1f / Mathf.Max(1, RecordFps);
		CacheRewindDependencies();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_character == null) return;
		float dt = (float)delta;

		if (IsRewinding)
			ProcessRewind(dt);
		else
		{
			ProcessRecord(dt);
			if (UseEnergy && Energy < 1f)
			{
				Energy = Mathf.Min(Energy + EnergyRegenRate * dt, 1f);
				EmitSignal(SignalName.RewindEnergyChanged, Energy);
			}
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!HandleInput) return;
		if (RewindAction == "" || !InputMap.HasAction(RewindAction)) return;
		if (@event.IsActionPressed(RewindAction)) StartRewind();
		else if (@event.IsActionReleased(RewindAction)) StopRewind();
	}

	private void ProcessRecord(float delta)
	{
		_recordTimer += delta;
		if (_recordTimer < _recordInterval) return;
		_recordTimer -= _recordInterval;

		var snap = _buffer[_writeIndex];
		snap.Position = _character.GlobalPosition;
		snap.Velocity = _character.Velocity;
		var headingVar = _character.Get("heading");
		snap.Heading = headingVar.VariantType != Variant.Type.Nil && headingVar.AsInt32() < 0 ? -1 : 1;
		snap.Animation = "";
		snap.DashActive = _dashComponent != null && _dashComponent.IsDashing;

		var animPlayer = _character.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
		if (animPlayer != null && animPlayer.IsPlaying())
			snap.Animation = animPlayer.CurrentAnimation;

		_writeIndex = (_writeIndex + 1) % _bufferSize;
		_count = Mathf.Min(_count + 1, _bufferSize);
	}

	private void ProcessRewind(float delta)
	{
		if (_count <= 0)
		{
			StopRewind();
			return;
		}

		if (UseEnergy)
		{
			float cost = delta * RewindSpeed / Mathf.Max(MaxRewindSeconds, 0.0001f);
			Energy -= cost;
			EmitSignal(SignalName.RewindEnergyChanged, Energy);
			if (Energy <= 0f)
			{
				Energy = 0f;
				StopRewind();
				return;
			}
		}

		float framesToRewind = RewindSpeed * RecordFps * delta;
		_rewindIndex += framesToRewind;
		if ((int)_rewindIndex >= _count)
		{
			StopRewind();
			return;
		}

		int readPos = _writeIndex - 1 - (int)_rewindIndex;
		while (readPos < 0) readPos += _bufferSize;
		readPos %= _bufferSize;

		var snap = _buffer[readPos];
		_character.GlobalPosition = snap.Position;
		_character.Velocity = snap.Velocity;
		if (_canyingComponent != null)
			_canyingComponent.Call("set_enable", snap.DashActive);
		if (_character.Get("heading").VariantType != Variant.Type.Nil)
			_character.Set("heading", snap.Heading);

		var animPlayer = _character.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
		if (animPlayer != null && snap.Animation != "")
		{
			if (animPlayer.CurrentAnimation != snap.Animation)
				animPlayer.Play(snap.Animation);
			animPlayer.SpeedScale = -RewindSpeed;
		}
	}

	public void StartRewind()
	{
		if (IsRewinding || _count <= 0 || (UseEnergy && Energy <= 0f)) return;
		IsRewinding = true;
		GlobalIsRewinding = true;
		LastRewoundSeconds = 0f;
		_rewindIndex = 0f;

		CacheRewindDependencies();
		bool dashActive = _dashComponent != null && _dashComponent.IsDashing;

		if (DisableControlWhileRewinding)
			ActivateRewindLock();

		if (_canyingComponent != null)
			_canyingComponent.Call("set_enable", dashActive);

		EmitSignal(SignalName.RewindStarted);
		GameEvents.EmitTimeRewindStarted();
	}

	public void StopRewind()
	{
		if (!IsRewinding) return;
		IsRewinding = false;
		GlobalIsRewinding = false;
		LastRewoundSeconds = _rewindIndex / Mathf.Max(1, RecordFps);

		int rewoundFrames = (int)_rewindIndex;
		_count = Mathf.Max(_count - rewoundFrames, 0);
		_writeIndex = (_writeIndex - rewoundFrames) % _bufferSize;
		while (_writeIndex < 0) _writeIndex += _bufferSize;

		if (DisableControlWhileRewinding)
			DeactivateRewindLock();

		if (_canyingComponent != null)
		{
			bool dashActive = _dashComponent != null && _dashComponent.IsDashing;
			_canyingComponent.Call("set_enable", dashActive);
		}

		var animPlayer = _character.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
		if (animPlayer != null) animPlayer.SpeedScale = 1f;

		EmitSignal(SignalName.RewindEnded);
		GameEvents.EmitTimeRewindEnded();
	}

	public float GetEnergyRatio() => Energy;
	public float GetRecordedDuration() => (float)_count / Mathf.Max(1, RecordFps);
	public void ClearBuffer() { _count = 0; _writeIndex = 0; }

	private void CacheRewindDependencies()
	{
		if (_character == null) return;
		_canyingComponent ??= _character.GetNodeOrNull<Node>("%CanyingComponent");
		_dashComponent ??= FindDescendantOfType<DashComponent>(_character);
	}

	private StateCoordinator GetCoordinator()
	{
		var coordinator = StateCoordinator.Instance;
		if (coordinator == null || _character == null) return null;
		var componentsParent = _character.GetNodeOrNull<Node>("%Components") ?? _character.GetNodeOrNull<Node>("Components");
		if (componentsParent != null)
			coordinator.BindComponentsParent(componentsParent);
		return coordinator;
	}

	private void EnsureRewindRules()
	{
		if (_rewindRulesInitialized) return;
		var c = GetCoordinator();
		if (c == null) return;

		var targets = new[]
		{
			"InputComponent",
			"MoveComponent",
			"JumpComponent",
			"DashComponent",
			"WallClimbComponent",
			"AttackComponent"
		};
		c.AddRule(RewindLockStateName, targets, StateCoordinator.StateAction.Disable, 200);
		_rewindRulesInitialized = true;
	}

	private void ActivateRewindLock()
	{
		EnsureRewindRules();
		GetCoordinator()?.ActivateState(RewindLockStateName);
	}

	private void DeactivateRewindLock()
	{
		EnsureRewindRules();
		GetCoordinator()?.DeactivateState(RewindLockStateName);
	}

	private static T FindDescendantOfType<T>(Node root) where T : Node
	{
		if (root == null) return null;
		var stack = new System.Collections.Generic.Stack<Node>();
		stack.Push(root);
		while (stack.Count > 0)
		{
			var current = stack.Pop();
			foreach (Node child in current.GetChildren())
			{
				if (child is T typed) return typed;
				stack.Push(child);
			}
		}
		return null;
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["is_rewinding"] = IsRewinding,
			["energy"] = Energy,
			["recorded_frames"] = _count,
			["recorded_seconds"] = GetRecordedDuration(),
			["max_rewind_seconds"] = MaxRewindSeconds,
			["buffer_size"] = _bufferSize,
			["rewind_speed"] = RewindSpeed,
		};
	}
}
