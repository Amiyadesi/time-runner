using Godot;

namespace Components;

[GlobalClass]
public partial class PlayerComponent : CharacterComponent
{
    [Signal] public delegate void DiedEventHandler();

    

    private Node _canyingComponent;
    private bool _isDead;

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("player");
        _canyingComponent = GetNodeOrNull<Node>("%CanyingComponent");
        if (_canyingComponent != null)
        {
            var dash = GetComponent<DashComponent>();
            if (dash != null)
            {
                dash.OnDashStarted += OnDashStart;
                dash.OnDashEnded += OnDashEnd;
            }
        }

        var health = GetNodeOrNull<Node>("%HealthComponent");
        if (health != null)
            health.Connect("died", new Callable(this, nameof(OnDied)));
    }

    private void OnDashStart(Vector2 _direction)
    {
        _canyingComponent?.Call("set_enable", true);
    }

    private void OnDashEnd()
    {
        _canyingComponent?.Call("set_enable", false);
    }

    private void OnDied()
    {
        if (_isDead) return;
        _isDead = true;
        Freeze();
        EmitSignal(SignalName.Died);
    }

    public void Die()
    {
        var health = GetNodeOrNull<Node>("%HealthComponent");
        if (health != null)
        {
            Variant max = health.Get("max_health");
            health.Call("damage", max);
        }
        else
        {
            OnDied();
        }
    }

    public void ResetDeath()
    {
        _isDead = false;
        SetPaused(false);
    }


    public Godot.Collections.Dictionary GetComponentData()
    {
        var data = GetAllComponentData();
        data["is_dead"] = _isDead;
        data["time_immune"] = TimeImmune;
        data["heading"] = Heading;
        data["velocity"] = Velocity;
        data["is_on_floor"] = IsOnFloor();
        return data;
    }

    public Godot.Collections.Dictionary get_component_data() => GetComponentData();
}
