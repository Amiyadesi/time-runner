using Godot;
using System.Collections.Generic;

namespace Components;

[GlobalClass]
public partial class TriggerZoneComponent : Area2D
{
	[Signal] public delegate void TriggeredEventHandler();
	[Signal] public delegate void TriggerResetEventHandler();

	public enum TriggerMode
	{
		OnEnter,
		OnExit,
		OnStay,
		OnEnterExit,
	}

	public enum TimeCondition
	{
		Any,
		Slow,
		Fast,
		Normal,
		Frozen,
	}

	[Export] public TriggerMode Mode { get; set; } = TriggerMode.OnEnter;
	[Export] public int MaxTriggers { get; set; } = 1;
	[Export] public float TriggerDelay { get; set; } = 0f;
	[Export] public float Cooldown { get; set; } = 0f;
	[Export] public float StayInterval { get; set; } = 0.5f;
	[Export] public TimeCondition TimeRequirement { get; set; } = TimeCondition.Any;
	[Export] public StringName RequiredGroup { get; set; } = "";
	[Export] public bool DisableAfterMax { get; set; } = true;
	[Export] public StringName EventName { get; set; } = "";
	[Export] public Godot.Collections.Dictionary CustomData { get; set; } = new();
	[Export] public Color DebugColor { get; set; } = new Color(1f, 1f, 0f, 0.3f);

	public int TriggerCount { get; private set; }
	public bool IsActive { get; private set; } = true;
	private float _cooldownTimer;
	private float _stayTimer;
	private float _delayTimer;
	private Node2D _pendingBody;
	private readonly List<Node2D> _bodiesInside = new();

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;

		if (_cooldownTimer > 0f)
			_cooldownTimer -= dt;

		if (_pendingBody != null && _delayTimer > 0f)
		{
			_delayTimer -= dt;
			if (_delayTimer <= 0f)
			{
				ExecuteTrigger(_pendingBody);
				_pendingBody = null;
			}
		}

		if (Mode == TriggerMode.OnStay && _bodiesInside.Count > 0)
		{
			_stayTimer -= dt;
			if (_stayTimer <= 0f)
			{
				_stayTimer = StayInterval;
				for (int i = _bodiesInside.Count - 1; i >= 0; i--)
				{
					var body = _bodiesInside[i];
					if (GodotObject.IsInstanceValid(body)) TryTrigger(body);
					else _bodiesInside.RemoveAt(i);
				}
			}
		}
	}

	protected void OnBodyEntered(Node2D body)
	{
		if (!ShouldTrigger(body)) return;
		_bodiesInside.Add(body);

		if (Mode == TriggerMode.OnEnter || Mode == TriggerMode.OnEnterExit)
		{
			TryTrigger(body);
		}

		if (Mode == TriggerMode.OnStay)
		{
			_stayTimer = StayInterval;
			TryTrigger(body);
		}
	}

	protected void OnBodyExited(Node2D body)
	{
		_bodiesInside.Remove(body);
		if (!ShouldTrigger(body)) return;

		if (Mode == TriggerMode.OnExit || Mode == TriggerMode.OnEnterExit)
			TryTrigger(body);
	}

	private bool ShouldTrigger(Node2D body)
	{
		if (!IsActive) return false;
		if (RequiredGroup != "" && !body.IsInGroup(RequiredGroup)) return false;
		if (!IsTimeConditionMet()) return false;
		return true;
	}

	private bool IsTimeConditionMet()
	{
		var tc = TimeController.Instance;
		if (tc == null) return true;

		float scale = tc.EngineTimeScale;

		switch (TimeRequirement)
		{
			case TimeCondition.Any:
				return true;
			case TimeCondition.Slow:
				return scale < 0.999f && !tc.IsTimeFrozen;
			case TimeCondition.Fast:
				return scale > 1.001f && !tc.IsTimeFrozen;
			case TimeCondition.Normal:
				return !tc.IsTimeFrozen && scale >= 0.999f && scale <= 1.001f;
			case TimeCondition.Frozen:
				return tc.IsTimeFrozen;
			default:
				return true;
		}
	}

	private void TryTrigger(Node2D body)
	{
		if (!IsActive) return;
		if (_cooldownTimer > 0f) return;
		if (MaxTriggers > 0 && TriggerCount >= MaxTriggers) return;

		if (TriggerDelay > 0f && _pendingBody == null)
		{
			_pendingBody = body;
			_delayTimer = TriggerDelay;
			return;
		}

		ExecuteTrigger(body);
	}

	private void ExecuteTrigger(Node2D body)
	{
		TriggerCount += 1;
		_cooldownTimer = Cooldown;
		GD.Print("Trigger");
		EmitSignal(SignalName.Triggered);

		if (EventName != "")
		{
			var data = CustomData.Duplicate();
			data["body"] = body;
			data["trigger"] = this;
			data["trigger_count"] = TriggerCount;
			EventBusHelper.EmitEvent(EventName, data);
		}

		if (MaxTriggers > 0 && TriggerCount >= MaxTriggers && DisableAfterMax)
		{
			IsActive = false;
			SetDeferred("monitoring", false);
		}
	}

	public void ForceTrigger(Node2D body = null) => ExecuteTrigger(body);

	public void ResetTrigger()
	{
		TriggerCount = 0;
		IsActive = true;
		Monitoring = true;
		_cooldownTimer = 0f;
		_pendingBody = null;
		EmitSignal(SignalName.TriggerReset);
	}

	public void SetActive(bool value)
	{
		IsActive = value;
		Monitoring = value;
	}

	public Godot.Collections.Dictionary GetComponentData()
	{
		return new Godot.Collections.Dictionary
		{
			["trigger_mode"] = Mode.ToString(),
			["trigger_count"] = TriggerCount,
			["max_triggers"] = MaxTriggers,
			["is_active"] = IsActive,
			["bodies_inside"] = _bodiesInside.Count,
			["on_cooldown"] = _cooldownTimer > 0f,
		};
	}
}
