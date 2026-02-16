using Godot;
using System;
using System.Runtime.CompilerServices;

namespace Components;

/// <summary>
/// 攻击组件 C# 版 - 管理攻击触发、连击、冷却、判定时机
/// </summary>
public partial class AttackComponentCS : Node
{
    [Signal] public delegate void AttackStartedEventHandler(int attackIndex);
    [Signal] public delegate void AttackHitEventHandler(Node target);
    [Signal] public delegate void AttackEndedEventHandler();
    [Signal] public delegate void ComboResetEventHandler();

    [ExportGroup("攻击参数")]
    [Export] public float[] DamagePerHit { get; set; } = { 5f };
    [Export] public float[] HitDurations { get; set; } = { 0.15f };
    [Export] public float Cooldown { get; set; } = 0.3f;
    [Export] public float ComboWindow { get; set; } = 0.5f;

    [ExportGroup("依赖")]
    [Export] public Area2D Hitbox { get; set; }

    public int CurrentComboIndex { get; private set; }
    public bool IsAttacking { get; private set; }

    private float _attackTimer, _cooldownTimer, _comboTimer;
    private bool _canAttack = true;
    private float _originalDamage;
    private CharacterBody2D _character;

    public override void _Ready()
    {
        _character = Owner as CharacterBody2D ?? GetParent() as CharacterBody2D;

        if (Hitbox == null)
        {
            foreach (var child in Owner.GetChildren())
            {
                if (child.HasMethod("get_component_data") && child is Area2D area)
                {
                    Hitbox = area;
                    break;
                }
            }
        }

        if (Hitbox != null)
        {
            _originalDamage = Hitbox.Get("damage").AsSingle();
            Hitbox.Set("enabled", false);
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;

        if (IsAttacking)
        {
            _attackTimer -= dt;
            if (_attackTimer <= 0f) EndAttack();
        }

        if (_cooldownTimer > 0f)
        {
            _cooldownTimer -= dt;
            if (_cooldownTimer <= 0f) _canAttack = true;
        }

        if (_comboTimer > 0f)
        {
            _comboTimer -= dt;
            if (_comboTimer <= 0f) ResetCombo();
        }
    }

    public void StartAttack()
    {
        if (IsAttacking || !_canAttack) return;

        int hitIndex = CurrentComboIndex % DamagePerHit.Length;
        float damage = DamagePerHit[hitIndex];
        float duration = HitDurations[Math.Min(hitIndex, HitDurations.Length - 1)];

        IsAttacking = true;
        _attackTimer = duration;
        _canAttack = false;

        if (Hitbox != null)
        {
            Hitbox.Set("damage", damage);
            Hitbox.Set("enabled", true);
        }

        EmitSignal(SignalName.AttackStarted, CurrentComboIndex);
    }

    private void EndAttack()
    {
        if (!IsAttacking) return;
        IsAttacking = false;

        if (Hitbox != null)
        {
            Hitbox.Set("enabled", false);
            Hitbox.Set("damage", _originalDamage);
        }

        _cooldownTimer = Cooldown;
        CurrentComboIndex++;
        _comboTimer = ComboWindow;

        EmitSignal(SignalName.AttackEnded);
    }

    private void ResetCombo()
    {
        if (CurrentComboIndex > 0)
        {
            CurrentComboIndex = 0;
            EmitSignal(SignalName.ComboReset);
        }
    }

    public Dictionary<string, Variant> GetComponentData() => new()
    {
        ["is_attacking"] = IsAttacking,
        ["can_attack"] = _canAttack,
        ["combo_index"] = CurrentComboIndex,
        ["cooldown_remaining"] = _cooldownTimer,
    };
}
