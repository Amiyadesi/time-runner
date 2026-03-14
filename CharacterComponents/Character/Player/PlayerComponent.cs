using Godot;

namespace Components;

[GlobalClass]
public partial class PlayerComponent : CharacterComponent
{

    private Node _canyingComponent;
    private CollisionShape2D _hurtboxCollision;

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

    public void DisablePlayerInput() => SetPlayerInput(false);
    public void EnablePlayerInput() => SetPlayerInput(true);

    public override void _Ready()
    {
        base._Ready();
        AddToGroup("player");
        _canyingComponent = GetNodeOrNull<Node>("%CanyingComponent");
        _hurtboxCollision = GetNodeOrNull<CollisionShape2D>("%HurtboxCollision");
        if (_canyingComponent != null)
        {
            GameEvents.TimeRewindStarted += OnRewindStart;
            GameEvents.TimeRewindEnded += OnRewindEnd;
        }

        // 死亡后仅关闭移动输入与回溯录制；回溯能力本身仍由 TimeAbilityComponent 保留。
        var health = GetNodeOrNull<HealthComponent>("%HealthComponent");
        if (health != null)
        {
            health.Died += () =>
            {
                DisablePlayerInput();
                SetRewindRecording(false);
                Velocity = Vector2.Zero;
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
    
    

    private void OnRewindStart()
    {
        _canyingComponent?.Call("set_enable", true);
        _hurtboxCollision?.SetDeferred("disabled", true);
    }

    private void OnRewindEnd()
    {
        _canyingComponent?.Call("set_enable", false);
        _hurtboxCollision?.SetDeferred("disabled", false);
        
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
        GravityComponent gravityComponent = GetComponent<GravityComponent>();
        if (gravityComponent != null)
        {
            gravityComponent.Enabled = true;
            gravityComponent.Reset();
        }

        energyComponent?.Reset();
        buffComponent?.ClearAll();
        health?.Reset();
        EnablePlayerInput();
        SetRewindRecording(true);
        // Ensure time rewind recording resumes after death/respawn.
        GameEvents.EmitPlayerRespawned();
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

    public T FindDeep<T>(Node root) where T : Node
    {
        // breadth-first recursive search for the first descendant of type T
        if (root == null) return null;

        foreach (Node child in root.GetChildren())
        {
            if (child is T tchild)
            {
                return tchild;
            }

            // recurse into child subtree
            T result = FindDeep<T>(child);
            if (result != null)
            {
                return result;
            }
        }

        return null;
    }
}
