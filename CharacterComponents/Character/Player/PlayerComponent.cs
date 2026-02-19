using Godot;

namespace Components;

[GlobalClass]
public partial class PlayerComponent : CharacterComponent
{
    public event System.Action Died;
    public event System.Action<float> HealthChanged;

    private Node _canyingComponent;
    private bool _isDead;
	private GhostReplayComponent _ghostReplay;
	private RespawnComponent _respawnComponent;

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

		var hc = GetNodeOrNull<HealthComponent>("%HealthComponent");
        if (hc != null)
        {
            hc.Died += OnDied;
            hc.HealthChanged += OnHealthChanged;
        }

		SetupRespawnComponent();
		SetupGhostReplay();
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
		_ghostReplay?.StopPlayback();
        Died?.Invoke();
    }

    private void OnHealthChanged(float percent)
    {
        HealthChanged?.Invoke(percent);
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

	private void SetupRespawnComponent()
	{
		var components = GetNodeOrNull<Node>("%Components") ?? GetNodeOrNull<Node>("Components");
		if (components != null)
		{
			_respawnComponent = components.GetNodeOrNull<RespawnComponent>("RespawnComponent");
			if (_respawnComponent != null)
				_respawnComponent.RespawnCompleted += () => ResetDeath();
		}
	}

	private void SetupGhostReplay()
	{
		_ghostReplay = GetNodeOrNull<GhostReplayComponent>("GhostReplayComponent");
	}

    public override void _ExitTree()
    {
        var hc = GetNodeOrNull<HealthComponent>("%HealthComponent");
        if (hc != null)
        {
            hc.Died -= OnDied;
            hc.HealthChanged -= OnHealthChanged;
        }
        base._ExitTree();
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
