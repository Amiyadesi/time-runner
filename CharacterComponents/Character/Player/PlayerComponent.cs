using Godot;

namespace Components;

[GlobalClass]
public partial class PlayerComponent : CharacterComponent
{

    private Node _canyingComponent;

    private void SetPlayerInput(bool enabled)
    {
        var input = GetComponent<InputComponent>();
        if (input != null)
            input.Enabled = enabled;
    }

    private void SetRewindRecording(bool enabled)
    {
        var rewind = GetComponent<TimeRewindComponent>();
        if (rewind != null)
            rewind.Enabled = enabled;
    }

    private void DisablePlayerInput() => SetPlayerInput(false);
    private void EnablePlayerInput() => SetPlayerInput(true);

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

        // 死亡后仅关闭移动输入与回溯录制；回溯能力本身仍由 TimeAbilityComponent 保留。
        var health = GetNodeOrNull<HealthComponent>("%HealthComponent");
        if (health != null)
        {
            health.Died += () =>
            {
                DisablePlayerInput();
                SetRewindRecording(false);
            };
            health.HealthChanged += perc =>
            {
                if (perc > 0f)
                {
                    EnablePlayerInput();
                    SetRewindRecording(true);
                }
            };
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
        // 先断开输入，防止死后还在移动/跳跃
        DisablePlayerInput();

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
        EnablePlayerInput();
        SetRewindRecording(true);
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
