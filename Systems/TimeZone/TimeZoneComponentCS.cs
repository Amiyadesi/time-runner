using Godot;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

/// <summary>
/// 时间区域组件 C# 版 —— 进入区域后改变时间流速
/// 高性能版本，用于大量时间区域的场景
/// </summary>
[GlobalClass]
public partial class TimeZoneComponentCS : Area2D
{
    [Signal] public delegate void BodyEnteredZoneEventHandler(Node2D body);
    [Signal] public delegate void BodyExitedZoneEventHandler(Node2D body);

    [Export(PropertyHint.Range, "0.0,5.0,0.01")]
    public float TimeScaleInZone { get; set; } = 0.5f;

    [Export(PropertyHint.Range, "0.0,2.0,0.01")]
    public float TransitionDuration { get; set; } = 0.3f;

    [Export] public bool AffectGlobalTime { get; set; } = false;
    [Export] public int Priority { get; set; } = 0;
    [Export] public bool AffectPlayer { get; set; } = true;
    [Export] public bool AffectEnemies { get; set; } = true;

    private readonly struct BodyInfo
    {
        public readonly float OriginalTimeScale;
        public readonly bool HasBuffComp;

        public BodyInfo(float originalTimeScale, bool hasBuffComp)
        {
            OriginalTimeScale = originalTimeScale;
            HasBuffComp = hasBuffComp;
        }
    }

    private readonly Dictionary<Node2D, BodyInfo> _bodiesInZone = new();
    private StringName _buffId;

    public override void _Ready()
    {
        _buffId = new StringName($"time_zone_{GetInstanceId()}");
        BodyEntered += OnBodyEntered;
        BodyExited += OnBodyExited;
    }

    private void OnBodyEntered(Node2D body)
    {
        if (!ShouldAffect(body)) return;

        bool hasBuffComp = false;
        var buffComp = FindBuffComponent(body);
        if (buffComp != null)
        {
            // 通过 GDScript BuffComponent 的 add_buff 方法应用
            var buff = CreateTimeBuff();
            buffComp.Call("add_buff", buff);
            hasBuffComp = true;
        }

        float originalScale = (float)Engine.TimeScale;
        if (AffectGlobalTime)
        {
            SetEngineTimeScale(TimeScaleInZone);
        }

        _bodiesInZone[body] = new BodyInfo(originalScale, hasBuffComp);
        EmitSignal(SignalName.BodyEnteredZone, body);
    }

    private void OnBodyExited(Node2D body)
    {
        if (!_bodiesInZone.TryGetValue(body, out var info)) return;

        if (info.HasBuffComp)
        {
            var buffComp = FindBuffComponent(body);
            buffComp?.Call("remove_buff", _buffId);
        }

        if (AffectGlobalTime)
        {
            SetEngineTimeScale(info.OriginalTimeScale);
        }

        _bodiesInZone.Remove(body);
        EmitSignal(SignalName.BodyExitedZone, body);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool ShouldAffect(Node2D body)
    {
        if (body is not CharacterBody2D cb) return false;
        if (cb.IsInGroup("player") && !AffectPlayer) return false;
        if (cb.IsInGroup("enemy") && !AffectEnemies) return false;
        return true;
    }

    private static Node FindBuffComponent(Node body)
    {
        foreach (var child in body.GetChildren())
        {
            if (child.GetClass() == "BuffComponent" || child is Node node && node.HasMethod("add_buff"))
                return child;
        }
        return null;
    }

    private GodotObject CreateTimeBuff()
    {
        var script = GD.Load<Script>("res://Combat/buff_effect.gd");
        var buff = (GodotObject)script.Call("create",
            _buffId,
            7, // BuffType.TIME_SCALE
            TimeScaleInZone,
            -1.0f, // permanent
            1);
        return buff;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void SetEngineTimeScale(float value)
    {
        Engine.TimeScale = value;
        Engine.PhysicsTicksPerSecond = Mathf.Max(1, (int)(60 * value));
    }

    public void SetZoneTimeScale(float newScale)
    {
        TimeScaleInZone = newScale;
        if (AffectGlobalTime)
            SetEngineTimeScale(newScale);
    }

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["time_scale_in_zone"] = TimeScaleInZone,
            ["affect_global_time"] = AffectGlobalTime,
            ["bodies_count"] = _bodiesInZone.Count,
            ["priority"] = Priority,
        };
    }
}
