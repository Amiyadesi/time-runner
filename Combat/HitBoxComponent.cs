using Godot;
using System;

namespace Components;

[GlobalClass]
public partial class HitBoxComponent : Area2D
{
    public event Action<Node> HitTarget;
    public event Action<bool> EnabledChanged;

    // Allow external callers to notify listeners without invoking the event field directly
    public void TriggerHitTarget(Node target) => HitTarget?.Invoke(target);

    private bool _enabled = true;
    [Export] public float Damage { get; set; } = 5f;

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value) return;
            _enabled = value;
            Monitoring = value;
            Monitorable = value;
            EnabledChanged?.Invoke(value);
        }
    }

    public Godot.Collections.Dictionary GetComponentData()
    {
        return new Godot.Collections.Dictionary
        {
            ["enabled"] = Enabled,
            ["damage"] = Damage,
            ["collision_layer"] = CollisionLayer,
            ["collision_mask"] = CollisionMask,
        };
    }
}
