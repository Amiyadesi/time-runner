using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class HealthComponent : Node2D
{
    public event Action<bool> EnabledChanged;
    public event Action Died;
    public event Action<float> HealthChanged; // percent 0..1

    [Export] public float MaxHealth { get; set; } = 10f;
    [Export] public PackedScene FloatingTextScene { get; set; }

    private bool _enabled = true;
    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            EnabledChanged?.Invoke(_enabled);
        }
    }
    private float _currentHealth;
    public float CurrentHealth
    {
        get => _currentHealth;
        set
        {
            // clamp and notify listeners when value actually changes
            float clamped = Mathf.Clamp(value, 0f, MaxHealth);
           
            bool wasAlive = _currentHealth > 0f;
            _currentHealth = clamped;
            EmitHealthChanged();
            if (_currentHealth <= 0f && wasAlive)
            {
                // defer death notification to avoid modifying collections during iteration
                Callable.From(() => { Died?.Invoke(); }).CallDeferred();
            }
        }
    }

    public override void _Ready()
    {
        CurrentHealth = MaxHealth;
        // EmitHealthChanged is called by the setter
    }

    public float GetHealthPercent()
    {
        if (MaxHealth <= 0f) return 0f;
        return MathF.Min(CurrentHealth / MaxHealth, 1f);
    }

    public void Heal(float amount)
    {
        if (!Enabled) return;
        Damage(-amount);
    }

    public void Damage(float damageAmount)
    {
        if (!Enabled) return;
        // property setter will clamp and fire events/death if needed
        CurrentHealth -= damageAmount;
        ShowFloatingText(damageAmount);
    }

    private void ShowFloatingText(float damageAmount)
    {
        if (FloatingTextScene == null) return;
        var floatingText = FloatingTextScene.Instantiate() as Node2D;
        if (floatingText == null) return;
        GetTree().CurrentScene.AddChild(floatingText);
        var randf_rotation = MathF.Sign(1f) * 0.0f; // placeholder
        floatingText.Modulate = damageAmount > 0 ? Colors.Crimson : Colors.Chartreuse;
        floatingText.GlobalPosition = GlobalPosition + Vector2.Up.Rotated(0) * 16;
        if (floatingText.HasMethod("start"))
        {
            string format_string = MathF.Round(damageAmount) == damageAmount ? "%0.0f" : "%0.1f";
            floatingText.Call("start", string.Format(format_string, damageAmount));
        }
    }

    private void EmitHealthChanged()
    {
        float percent = GetHealthPercent();
        HealthChanged?.Invoke(percent);
        
    }

    public void SetCurrentHealth(float value)
    {
        CurrentHealth = value;
        // setter handles clamping and notification
    }

    public void Reset()
    {
        CurrentHealth = MaxHealth;
    }

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["max_health"] = MaxHealth,
            ["current_health"] = CurrentHealth,
            ["health_percent"] = GetHealthPercent(),
            ["is_alive"] = CurrentHealth > 0f,
        };
    }
}
