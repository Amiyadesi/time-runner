using Godot;

namespace Components;

[GlobalClass]
public partial class PlayerComponent : CharacterComponent
{

    private Node _canyingComponent;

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
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        RenderingServer.GlobalShaderParameterSet("player_viewport_pos", GetViewport().GetCanvasTransform() * GlobalPosition);
    }
    
    

    private void OnDashStart(Vector2 _direction)
    {
        _canyingComponent?.Call("set_enable", true);
    }

    private void OnDashEnd()
    {
        _canyingComponent?.Call("set_enable", false);
    }

   

    
    public void Die()
    {
        var health = GetNodeOrNull<Node>("%HealthComponent");
        if (health != null)
        {
            Variant max = health.Get("max_health");
            health.Call("damage", max);
        }
    }

    public void Reset()
    {
        HealthComponent health = GetNodeOrNull<HealthComponent>("%HealthComponent");
        BuffComponent buffComponent = GetComponent<BuffComponent>();
        EnergyComponent energyComponent = GetComponent<EnergyComponent>();
        energyComponent.Reset();
        buffComponent.ClearAll();
        health.Reset();
    }


    public Godot.Collections.Dictionary GetComponentData()
    {
        var data = GetAllComponentData();
        data["time_immune"] = TimeImmune;
        data["heading"] = Heading;
        data["velocity"] = Velocity;
        data["is_on_floor"] = IsOnFloor();
        return data;
    }

    public Godot.Collections.Dictionary get_component_data() => GetComponentData();
}
