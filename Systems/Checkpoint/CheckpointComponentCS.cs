using Godot;
using System;
using System.Collections.Generic;

namespace Components;

/// <summary>
/// 检查点组件 C# 版 - 跑酷游戏的存档点/重生点
/// </summary>
public partial class CheckpointComponentCS : Area2D
{
    [Signal] public delegate void ActivatedEventHandler();

    [Export] public Vector2 RespawnOffset { get; set; } = new(0, -16);
    [Export] public bool AutoActivate { get; set; } = true;
    [Export] public Color ActivateColor { get; set; } = Colors.Green;

    public bool IsActivated { get; private set; }
    public int ActivationOrder { get; private set; }

    // --- Static global state ---
    public static CheckpointComponentCS LastCheckpoint { get; private set; }
    public static Vector2 RespawnPosition =>
        LastCheckpoint != null
            ? LastCheckpoint.GlobalPosition + LastCheckpoint.RespawnOffset
            : Vector2.Zero;

    private static int _globalOrder;
    private static readonly List<CheckpointComponentCS> _all = new();

    public override void _Ready()
    {
        _all.Add(this);
        Monitoring = true;
        Monitorable = false;
        if (AutoActivate)
            BodyEntered += OnBodyEntered;
    }

    public override void _ExitTree()
    {
        _all.Remove(this);
        if (LastCheckpoint == this)
            LastCheckpoint = null;
    }

    private void OnBodyEntered(Node2D body)
    {
        if (body is CharacterBody2D && !IsActivated)
            Activate();
    }

    public void Activate()
    {
        if (IsActivated) return;
        IsActivated = true;
        ActivationOrder = ++_globalOrder;
        LastCheckpoint = this;
        Modulate = ActivateColor;
        EmitSignal(SignalName.Activated);
    }

    public void Deactivate()
    {
        IsActivated = false;
        Modulate = Colors.White;
    }

    public static void ResetAll()
    {
        foreach (var cp in _all)
        {
            if (GodotObject.IsInstanceValid(cp))
                cp.Deactivate();
        }
        LastCheckpoint = null;
        _globalOrder = 0;
    }

    public Dictionary<string, Variant> GetComponentData() => new()
    {
        ["is_activated"] = IsActivated,
        ["activation_order"] = ActivationOrder,
        ["respawn_position"] = GlobalPosition + RespawnOffset,
        ["is_last"] = LastCheckpoint == this,
    };
}
