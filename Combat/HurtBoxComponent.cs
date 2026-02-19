using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class HurtBoxComponent : Area2D
{
    public event Action<bool> EnabledChanged;
    public event Action<HitBoxComponent> Hurt;

    private bool _enabled = true;

    [Export] public HealthComponent HealthComponent { get; set; }

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Monitoring = value;
            EnabledChanged?.Invoke(value);
        }
    }

    public override void _Ready()
    {
        AreaEntered += OnAreaEntered;
    }

    private void OnAreaEntered(Area2D area)
    {
        if (area is not HitBoxComponent hitbox) return;

        if (HealthComponent != null)
        {
            HealthComponent.Damage(hitbox.Damage);
            hitbox.TriggerHitTarget(Owner);
            Hurt?.Invoke(hitbox);
        }
        else
        {
            Owner.QueueFree();
        }
    }

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["has_health_component"] = HealthComponent != null,
            ["collision_layer"] = CollisionLayer,
            ["collision_mask"] = CollisionMask,
        };
    }
}
