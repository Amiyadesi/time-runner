using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class TimeRewindComponent : ComponentBase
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

[System.Flags]
public enum RecordField
{
	Position = 1,
	Velocity = 2,
	Heading = 4,
	Animation = 8,
	DashActive = 16,
	Rotation = 32,
	CustomProperties = 64,
	All = Position | Velocity | Heading | Animation | DashActive | Rotation | CustomProperties
}

[Export] public RecordField FieldsToRecord { get; set; } = RecordField.Position;
[Export] public bool AutoDetectRecordFields { get; set; } = true;
[Export] public string[] CustomPropertiesToRecord { get; set; } = new string[0];

private class Snapshot
{
	public Vector2 Position;
	public Vector2 Velocity;
	public float Rotation;
	public int Heading = 1;
	public StringName Animation = "";
	public bool DashActive;
	public int FrameIndex;
	public Godot.Collections.Dictionary ExtraProps = new Godot.Collections.Dictionary();

	public void Clear()
	{
		Position = Vector2.Zero;
		Velocity = Vector2.Zero;
		Rotation = 0f;
		Heading = 1;
		Animation = "";
		DashActive = false;
		FrameIndex = 0;
		ExtraProps.Clear();
	}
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

private Node2D _hostNode;
	public float Energy { get; private set; } = 1f;
	private CharacterBody2D _character;
	private Node _canyingComponent;
	private DashComponent _dashComponent;

	private StringName RewindLockStateName => $"rewind_lock_{_character?.GetInstanceId() ?? 0}";

	public override void _Ready()
	{
		if (Owner is CharacterBody2D ownerCharacter) _character = ownerCharacter;
		else if (GetParent() is CharacterBody2D parentCharacter) _character = parentCharacter;

	if (Owner is Node2D ownerNode) _hostNode = ownerNode;
	else if (GetParent() is Node2D parentNode) _hostNode = parentNode;

	if (_character == null && _hostNode == null)
	{
		GD.PushWarning("[TimeRewindComponent] 未找到可记录的 Node2D/CharacterBody2D 所属节点");
		return;
	}

	// 自动检测并设定默认记录项（编辑器显式设置会覆盖）
	if (AutoDetectRecordFields)
	{
		if (_character != null)
			FieldsToRecord = RecordField.Position | RecordField.Velocity | RecordField.Heading | RecordField.Animation | RecordField.DashActive | RecordField.Rotation | RecordField.CustomProperties;
		else
			FieldsToRecord = RecordField.Position | RecordField.Rotation | RecordField.Animation | RecordField.CustomProperties;
	}

	_bufferSize = Mathf.Max(1, Mathf.RoundToInt(MaxRewindSeconds * RecordFps));
	_buffer = new Snapshot[_bufferSize];
	for (int i = 0; i < _bufferSize; i++) _buffer[i] = new Snapshot();
	_recordInterval = 1f / Mathf.Max(1, RecordFps);
	CacheRewindDependencies();
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_character == null && _hostNode == null) return;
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
	snap.Clear();

	// Position / Rotation
	if (FieldsToRecord.HasFlag(RecordField.Position) && _hostNode != null)
		snap.Position = _hostNode.GlobalPosition;
	if (FieldsToRecord.HasFlag(RecordField.Rotation) && _hostNode != null)
		snap.Rotation = _hostNode.Rotation;

	// Velocity (character 优先)
	if (FieldsToRecord.HasFlag(RecordField.Velocity))
	{
		if (_character != null)
			snap.Velocity = _character.Velocity;
		else if (_hostNode != null)
		{
			var velVar = _hostNode.Get("velocity");
			if (velVar.VariantType != Variant.Type.Nil)
				snap.Velocity = velVar.AsVector2();
		}
	}

	// Heading
	if (FieldsToRecord.HasFlag(RecordField.Heading) && _hostNode != null)
	{
		var headingVar = _hostNode.Get("heading");
		snap.Heading = headingVar.VariantType != Variant.Type.Nil && headingVar.AsInt32() < 0 ? -1 : 1;
	}

	// Animation / sprite frame
	if (FieldsToRecord.HasFlag(RecordField.Animation) && _hostNode != null)
	{
		snap.Animation = "";
		snap.FrameIndex = 0;

		var animPlayer = _hostNode.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer") ?? _hostNode.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
		if (animPlayer != null && animPlayer.IsPlaying())
			snap.Animation = animPlayer.CurrentAnimation;
		else
		{
			var animSprite = _hostNode.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D") ?? _hostNode.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
			if (animSprite != null)
			{
				snap.Animation = animSprite.Animation;
				snap.FrameIndex = animSprite.Frame;
			}
			else
			{
				var sprite2D = _hostNode.GetNodeOrNull<Sprite2D>("Body/Sprite2D") ?? _hostNode.GetNodeOrNull<Sprite2D>("Sprite2D");
				if (sprite2D != null)
					snap.FrameIndex = sprite2D.Frame;
			}
		}
	}

	// Dash / custom boolean state
	if (FieldsToRecord.HasFlag(RecordField.DashActive) && _dashComponent != null)
		snap.DashActive = _dashComponent.IsDashing;

	// Custom properties
	if (FieldsToRecord.HasFlag(RecordField.CustomProperties) && CustomPropertiesToRecord != null)
	{
		foreach (var prop in CustomPropertiesToRecord)
		{
			if (string.IsNullOrWhiteSpace(prop)) continue;
			if (_hostNode == null) continue;
			var v = _hostNode.Get(prop);
			if (v.VariantType != Variant.Type.Nil)
				snap.ExtraProps[prop] = v;
		}
	}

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

	// Position / Rotation
	if (FieldsToRecord.HasFlag(RecordField.Position) && _hostNode != null)
		_hostNode.GlobalPosition = snap.Position;
	if (FieldsToRecord.HasFlag(RecordField.Rotation) && _hostNode != null)
		_hostNode.Rotation = snap.Rotation;

	// Velocity
	if (FieldsToRecord.HasFlag(RecordField.Velocity))
	{
		if (_character != null)
			_character.Velocity = snap.Velocity;
		else if (_hostNode != null)
		{
			var testLinear = _hostNode.Get("linear_velocity");
			if (testLinear.VariantType != Variant.Type.Nil)
				_hostNode.Set("linear_velocity", snap.Velocity);
			else
			{
				var testVel = _hostNode.Get("velocity");
				if (testVel.VariantType != Variant.Type.Nil)
					_hostNode.Set("velocity", snap.Velocity);
			}
		}
	}

	// Dash / boolean states
	if (FieldsToRecord.HasFlag(RecordField.DashActive) && _canyingComponent != null)
		_canyingComponent.Call("set_enable", snap.DashActive);

	// Heading
	if (FieldsToRecord.HasFlag(RecordField.Heading) && _hostNode != null)
	{
		var headingVar = _hostNode.Get("heading");
		if (headingVar.VariantType != Variant.Type.Nil)
			_hostNode.Set("heading", snap.Heading);
	}

	// Animation / sprite frame
	if (FieldsToRecord.HasFlag(RecordField.Animation) && _hostNode != null)
	{
		var animPlayer = _hostNode.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer") ?? _hostNode.GetNodeOrNull<AnimationPlayer>("AnimationPlayer");
		if (animPlayer != null && snap.Animation != "")
		{
			if (animPlayer.CurrentAnimation != snap.Animation)
				animPlayer.Play(snap.Animation);
			animPlayer.SpeedScale = -RewindSpeed;
		}
		else
		{
			var animSprite = _hostNode.GetNodeOrNull<AnimatedSprite2D>("Body/AnimatedSprite2D") ?? _hostNode.GetNodeOrNull<AnimatedSprite2D>("AnimatedSprite2D");
			if (animSprite != null)
			{
				animSprite.Animation = snap.Animation != "" ? snap.Animation : animSprite.Animation;
				animSprite.Frame = snap.FrameIndex;
				animSprite.FlipH = snap.Heading < 0;
			}
			else
			{
				var sprite2D = _hostNode.GetNodeOrNull<Sprite2D>("Body/Sprite2D") ?? _hostNode.GetNodeOrNull<Sprite2D>("Sprite2D");
				if (sprite2D != null)
				{
					sprite2D.Frame = snap.FrameIndex;
					sprite2D.Scale = new Vector2(snap.Heading < 0 ? -1 : 1, 1);
				}
			}
		}
	}

	// Custom properties
	if (FieldsToRecord.HasFlag(RecordField.CustomProperties) && snap.ExtraProps != null && _hostNode != null)
	{
		foreach (var kvp in snap.ExtraProps)
		{
			_hostNode.Set(kvp.Key.ToString(), kvp.Value);
		}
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

		AnimationPlayer animPlayer = null;
		if (_character != null)
			animPlayer = _character.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
		else if (_hostNode != null)
			animPlayer = _hostNode.GetNodeOrNull<AnimationPlayer>("AnimationPlayer") ?? _hostNode.GetNodeOrNull<AnimationPlayer>("Body/AnimationPlayer");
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

	public override Godot.Collections.Dictionary GetComponentData()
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
			["record_fields"] = FieldsToRecord.ToString(),
			["custom_properties"] = CustomPropertiesToRecord,
		};
	}
}
