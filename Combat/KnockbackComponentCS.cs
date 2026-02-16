using Godot;
using System;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 击退组件 C# 版 - 施加方向力并随时间衰减
/// </summary>
public partial class KnockbackComponentCS : Node
{
    [Signal] public delegate void KnockbackStartedEventHandler(Vector2 direction, float force);
    [Signal] public delegate void KnockbackEndedEventHandler();

    [ExportGroup("击退参数")]
    [Export] public float KnockbackDuration { get; set; } = 0.2f;
    [Export] public float DecayPower { get; set; } = 2f;
    [Export] public bool DisableInput { get; set; } = true;
    [Export] public float Resistance { get; set; }

    public bool IsKnockedBack { get; private set; }

    private CharacterBody2D _character;
    private float _timer;
    private Vector2 _initial;
    private Node _inputComp, _moveComp;

    public override void _Ready()
    {
        _character = Owner as CharacterBody2D ?? GetParent() as CharacterBody2D;
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsKnockedBack || _character == null) return;

        _timer -= (float)delta;
        if (_timer <= 0f)
        {
            EndKnockback();
            return;
        }

        float t = _timer / KnockbackDuration;
        float strength = MathF.Pow(t, DecayPower);
        _character.Velocity = _initial * strength;
    }

    public void ApplyKnockback(Vector2 direction, float force)
    {
        float actual = force * (1f - Resistance);
        if (actual <= 0f) return;

        IsKnockedBack = true;
        _timer = KnockbackDuration;
        _initial = direction.Normalized() * actual;

        if (DisableInput) SetInputEnabled(false);
        _character.Velocity = _initial;
        EmitSignal(SignalName.KnockbackStarted, direction, actual);
    }

    public void CancelKnockback()
    {
        if (IsKnockedBack) EndKnockback();
    }

    private void EndKnockback()
    {
        IsKnockedBack = false;
        _timer = 0f;
        if (DisableInput) SetInputEnabled(true);
        EmitSignal(SignalName.KnockbackEnded);
    }

    private void SetInputEnabled(bool enabled)
    {
        // Lazy find siblings
        _inputComp ??= FindSibling("InputComponent");
        _moveComp ??= FindSibling("MoveComponent");
        _inputComp?.Set("enabled", enabled);
        _moveComp?.Set("enabled", enabled);
    }

    private Node FindSibling(string className)
    {
        var parent = Owner ?? GetParent();
        if (parent == null) return null;
        foreach (var child in parent.GetChildren())
        {
            if (child != this && child.GetType().Name == className)
                return child;
        }
        // Also check Components sub-node
        var comps = parent.GetNodeOrNull("Components");
        if (comps == null) return null;
        foreach (var child in comps.GetChildren())
        {
            if (child.GetType().Name == className)
                return child;
        }
        return null;
    }

    public Dictionary<string, Variant> GetComponentData() => new()
    {
        ["is_knocked_back"] = IsKnockedBack,
        ["timer"] = _timer,
        ["resistance"] = Resistance,
    };
}
