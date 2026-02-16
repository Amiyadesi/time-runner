using Godot;
using System.Collections.Generic;

/// <summary>
/// 通用触发区域 C# 版 —— 关卡事件的万能开关
/// </summary>
[GlobalClass]
public partial class TriggerZoneComponentCS : Area2D
{
    [Signal] public delegate void TriggeredEventHandler(Node2D body);
    [Signal] public delegate void TriggerResetEventHandler();

    public enum TriggerMode { OnEnter, OnExit, OnStay, OnEnterExit }

    [Export] public TriggerMode Mode { get; set; } = TriggerMode.OnEnter;
    [Export] public int MaxTriggers { get; set; } = 1;
    [Export] public float TriggerDelay { get; set; } = 0f;
    [Export] public float Cooldown { get; set; } = 0f;
    [Export] public float StayInterval { get; set; } = 0.5f;
    [Export] public StringName RequiredGroup { get; set; } = new("");
    [Export] public bool DisableAfterMax { get; set; } = true;
    [Export] public StringName EventName { get; set; } = new("");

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

        if (_cooldownTimer > 0) _cooldownTimer -= dt;

        if (_pendingBody != null && _delayTimer > 0)
        {
            _delayTimer -= dt;
            if (_delayTimer <= 0)
            {
                ExecuteTrigger(_pendingBody);
                _pendingBody = null;
            }
        }

        if (Mode == TriggerMode.OnStay && _bodiesInside.Count > 0)
        {
            _stayTimer -= dt;
            if (_stayTimer <= 0)
            {
                _stayTimer = StayInterval;
                foreach (var body in _bodiesInside)
                {
                    if (IsInstanceValid(body)) TryTrigger(body);
                }
            }
        }
    }

    private void OnBodyEntered(Node2D body)
    {
        if (!ShouldTrigger(body)) return;
        _bodiesInside.Add(body);

        if (Mode == TriggerMode.OnEnter || Mode == TriggerMode.OnEnterExit)
            TryTrigger(body);
        if (Mode == TriggerMode.OnStay)
        {
            _stayTimer = StayInterval;
            TryTrigger(body);
        }
    }

    private void OnBodyExited(Node2D body)
    {
        _bodiesInside.Remove(body);
        if (!ShouldTrigger(body)) return;
        if (Mode == TriggerMode.OnExit || Mode == TriggerMode.OnEnterExit)
            TryTrigger(body);
    }

    private bool ShouldTrigger(Node2D body)
    {
        if (!IsActive) return false;
        if (RequiredGroup != null && RequiredGroup != new StringName("") && !body.IsInGroup(RequiredGroup))
            return false;
        return true;
    }

    private void TryTrigger(Node2D body)
    {
        if (!IsActive || _cooldownTimer > 0) return;
        if (MaxTriggers > 0 && TriggerCount >= MaxTriggers) return;

        if (TriggerDelay > 0 && _pendingBody == null)
        {
            _pendingBody = body;
            _delayTimer = TriggerDelay;
            return;
        }

        ExecuteTrigger(body);
    }

    private void ExecuteTrigger(Node2D body)
    {
        TriggerCount++;
        _cooldownTimer = Cooldown;
        EmitSignal(SignalName.Triggered, body);

        if (EventName != null && EventName != new StringName(""))
        {
            var eb = GetNodeOrNull("/root/EventBus");
            eb?.Call("emit_event", EventName, new Godot.Collections.Dictionary
            {
                ["body"] = body,
                ["trigger"] = this,
                ["trigger_count"] = TriggerCount,
            });
        }

        if (MaxTriggers > 0 && TriggerCount >= MaxTriggers && DisableAfterMax)
        {
            IsActive = false;
            SetDeferred("monitoring", false);
        }
    }

    public void ForceTrigger(Node2D body = null) => ExecuteTrigger(body);

    public void Reset()
    {
        TriggerCount = 0;
        IsActive = true;
        Monitoring = true;
        _cooldownTimer = 0;
        _pendingBody = null;
        EmitSignal(SignalName.TriggerReset);
    }

    public Godot.Collections.Dictionary GetComponentData() => new()
    {
        ["trigger_count"] = TriggerCount,
        ["max_triggers"] = MaxTriggers,
        ["is_active"] = IsActive,
        ["bodies_inside"] = _bodiesInside.Count,
    };
}
